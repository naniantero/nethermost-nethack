# HUD Phase 1: Bridge Data Implementation Plan

> **For agentic workers:** built test-first (mattpocock-skills:tdd), one vertical slice per task. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Every Snapshot carries what the BG3-style HUD needs: the Hero's inventory, known spells,
status colour/percent/change per field, and conditions as a list. No UI changes.

**Spec:** `docs/superpowers/specs/2026-12-08-hud-bg3-design.md` (Bridge section). ADR 0007, ADR 0003.

**Architecture:** New read-only `nhb_*` functions in `bridge/nhbridge.c` read the Core on its own
thread. `host/nh_host` prints them (black-box seam A). `gdext/src/nethack_bridge.cpp` copies them
into the work Snapshot in `publish()` and turns them into Dictionary keys (seam B, smoke test).
Two `staticfn`s in `src/spell.c` get thin `#ifdef LIBNH` exports in the fork (ADR 0004).

## Global Constraints

- ADR 0003: UI data only. The bridge only reads; nothing changes game state. BUC goes out only when
  `obj->bknown`.
- ADR 0004: fork changes are small and wrapped in `#ifdef LIBNH`. Commit them on the fork branch
  `nethack-godot`, then bump the submodule. Don't push.
- Seams (agreed 2026-12-08): **A** `host/test.sh` (edge cases), **B** `game/tests/smoke_test.gd`
  (shape plus one value per key). No tests at any other seam.
- Checks stay green: `./host/test.sh`, the smoke test, and the other `game/tests/*_test.gd`.
- Rebuild native after fork/bridge changes: libnh.a (README), `./host/build.sh`, `./gdext/build.sh`.

## Snapshot keys (seam B contract)

| key | type | per entry |
|---|---|---|
| `invent` | Array[Dictionary] | `letter` String, `class` String (class symbol, `)` `[` `!`…), `glyph` int, `glyph_ch` String, `glyph_color` int, `quantity` int, `buc` String (`""` unknown, `blessed`, `uncursed`, `cursed`), `slot` String (below), `name` String (`doname`) |
| `spells` | Array[Dictionary] | `letter` String, `name` String, `level` int, `school` String (`attack` `healing` `divination` `enchantment` `clerical` `escape` `matter`), `pw` int, `fail` int (0..100), `retention` String (the Core's text: `100%`, `51%-75%`, `(gone)`) |
| `status_info` | Dictionary key→Dictionary | keys as `status`; `color` int (0..15, -1 = none), `percent` int, `change` int (-1/0/1 as the Core gives it) |
| `conditions` | PackedStringArray | condition names as the status line shows them (`Blind`, `Stun`, `Conf`…) |

`slot` values (paper-doll slots, spec "Character sheet"): `weapon`, `offhand` (shield, or the
second weapon while two-weaponing), `alt_weapon`, `quiver`, `helmet`, `cloak`, `body`, `shirt`,
`gloves`, `boots`, `amulet`, `ring_left`, `ring_right`, `eyewear`, `""` (not worn).

## C API (`bridge/nhbridge.h`)

```c
enum { NHB_BUC_UNKNOWN = 0, NHB_BUC_BLESSED, NHB_BUC_UNCURSED, NHB_BUC_CURSED };
typedef struct {
    int letter, oclass_sym, glyph, ch, color, quan, buc;
    const char *slot;      /* static string, "" when not worn */
    char name[256];        /* doname() */
} nhb_item;
int nhb_inventory(nhb_item *out, int max);          /* count copied */

typedef struct {
    int letter, level, pw, fail;
    const char *name, *school; /* static */
    char retention[24];
} nhb_spell;
int nhb_spells(nhb_spell *out, int max);

/* Names of the set condition bits (conditions[].text[0]); returns count. */
int nhb_condition_names(long bits, const char **out, int max);
```

Fork (`include/extern.h` LIBNH block, `src/spell.c` end, `#ifdef LIBNH`):
`int nh_spell_fail(int idx)` = `100 - percent_success(idx)`;
`char *nh_spell_retention(int idx, char *buf)` = `spellretention(idx, buf)`.

`status_update` arguments: the callback format is `vipiiip`: fld, ptr, chg, percent, color,
colormasks. `color` low byte is the colour (`NO_COLOR` 8 → -1), the high byte is the attribute (dropped).

---

### Task 1: Inventory (seam A)

Host prints `invent letter=a class=) qty=1 buc=uncursed slot=weapon ch=) color=N name=...` per
item at every `@Q`/`@S` dump. A wish is ^W plus the existing `@G<text>;` getlin answer.

- [x] Failing test: Valkyrie start: `a` spear `slot=weapon`, `b` dagger `slot=alt_weapon`, `c` small
  shield `slot=offhand`; BUC `blessed|uncursed` (`UNDEF_BLESS` makes it random).
- [x] Failing test: wizard-mode wish for `cursed dagger`. Its line has `buc=unknown` (not cursed), and
  `name` doesn't say "cursed".
- [x] Implement `nhb_inventory` and the host print. Green.

### Task 2: Spells (seam A, fork export)

Host env `NH_HOST_ROLE` (default Valkyrie). Prints `spell letter=a name=... level=N school=S pw=P
fail=F retention=R`.

- [x] Failing test: Priest start has one spell per starting spellbook (books are random), letters
  `a`, `b`…, a valid school, `pw = 5×level`, `0 ≤ fail ≤ 100`, `retention=100%`. Valkyrie: none.
- [x] Fork export, `nhb_spells`, host print. Green. Fork commit.

### Task 3: Status colour, percent, conditions (seam A)

Host records `shim_status_update` per field and prints `status fld=hp text=HP:16 color=C
percent=P change=X` and `conditions=Blind ...` at the dump. Env `NH_HOST_OPTIONS` appends options.

- [x] Failing test: with `statushilites:10,hilite_status:hitpoints/100%/green`, the `hp` line has
  `color=2 percent=100`.
- [x] Failing test: `@B` (blind) gives `conditions=` containing `Blind`; without it, `Blind` is missing.
- [x] Implement `nhb_status_color`, `nhb_condition_names`, host recording. Green.

### Task 4: Snapshot keys (seam B)

- [x] Failing smoke checks: `invent` has an entry with letter `a`, slot `weapon`, `quantity` ≥ 1, a
  non-empty `name`; `spells` is an Array; `status_info.hp` has int `color`/`percent`/`change`;
  `conditions` is a PackedStringArray.
- [x] gdext: `publish()` fills `work.invent`/`work.spells`; `status_update` keeps chg/percent/color
  and the condition bits; `_process` builds the keys. `./gdext/build.sh`. Green.
- [x] Run all checks; commit (`HUD phase 1: Bridge sends inventory, spells, status details`).

## Review Focus

- `doname` runs on the Core thread only (inside `publish()`), never from `_process`.
- Unknown BUC never leaks (Task 1 wish test).
- `nhb_item.name` is truncated safely (256 bytes, `snprintf`).
- A Snapshot replaced before the game thread took it: invent/spells are state, not events, so the
  newest wins (no merging as with `events`).
