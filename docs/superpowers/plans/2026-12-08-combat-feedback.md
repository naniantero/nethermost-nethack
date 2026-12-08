# Combat Feedback Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Fights read in the 3D view: combat events from the Core, Hero HP bar and status panel, hit/miss/kill effects, falling monsters with blood and corpse models, a staged Hero death.

**Architecture:** A small `#ifdef LIBNH` patch in the fork records combat events into a buffer in `sys/libnh/libnhmain.c`; the bridge drains it into each Snapshot (`s.events`) next to `s.hp`, `s.hp_max`, `s.status`. A new `CombatFx` node (game/combat_fx.gd) plays effects over models `LevelView` hands it; HUD pieces (`HeroHpBar`, `StatusPanel`) live in main.tscn; `main.gd` stages the Hero's death. Monster models gain one-shot `attack`/`hurt`/`die` clips; the view falls back to tweens without them.

**Tech Stack:** C (NetHack fork, nhbridge), C++ godot-cpp (gdext), Godot 4.7 GDScript, Blender Python (art/monsters/build.py).

**Spec:** `docs/superpowers/specs/2026-12-08-combat-feedback-design.md`

## Global Constraints

- ADR 0003: the view only shows; the Core decides. No monster HP anywhere (numeric or vague).
- ADR 0004: fork changes are small, each wrapped in `#ifdef LIBNH`; commit them on the fork branch `nethack-godot`, then bump the submodule pointer in this repo. Don't push the fork without the developer's OK.
- Events about monsters only when the Hero can see them (`canspotmon(mon)`); Hero-target events always (the Hero feels them).
- Event shape: `{kind: String, x, y, from_x, from_y, mon: int}`; kinds `hit`, `miss`, `kill`, `hero_hit`, `hero_miss`, `hero_die`. Positions are map Tiles (Snapshot indexing `y * 80 + x`).
- Effects never block Commands, except the Hero death staging (the game is over; spec 4a).
- Events in one Snapshot play in order, `EVENT_STAGGER := 0.1` s apart.
- Blood pools don't persist across Level changes; no gore beyond the pool.
- Checks stay green:
  - `./host/test.sh`
  - `timeout 280 godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd`
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/level_lights_test.gd` (and the other `game/tests/*_test.gd`)
- Rebuild native after fork/bridge changes: README "Build the native side" (`make -C third_party/NetHack/src WANT_LIBNH=1 HACKDIR=. libnh.a`), `./host/build.sh`, `./gdext/build.sh`.

## Review Focus

- Hero kills a monster in one blow: `hit` then `kill` in one Snapshot, the monster already gone from it. The hit flash must land on the dying instance, not error or flash nothing (Task 3 test "hit then kill on a vanished monster").
- Two monsters of the same species, one dies: the pool must not hand the dying instance back to the survivor, nor make the survivor jump (Task 4 test "survivor keeps its instance").
- Corpse eaten/picked up next turn: corpse model gone in that Snapshot (Task 4 test "corpse goes with the object").
- Level change mid-effect (dying model, blood pool, floating word): nothing from the old Level stays (Task 4 test "level change clears blood and dying").
- Polymorphed Hero: HP bar uses `u.mh`/`u.mhmax` (Task 2 bridge code; checked by reading, wizard-mode look in Task 8).

---

### Task 1: Fork event hooks, bridge drain, host test

**Files:**
- Modify (fork): `third_party/NetHack/sys/libnh/libnhmain.c` (buffer), `third_party/NetHack/include/extern.h` (prototypes + enum, `#ifdef LIBNH`), `src/uhitm.c` (`hmon` ~819, `missum` ~5215), `src/mhitm.c` (`missmm` ~76, `hitmm` ~644), `src/mhitu.c` (`missmu` ~85, `hitmu` ~1144), `src/mon.c` (`mondead` ~3094), `src/end.c` (`really_done` ~1133)
- Modify: `bridge/nhbridge.h`, `bridge/nhbridge.c`, `host/nh_host.c`, `host/test.sh`

**Interfaces:**
- Produces (fork, `extern.h` under `#ifdef LIBNH`):
  - `enum { NHEV_HIT = 1, NHEV_MISS, NHEV_KILL, NHEV_HERO_HIT, NHEV_HERO_MISS, NHEV_HERO_DIE };`
  - `struct nh_combat_event { int kind, x, y, fx, fy, mon; };`
  - `void nh_event(int kind, int x, int y, int fx, int fy, int mon);` — appends to a static ring of `NH_EVENT_MAX 64`; when full, drops the new event.
  - `int nh_events_drain(struct nh_combat_event *out, int max);` — copies, empties, returns count.
- Produces (bridge, `nhbridge.h`):
  - `enum { NHB_EV_HIT = 1, NHB_EV_MISS, NHB_EV_KILL, NHB_EV_HERO_HIT, NHB_EV_HERO_MISS, NHB_EV_HERO_DIE };` (`_Static_assert` equal to `NHEV_*` in nhbridge.c)
  - `typedef struct { int kind, x, y, fx, fy, mon; } nhb_event;`
  - `int nhb_drain_events(nhb_event *out, int max);`
  - `void nhb_hp(int *hp, int *hpmax);` — `Upolyd ? u.mh : u.uhp`, same for max.
  - `int nhb_corpse_mon(int glyph);` — `glyph_to_body_corpsenm` for `glyph_is_body`, else -1.
  - `const char *nhb_status_text(int fld, const void *ptr, char *buf, int len);` — `BL_CONDITION`: names from botl.c `conditions[]` (`text[0]`) for set bits of `*(long *)ptr`, space-separated; other fields: `decode_mixed` of the string. Returns buf.
  - `void nhb_test_blind(long turns);` — test-only: `make_blinded(turns, FALSE)`.

Hook rules (one call each, at the line given):
- `hmon`: before `hmon_hitmon`, if `canspotmon(mon)`: `nh_event(NHEV_HIT, mon->mx, mon->my, u.ux, u.uy, monsndx(mon->data))`. (`hmon` is only called on a hit; also covers thrown hits.)
- `missum`: at entry, if `canspotmon(mdef)`: `NHEV_MISS` at mdef, from Hero.
- `hitmm`: after the `shade_miss` early return, if `canspotmon(mdef)`: `NHEV_HIT` at mdef from magr.
- `missmm`: after `pre_mm_attack`, if `canspotmon(mdef)`: `NHEV_MISS` at mdef from magr.
- `hitmu` (not `hitmsg`: `hitmsg` is skipped by some damage types and also called from uhitm.c): at entry, `NHEV_HERO_HIT` at Hero from mtmp, `mon = canspotmon(mtmp) ? monsndx(mtmp->data) : -1`.
- `missmu`: at entry, `NHEV_HERO_MISS`, same fields.
- `mondead`: right after `mndx = monsndx(mtmp->data)` (life-saving, vampire and vault-guard returns already passed; species already reverted to the true form the corpse will have), if `canspotmon(mtmp)`: `NHEV_KILL` at mtmp, from = same Tile, `mon = mndx`.
- `really_done`: at entry, if `how < PANICKED`: `NHEV_HERO_DIE` at Hero, from Hero, mon -1.
- Not covered (accepted): polymorphed Hero's non-weapon attacks (`hmonas` → `damageum`), monster missiles hitting the Hero (`thitu`). Projectiles are a later task (spec Non-goals).

Host: `nh_host` prints `event kind=<k> at=(x,y) from=(fx,fy) mon=<name>` for each drained event at each input wait (before handling the key). New script tokens: `@G<text>;` answers the next `getlin` with `<text>`; `@B` calls `nhb_test_blind(200)`. Env `NH_HOST_WIZARD=1` adds `-D` to nhmain's argv.

- [ ] **Step 1: Write the failing host tests** in `host/test.sh` (a runtime whose sysconf has `WIZARDS=*`):
  - "visible fight gives events": `NH_HOST_WIZARD=1 nh_host RT "^G@Gjackal;" + "FhFjFkFlFyFuFbFn" ×4 + "@Q"` (^G is byte 0x07). Expect at least one line `event kind=hero_hit` or `kind=hero_miss`, at least one `kind=hit` or `kind=miss` whose `at` is next to the Hero's `from`, and one `kind=kill ... mon=jackal`.
  - "unseen fight gives no monster events": same with `@B` before the F keys. Expect no `kind=hit`, `kind=miss` or `kind=kill` lines; `hero_hit`/`hero_miss` allowed.
- [ ] **Step 2: Run `./host/build.sh && ./host/test.sh`, expect the two new checks ❌** (no `event` lines).
- [ ] **Step 3: Implement** the fork hooks and buffer, the bridge functions, the host tokens. Rebuild libnh.a (README), `./host/build.sh`.
- [ ] **Step 4: Run `./host/test.sh`, expect `all passed`** (leak check included).
- [ ] **Step 5: Commit** in the fork (`Record combat events for the host (LIBNH)`), then in this repo: submodule pointer + bridge + host (`Combat events: fork hooks, bridge drain, host test`).

### Task 2: Snapshot carries events, HP, status; corpse species

**Files:**
- Modify: `gdext/src/nethack_bridge.cpp` (Snapshot struct ~59, `publish` ~124, `core_cb` ~289, `_process` dict ~600, `_bind_methods`), `gdext/src/nethack_bridge.h`
- Test: `game/tests/smoke_test.gd`

**Interfaces:**
- Consumes: Task 1 bridge functions.
- Produces (Snapshot dict):
  - `s.events`: `Array` of `Dictionary {kind: String, x: int, y: int, from_x: int, from_y: int, mon: int}`; kind strings `"hit","miss","kill","hero_hit","hero_miss","hero_die"`. Drained in `publish()`; events drained while a menu/prompt was up ride the next Snapshot.
  - `s.hp: int`, `s.hp_max: int` (from `nhb_hp` in `publish`).
  - `s.status: Dictionary` String → String, keys by `BL_*` index: `title str dx co in wi ch align score cap gold ene enemax xp ac hd time hunger hp hpmax leveldesc exp condition weapon armor terrain vers`. Filled from `shim_status_update` (`fld >= 0`, text via `nhb_status_text`); `BL_FLUSH`/`BL_RESET` ignored; kept across Snapshots in `work`. Empty strings for fields the Core left blank.
  - `static int NetHackBridge.corpse_species(glyph: int)` → `nhb_corpse_mon`.

- [ ] **Step 1: Write the failing smoke checks** after "Core starts and publishes a Snapshot":
  - `"snapshot has hero HP"`: `snap.hp is int and snap.hp > 0 and snap.hp_max >= snap.hp`
  - `"snapshot has events"`: `snap.events is Array`
  - `"status line reaches the Snapshot"`: `snap.status.get("hp", "") != "" and snap.status.get("leveldesc", "").begins_with("Dlvl")` (if the shim never calls `status_update`, this is where it shows: then fill `status` from `nhb_*` reads instead and note it in the commit)
  - `"corpse glyphs name their species"`: `NetHackBridge.corpse_species(-1) == -1`, and for every Snapshot glyph `g` with `glyph_name(g).ends_with(" corpse")`, `corpse_species(g) >= 0` (vacuous if none).
- [ ] **Step 2: Run smoke test, expect those ❌.**
- [ ] **Step 3: Implement** in nethack_bridge.cpp; `./gdext/build.sh`.
- [ ] **Step 4: Run smoke test, expect all ✅.**
- [ ] **Step 5: Commit** `Snapshot: combat events, Hero HP, status line, corpse species`

### Task 3: CombatFx — flash, stagger, lunge, dust, floating words

**Files:**
- Create: `game/combat_fx.gd`
- Modify: `game/level_view.gd` (`apply`, `_build_cards`, `_place_model`, new tile→model map)
- Test: `game/tests/combat_fx_test.gd` (create; `check()`/`fails` style of level_lights_test.gd)

**Interfaces:**
- Consumes: `s.events` (Task 2 shape). Tests build synthetic Snapshots like `level_lights_test.gd snap()`, plus `events`, `hp`, `hp_max`, `glyphs`. Species ids in tests: find by looping `NetHackBridge.monster_name(i)` for `"jackal"`.
- Produces:
  - `class_name CombatFx extends Node3D`; constants `EVENT_STAGGER := 0.1`, `WORD_TIME := 0.8`, `WORD_RISE := 0.6`, `FLASH_TIME := 0.25`, `FLASH_COLOR := Color(1, 0.15, 0.1, 0.6)`, `KNOCK := 0.15`, `KNOCK_TIME := 0.2`, `LUNGE := 0.3`, `LUNGE_TIME := 0.25`.
  - `func play(events: Array, view: LevelView) -> void` — schedules each event `i * EVENT_STAGGER` later (a timer per event, never awaited by `apply`).
  - `func word(at: Vector3, text: String, color: Color) -> Label3D` — billboard Label3D rising `WORD_RISE` and fading over `WORD_TIME`, then freed. Words: hit `"Hit"` (warm white), miss `"Miss"` (grey), kill `"Killed"` (orange-red), hero_miss `"Miss"` over the Hero.
  - `func flash(model: Node3D) -> void` — every `MeshInstance3D` under it gets one shared unshaded `material_overlay` (FLASH_COLOR, alpha tweened to 0 over `FLASH_TIME`, then overlay cleared).
  - `func knock(model: Node3D, away: Vector3) -> void`, `func lunge(model: Node3D, toward: Vector3) -> void` — tween the model's *body* (first child for monster models; `_hero_body` for the Hero), out and back, so walk tweens on the root aren't disturbed.
  - `func dust(at: Vector3) -> void` — one-shot `CPUParticles3D`, ~8 grey particles, 0.4 s, freed after.
  - In `LevelView`: `var fx: CombatFx` (child, made in `_ready`); `var _tile_models := {}` Vector2i → Node3D, rebuilt in `_build_cards` from placed models; `func model_at(tile: Vector2i) -> Node3D` — the Hero's root if `tile == _hero_tile`, else `_tile_models`, else `_dying` (Task 4), else null; `func body_of(model: Node3D) -> Node3D`.
  - Effects per kind: `hit` → flash + knock target away from `from`, lunge attacker at `from` (if a model is there), word. `miss` → dust at target, lunge attacker, word. `hero_hit` → flash + knock Hero, lunge attacker. `hero_miss` → lunge attacker, word over Hero. Missing models: skip that part, still show the word.
  - `apply(s)` calls `fx.play(s.get("events", []), self)` last.

- [ ] **Step 1: Write the failing tests** in `combat_fx_test.gd`:
  - "hit shows a word over the target": jackal at (20,10), Hero at (19,10), event hit at (20,10) from (19,10); after 0.05 s a visible Label3D with text "Hit" exists under `view.fx`, x≈20.
  - "hit flashes the target": the jackal model's MeshInstance3D has a non-null `material_overlay` 0.05 s after.
  - "flash clears": after `FLASH_TIME + 0.1` s, overlay null.
  - "events are staggered": two events (miss, hit) → at 0.05 s one word, at 0.15 s two.
  - "word goes away": after `WORD_TIME + 0.2` s no Label3D under fx.
  - "miss lunges the attacker, not its root": jackal attacks Hero (`hero_miss`); jackal root position unchanged, body position moved toward the Hero at ~`LUNGE_TIME / 2`.
  - "apply never waits": `apply` returns within the same frame when given 10 events (time the call: < 50 ms, and no `await` inside).
  - "hit then kill on a vanished monster" is in Task 4.
- [ ] **Step 2: Run, expect FAIL** (CombatFx not found).
  `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/combat_fx_test.gd`
- [ ] **Step 3: Implement** `combat_fx.gd` and the LevelView hooks.
- [ ] **Step 4: Run combat_fx_test, level_lights_test, smoke test: green.**
- [ ] **Step 5: Commit** `Combat: hit/miss flashes, staggers, lunges and floating words`

### Task 4: Monster death — fall, blood pool, corpse model

**Files:**
- Modify: `game/combat_fx.gd`, `game/level_view.gd` (`apply`, `_build_cards`, `_place_model`, `reset`)
- Test: `game/tests/combat_fx_test.gd`

**Interfaces:**
- Consumes: Task 3 `CombatFx`, `model_at`; `NetHackBridge.corpse_species` (Task 2).
- Produces:
  - Constants in `CombatFx`: `FALL_TIME := 0.4`, `SINK_TIME := 1.0`, `SINK_DEPTH := 0.4`, `BLOOD_SIZE := 0.9`, `BLOOD_SPREAD := 1.5`, `BLOOD_FADE := 60.0` (seconds of real time), `BLOOD_COLOR := Color(0.35, 0.02, 0.02, 0.85)`, `CORPSE_SHADE := Color(0, 0, 0, 0.45)`.
  - `LevelView._dying := {}` Vector2i → Node3D. In `apply`, **before** `_build_cards`: for each `kill` event, take the model drawn at that Tile in the last Snapshot (`_tile_models`) out of its species pool (`_models[id].erase`) into `_dying`. So the pool never reuses it and a surviving same-species monster keeps its own instance.
  - `func fall(model: Node3D, corpse_follows: bool) -> void` — plays the model's `die` clip if it has one (Task 7), else tips the body 90° about its forward axis over `FALL_TIME`; then if `corpse_follows`, frees it at `FALL_TIME`; else sinks `SINK_DEPTH` and fades (overlay alpha → transparent via the flash overlay mechanism) over `SINK_TIME`, then frees. Removes itself from `view._dying` when freed.
  - `func blood(at: Vector3) -> Decal` — one `Decal` per kill (size `Vector3(BLOOD_SIZE, 0.6, BLOOD_SIZE)`, procedurally made irregular radial `ImageTexture` cached once), scale tweened 0.3 → 1 over `BLOOD_SPREAD`, modulate alpha → 0 over `BLOOD_FADE`, then freed. Kept in `CombatFx._blood`.
  - `func clear() -> void` — frees blood, dying models, words. `LevelView` calls it when the Level changes and in `reset()`.
  - Corpses in `_build_cards`: an `G_OBJECT` Tile whose `corpse_species(glyphs[i]) >= 0` and whose species has a model gets a pooled corpse instance (`_corpses` dict per species, separate from `_models`) instead of the Card: body rotated 90° onto its side, lowered to lie on the floor, AnimationPlayer stopped, `material_overlay` = `CORPSE_SHADE` (darker still when not `F_CANSEE`, as Cards are). A corpse on a Tile with a `kill` event this Snapshot stays hidden until `FALL_TIME` (the falling model hands over). Unused corpse instances are hidden each Snapshot. Corpse with no model keeps its Card.

- [ ] **Step 1: Write the failing tests:**
  - "killed monster falls": Snapshot 1 jackal at (20,10); Snapshot 2 without it, event kill at (20,10); right after apply the same instance is still visible at (20,10); after `FALL_TIME + SINK_TIME + 0.2` s it is freed (`is_instance_valid` false).
  - "hit then kill on a vanished monster": Snapshot 2 events [hit, kill] at (20,10); no error, the dying instance gets a flash overlay.
  - "survivor keeps its instance": Snapshot 1 jackals at (20,10) and (22,10); Snapshot 2 only (22,10), kill at (20,10); the instance at (22,10) is the same object as before and its position didn't change; the dying one is a different object.
  - "kill leaves blood": one visible `Decal` under fx near (20, 0, 10).
  - "corpse model replaces the % Card": Snapshot 2 has a jackal corpse glyph at (20,10) (find it: glyph `g` with `NetHackBridge.glyph_name(g) == "jackal corpse"`, scanning 0..10000), `gclass` `G_OBJECT`, `chars` `%`; after `FALL_TIME + 0.1` s a visible jackal corpse instance lies at (20,10) (`abs(rotation.z)` or body tilt ≈ 90°) and no visible Card at that Tile.
  - "corpse goes with the object": Snapshot 3 without the object → no visible corpse instance.
  - "corpse without a model keeps its Card": a corpse glyph of a species with no glb → a Card `%` at the Tile.
  - "level change clears blood and dying": Snapshot with `depth` 2 → no Decal, no dying model.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run combat_fx_test, level_lights_test, smoke test: green.**
- [ ] **Step 5: Commit** `Combat: killed monsters fall, bleed and leave corpse models`

### Task 5: Hero HP bar, status panel, "-N"

**Files:**
- Create: `game/hero_hp_bar.gd`, `game/status_panel.gd`
- Modify: `game/main.tscn` (new CanvasLayer `Hud` holding `HpBar` and `Status`, layer above Messages, below Menu), `game/main.gd` (`_on_snapshot`), `game/level_view.gd` (`-N` word)
- Test: `game/tests/hud_test.gd` (create)

**Interfaces:**
- Consumes: `s.hp`, `s.hp_max`, `s.status` (Task 2), `CombatFx.word` (Task 3).
- Produces:
  - `class_name HeroHpBar extends Control`: `static func hp_color(frac: float) -> Color` — green `Color(0.3, 0.85, 0.3)` at 1.0, yellow `Color(0.95, 0.85, 0.2)` at 0.5, red `Color(0.9, 0.2, 0.15)` at 0.0, linear between (frac clamped to 0..1). `func set_hp(hp: int, hp_max: int)`; `func place(screen_pos: Vector2)` — main calls it every frame with `cam.unproject_position(level.hero_position() + Vector3(0, 1.7, 0))`. Size about 48×6 px, dark backing, fill width ∝ hp/hp_max.
  - `class_name StatusPanel extends PanelContainer`: `static func lines(status: Dictionary) -> PackedStringArray` — two lines as tty shows them: line 1 `title str dx co in wi ch align` (non-empty values joined by two spaces), line 2 `leveldesc gold hp(hpmax) ene(enemax) ac xp/exp time hunger cap condition`, where the Core's own formatted strings are used as given (they carry labels like `St:`, `HP:`). `func apply(s: Dictionary)`. Anchored top-left, small monospace.
  - In `LevelView`: `var _last_hp := -1`; in `apply`, when `_same_level` and `s.hp < _last_hp`: `fx.word(hero + up, "-%d" % (_last_hp - s.hp), Color(1, 0.25, 0.2))` (any HP drop, not only `hero_hit`: the bar dropped, the number says why).

- [ ] **Step 1: Write the failing tests** (`hud_test.gd`):
  - "hp colour ends": `hp_color(1.0)` ≈ green, `hp_color(0.5)` ≈ yellow, `hp_color(0.0)` ≈ red, `hp_color(0.3)` between yellow and red (r high, g between).
  - "bar follows hp": `set_hp(5, 20)` → fill width ≈ 0.25 × full width; `set_hp(0, 0)` no division error, width 0.
  - "status lines": `lines({"title": "Hero the Stripling", "str": "St:17", "leveldesc": "Dlvl:1", "hp": "HP:14", "hpmax": "(16)", "condition": "Stun"})` → line 1 starts with `"Hero the Stripling  St:17"`, line 2 contains `"Dlvl:1"`, `"HP:14(16)"` and `"Stun"`.
  - "HP drop floats -N": LevelView apply hp 16 then hp 12 same level → a Label3D "-4" under fx.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement**, wire into main.tscn/main.gd.
- [ ] **Step 4: Run hud_test and smoke test: green.** Add smoke check `"HP bar shows"`: `main.hud_hp.visible` after the first Snapshot.
- [ ] **Step 5: Commit** `HUD: Hero HP bar, status panel, HP drop numbers`

### Task 6: Hero death staging

**Files:**
- Modify: `game/main.gd`, `game/main.tscn` (CanvasLayer `Fade` with a full-rect black `ColorRect`, layer above Hud, below Menu), `game/follow_camera.gd`, `game/combat_fx.gd`
- Test: `game/tests/hud_test.gd`

**Interfaces:**
- Consumes: `hero_die` event (Task 2), `CombatFx.fall` (Task 4).
- Produces:
  - `FollowCamera.var zoom := 1.0` (offset is `offset * zoom`); `func close_in(to: float, secs: float) -> void` tweens zoom; `reset_zoom()` sets 1.0.
  - Constants in main.gd: `DEATH_STAGE := 2.0`, `DEATH_ZOOM := 0.55`, `DEATH_FADE := 0.8`.
  - `main._on_snapshot`: if any event has kind `hero_die`: `level.apply(s)` now (CombatFx collapses the Hero: `fall(hero_body, true)`-style tip, not freed), `cam.close_in(DEATH_ZOOM, DEATH_STAGE)`, fade ColorRect alpha 0 → 1 over `DEATH_FADE` starting at `DEATH_STAGE - DEATH_FADE`; after `DEATH_STAGE` s the rest of `_on_snapshot` (messages, menu, prompt ring) runs. Commands are ignored while staging (`_staging` flag checked in `_send_key`/`_send_menu`/clicks). `_start()` clears the fade, `cam.reset_zoom()`, and LevelView `reset()` stands the Hero up.
  - `func staging() -> bool` on main, for tests.

- [ ] **Step 1: Write the failing tests** (`hud_test.gd`, instancing main.tscn without starting the bridge: call `main._on_snapshot` directly with a synthetic Snapshot carrying `hero_die` and a prompt "Do you want your possessions identified?"):
  - "death stages before the questions": right after, `main.staging()` true, `main.messages.prompt_text() == ""`, fade alpha ≈ 0; after `DEATH_STAGE + 0.1` s: `staging()` false, prompt text shown, fade alpha ≈ 1, `cam.zoom` ≈ `DEATH_ZOOM`.
  - "keys wait while staging": `_send_key` during staging sends nothing (bridge stub counts calls, or `_awaiting` stays false).
  - "new game clears the fade": after `_start()`-equivalent reset, alpha 0, zoom 1.
  If main.tscn can't load headless without starting a game, factor the staging into a `DeathStage` helper node (`game/death_stage.gd`) with `start(cam, fade, then: Callable)` and test that instead.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run hud_test, smoke test: green.**
- [ ] **Step 5: Commit** `Hero death: collapse, camera in, fade, then the tombstone`

### Task 7: attack / hurt / die clips for every body plan

**Files:**
- Modify: `art/monsters/build.py` (new `ONESHOT_ANIMS` next to `DEFAULT_ANIMS` ~619; merge at `ANIMS = ...` ~797), `game/combat_fx.gd` / `game/level_view.gd` (`_play_once`)
- Regenerate: `game/models/monsters/*.glb` via `art/monsters/build_all.sh`
- Test: `game/tests/combat_fx_test.gd`

**Interfaces:**
- Produces:
  - `ONESHOT_ANIMS[plan] = {"attack": …, "hurt": …, "die": …}` for all seven plans, in the existing channel format. Pulses use `"rate": 0.5` (sin over half a turn: 0 → peak → 0); `die` uses `"rate": 0.25` (0 → peak, held at the end). attack: body `loc y` forward ~0.08 and head/arms pitch; hurt: body `loc y` back ~0.05 and head `rot x` up; die: body `rot y` 85–90° (tip onto its side) plus a small `loc z` drop. Frames: attack 12, hurt 10, die 16.
  - Merge rule: after `ANIMS` is chosen (JSON, preset or default), add each `ONESHOT_ANIMS[D["plan"]]` clip the JSON didn't define. Species JSON never needs editing.
  - `LevelView._play_once(anim: AnimationPlayer, name: String) -> bool` — sets that clip's `loop_mode = LOOP_NONE`, plays it, queues `idle` after (not for `die`); false when the clip is missing (caller tweens instead). `CombatFx` uses `attack` instead of the lunge tween, `hurt` alongside the flash (knock tween stays), `die` instead of the tip tween.

- [ ] **Step 1: Write the failing test:** "models carry combat clips": load `res://models/monsters/jackal.glb` and `valkyrie.glb`; their AnimationPlayer has `attack`, `hurt`, `die`, plus `idle` and `walk`.
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement** build.py change; rebuild a few to look at (`blender -b -P art/monsters/build.py -- jackal glb`), then all: `art/monsters/build_all.sh` (expect `imported 318 models` or the current count); `_play_once` and its use in CombatFx.
- [ ] **Step 4: Run** combat_fx_test (all, including Task 3–4 tests, which must still pass with clips present), smoke test.
- [ ] **Step 5: Commit** `Monster models: attack, hurt and die clips; the view plays them`

### Task 8: Developer look

- [ ] Run the game, fight a jackal pack (wizard mode: `^G` jackal ×4 near the Hero). 👉 developer looks at: words, flashes, falls, blood, corpses, HP bar, status panel, and a death (`#wizkill`/let them win or `^G` soldier ants).
- [ ] Tune constants from the developer's notes; commit `Combat feedback: tuning after a look`.
- [ ] Update `GLOSSARY.md` if new terms stuck (Event, Corpse model).
