# Tile names Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Name what a Tile holds — as a mouse tooltip and in the Command ring's middle — from its Glyph alone.

**Architecture:** The Bridge adds each Tile's Glyph number to the Snapshot and a static
`NetHackBridge.glyph_name(glyph)` that reads only the Core's tables (`mons[]`, `objects[]`,
`defsyms[]`). `TileCommands.describe` uses it; a new `TileTip` CanvasLayer shows it next to the
mouse after a rest. No farlook, no game-state reads (ADR 0003 unchanged).

**Tech Stack:** C (bridge/nhbridge.c), C++ GDExtension (gdext/src), GDScript (Godot 4.7).

**Spec:** `docs/superpowers/specs/2026-12-07-tile-names-design.md`

## Global Constraints

- Names only from the Glyph; never reveal more than the screen shows (unidentified items: appearance).
- Hero's own Tile: "You".
- Tooltip after resting **0.3 s** on one Tile; none for plain Tiles: floor, corridor, wall, stone,
  unexplored (dark part of a room is floor).
- Smoke test stays green: `timeout 280 godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd`.
  Headless viewport is 64×64 px: drive UI by calling handlers / emitting `gui_input`, not
  `push_input` at screen points.
- Rebuild native side with `/Users/janimatkala/dev/nethack/gdext/build.sh` after C/C++ changes.

## Review Focus

- `glyph_name` called from the main thread while the Core thread runs: must only read tables, no
  allocation in the Core, no static buffer shared with the Core (copy into a Godot String at once).
- Out-of-range or effect Glyphs (zap, explosion, swallow, `GLYPH_NOTHING`, unexplored, -1): return "" without crashing. Test in Task 1.
- Remembered Tile whose monster left: Glyph is whatever the Core last printed there — name follows it, no stale monster name. (Bridge already keeps last printed per Tile.)
- Tooltip stays when a Snapshot changes the Tile under a still mouse: must refresh or hide. Test in Task 3.
- Tooltip near the right/bottom edge must stay on screen. Test in Task 3.

---

### Task 1: Glyphs in the Snapshot + `glyph_name`

**Files:**
- Modify: `bridge/nhbridge.h`, `bridge/nhbridge.c` (add `const char *nhb_glyph_name(int glyph, char *buf, int len)`)
- Modify: `gdext/src/nethack_bridge.h`, `gdext/src/nethack_bridge.cpp` (Snapshot `int32_t glyph[N]`, init to `GLYPH_UNEXPLORED`-equivalent value -1 on level reset like `mon`; `d["glyphs"]`; static `glyph_name`)
- Test: `game/tests/smoke_test.gd`

**Interfaces:**
- Produces: Snapshot key `glyphs: PackedInt32Array` (one per Tile, -1 = nothing printed);
  `static func NetHackBridge.glyph_name(glyph: int) -> String`.

- [ ] **Step 1: Write the failing smoke checks** (after "monsters carry their species"):
  - `check("pet is named tame", ...)`: some non-Hero Tile with `monsters[i] >= 0` has
    `glyph_name(glyphs[i]).begins_with("tame ")` (the starting pet stands next to the Hero).
  - `check("stairs are named", ...)`: some Tile with terrain `T_STAIRS_UP`/`T_STAIRS_DOWN` whose
    `gclass == G_TERRAIN` has a name containing `"staircase"`.
  - `check("odd glyphs are nameless", glyph_name(-1) == "" and glyph_name(999999) == "")`.
- [ ] **Step 2: Run smoke test, expect those three ❌** (missing key / method).
- [ ] **Step 3: Implement `nhb_glyph_name`** — rules (check in this order, writing into `buf`):
  - pet (`glyph_is_pet`): `"tame " + mons[glyph_to_mon].pmnames[NEUTRAL]`
  - other monster / ridden / detected: species name
  - `glyph_is_invisible`: `"unseen creature"`; `glyph_is_warning`: `"warning"`
  - `glyph_is_body` (corpse): `"<species> corpse"`; `glyph_is_statue`: `"statue of a <species>"`
  - other `glyph_is_object`: `OBJ_DESCR(objects[otyp])` if non-NULL else `OBJ_NAME(objects[otyp])`
  - `glyph_is_cmap` (incl. altars, traps) with `gclass == NHB_G_TERRAIN` per `nhb_decode_glyph`'s rule: `defsyms[idx].explanation`
  - everything else (effects, unexplored, nothing, out of range): `""`
  Snapshot: store `g.glyph` in `on_print_glyph` next to `mon`.
- [ ] **Step 4: Build and run smoke test, expect all ✅.**
- [ ] **Step 5: Commit** `Bridge: Tile Glyphs in the Snapshot and their names`.

### Task 2: `TileCommands.describe` and `is_plain`

**Files:**
- Modify: `game/tile_commands.gd` (`describe`, new `is_plain`)
- Test: `game/tests/tile_commands_test.gd`

**Interfaces:**
- Consumes: Task 1 `glyphs`, `glyph_name`.
- Produces: `static func TileCommands.describe(s: Dictionary, tile: Vector2i) -> String` (Hero →
  "You", else `glyph_name(s.glyphs[i])`; the terrain `match` goes); `static func
  TileCommands.is_plain(s: Dictionary, tile: Vector2i) -> bool` (true for `gclass` `G_UNEXPLORED`, or
  `G_TERRAIN` with terrain in `T_NONE, T_STONE, T_WALL, T_FLOOR, T_CORRIDOR`; never for the Hero's Tile).

- [ ] **Step 1: Failing tests** in `tile_commands_test.gd`: test `snapshot()` gains
  `"glyphs"` (filled -1). Checks: `describe(s, hero) == "You"`; `is_plain` true on a floor Tile,
  false with `gclass = G_MONSTER`, false with terrain `T_DOOR_OPEN`, true with `T_WALL`.
  (Names for real Glyphs are covered by the smoke test; no Core here.)
- [ ] **Step 2: Run** `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/tile_commands_test.gd` — expect ❌ on `is_plain`.
- [ ] **Step 3: Implement both.**
- [ ] **Step 4: Run tile_commands_test and smoke test — all ✅.**
- [ ] **Step 5: Commit** `Ring: names every Tile from its Glyph`.

### Task 3: `TileTip` mouse tooltip

**Files:**
- Create: `game/tile_tip.gd` (`class_name TileTip extends CanvasLayer`, `layer = 1`: over the MessageLog (layer 1 default, Tip added after it in the scene), under the MenuOverlay (2) and ring (3))
- Modify: `game/main.tscn` (node `Tip`), `game/main.gd` (mouse motion branch in `_unhandled_input`, refresh in `_on_snapshot`, hide on button press / ring or menu open)
- Test: `game/tests/smoke_test.gd`

**Interfaces:**
- Consumes: Task 2 `describe`, `is_plain`.
- Produces: `TileTip.hover(at: Vector2, tile: Variant, text: String) -> void` (tile `null` or
  text "" hides; same tile keeps the timer; new tile restarts it); `TileTip.hide_tip() -> void`;
  `TileTip.shown() -> String` (visible text or ""); const `DELAY := 0.3`.
  main: `var _hover_at: Variant` (last mouse point over the Level) re-evaluated in `_on_snapshot`.

- [ ] **Step 1: Failing smoke checks** — calling `main._unhandled_input(_motion(p))` where `p =
  main.cam.unproject_position(Vector3(x, 0, y))` for the pet's Tile:
  - right away `main.tip.shown() == ""`; after `await create_timer(0.4).timeout` it equals
    `TileCommands.describe(snap, petTile)`.
  - motion to a plain floor Tile → `shown() == ""`.
  - `tip.hover(Vector2(10000, 10000), tile, "x")` then wait 0.4 s: tip label rect inside the viewport rect.
  - after the pet Tip shows, send a key that makes a new Snapshot; if the pet Tile's name changed, `shown()` is the new name or "".
- [ ] **Step 2: Run smoke test, expect ❌.**
- [ ] **Step 3: Implement** — a `PanelContainer` + `Label` styled like the ring (`RadialMenu.FILL`, `TEXT`), offset ~16 px right/below the pointer, clamped to the viewport; `mouse_filter = IGNORE`. Main hides it on any mouse button, when `menu.is_open()` or `ring.is_open()`, and ignores emulated mouse from touch.
- [ ] **Step 4: Run smoke test — all ✅. Then `godot --path /Users/janimatkala/dev/nethack/game` and hover a monster, stairs, a door; screenshot.**
- [ ] **Step 5: Commit** `Tip: name the Tile under the mouse`.

### Task 4: Docs

- [ ] README Status: row "Tile names: mouse tooltip and ring middle, from the Glyph (spec 2026-12-07)" — done, verified by smoke test + screenshot. Plan step 5 untouched.
- [ ] Commit `README: Tile names`.
