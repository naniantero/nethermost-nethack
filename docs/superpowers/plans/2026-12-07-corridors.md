# Corridors Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Corridors read as tunnels through dark rock: rock blocks beside corridors with wobbly, non-grid faces, continuous corridor ground, and ground that stays under monsters and objects.

**Architecture:** LevelView remembers each Tile's last known terrain (reset on a Level change keyed by dungeon number + depth) and builds blocks, fog and lights from it. Stone Tiles touching a corridor get a new "rock"/"front_rock" block kind; BLOCK_SHADER gains SURF_ROCK with a world-space vertex displacement field and a rough fragment surface.

**Tech Stack:** Godot 4 (GDScript, spatial shader), C bridge (`bridge/nhbridge.c`), GDExtension C++ (`gdext/src/nethack_bridge.cpp`).

**Spec:** `docs/superpowers/specs/2026-12-07-corridors-design.md`

## Global Constraints

- ADR 0003 fog semantics unchanged; FogMask dilation of `T_NONE`/`T_STONE` stays as is.
- Level 80 × 21; Tile (x, y) at world (x, 0, y).
- Rock: full WALL_H (1.2) unless `is_front_wall` → FRONT_WALL_H (0.25).
- Corridor block 1.0 × 0.08 × 1.0 at y -0.04.
- Rock wobble: x/z offset from world-position noise, about ±0.12; top y offset about ±0.08 (full rock); no vertex below y = 0.
- Rock base colour about Color(0.24, 0.22, 0.2).
- Headless MultiMesh keeps no instance data: tests check static helpers and LevelView fields.
- New global classes: `godot --headless --path /Users/janimatkala/dev/nethack/game --import` once before tests.
- Checks (all from any folder):
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/fog_mask_test.gd`
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/block_surface_test.gd`
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/light_layout_test.gd`
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/corridor_test.gd` (new)
  - `timeout 280 godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd`
  - `godot --path /Users/janimatkala/dev/nethack/game -s res://tests/shader_check.gd 2>&1 | grep -iE "shader|error"; echo done`
  - Each test prints `✅`/`❌` lines and ends with `all passed`.

## Review Focus

1. Rock south of an east–west corridor must be `front_rock`, or the Hero is hidden. → Task 3 test "south of corridor is front_rock".
2. Same-depth Level hop (Quest portal) must clear remembered terrain. → Task 1 test "dnum change snaps", Task 2 test "level change resets known".
3. Snapshot without `dnum` (old test snapshots, model_preview) must not crash and counts as dnum 0. → Task 1 test "missing dnum ok".
4. Corridor on the map border (x 0/79, y 0/20): out-of-bounds neighbours are not rock and don't crash. → Task 3 test "border corridor".
5. A Tile first seen with an object on it stays `T_NONE` (no invented ground). → Task 2 test "never seen stays none".

---

### Task 1: Level key (dungeon number in the Snapshot)

**Files:**
- Modify: `bridge/nhbridge.h:92-93`, `bridge/nhbridge.c:41-46` (`nhb_hero`)
- Modify: `gdext/src/nethack_bridge.cpp:73,133,595`
- Modify: `game/level_view.gd` (`apply`, `_apply_fog`, `_fog_depth`)
- Test: `game/tests/block_surface_test.gd`, `game/tests/smoke_test.gd`

**Interfaces:**
- Produces: Snapshot key `"dnum": int` (`u.uz.dnum`). `LevelView._level_changed(s: Dictionary) -> bool`, called once at the top of `apply`, true on the first Snapshot or when `Vector2i(s.get("dnum", 0), s.get("depth", 0))` differs from the stored `_level: Vector2i`; it updates `_level`. `_apply_fog` takes `changed: bool` instead of `depth`.

- [ ] **Step 1: Write the failing tests.** In `block_surface_test.gd` after "depth change snaps": apply `snap(2)` with `"dnum": 3` → check "dnum change snaps" `_fog_blend == 1.0`; apply same again → `_fog_blend == 0.0` ("same level fades"); apply a snap with `dnum` erased → check "missing dnum ok". In `smoke_test.gd`, where Snapshot keys are checked (or next to the `depth` check), add check "snapshot has dnum" `s.has("dnum") and s.dnum is int`.
- [ ] **Step 2: Run block_surface_test** → expect ❌ "dnum change snaps".
- [ ] **Step 3: Implement.** `nhb_hero(int *x, int *y, int *depth, int *dnum)`, `*dnum = u.uz.dnum;`. gdext: `int dnum = 0;` in the work struct, pass it, `d["dnum"] = s.dnum;`. Rebuild: `/Users/janimatkala/dev/nethack/gdext/build.sh`. LevelView: `_level_changed` as above, replacing the `_fog_depth` logic.
- [ ] **Step 4: Run block_surface_test and smoke_test** → all passed.
- [ ] **Step 5: Commit** `Corridors: Level key carries the dungeon number`.

### Task 2: Remembered terrain

**Files:**
- Modify: `game/level_view.gd` (`apply`, new `_known`, `merge_terrain`)
- Create: `game/tests/corridor_test.gd` (same `check`/`_initialize` pattern as `fog_mask_test.gd`, quits with fails count)

**Interfaces:**
- Consumes: `_level_changed(s)` from Task 1.
- Produces: `static func merge_terrain(known: PackedByteArray, terrain: PackedByteArray) -> PackedByteArray` — returns a new array: `terrain[i]` where it is not `T_NONE`, else `known[i]`; if `known.size() != terrain.size()`, returns `terrain.duplicate()`. `var _known: PackedByteArray`. In `apply`: `_known = terrain.duplicate() if changed else merge_terrain(_known, terrain)`; `_build_blocks`, `FogMask.build` and `_build_lights` get `_known`; `_build_cards` still gets `s`.

- [ ] **Step 1: Write the failing tests** in `corridor_test.gd`:
  - "merge keeps known under none": known[5] = T_CORRIDOR, terrain[5] = T_NONE → result[5] == T_CORRIDOR.
  - "merge takes new terrain": known[5] = T_CORRIDOR, terrain[5] = T_DOORWAY → T_DOORWAY.
  - "merge size mismatch": empty known → result == terrain.
  - "never seen stays none": both T_NONE → T_NONE.
  - "apply remembers": `LevelView.new()` added to root, apply a Snapshot (build like `block_surface_test.snap`) with a corridor at (10, 5), then one with T_NONE there and same dnum/depth → `view._known[5 * 80 + 10] == T_CORRIDOR`.
  - "level change resets known": then apply with depth + 1 and T_NONE there → `_known[...] == T_NONE`.
- [ ] **Step 2: Run** `--import` once, then corridor_test → ❌ (merge_terrain missing).
- [ ] **Step 3: Implement** as in Interfaces.
- [ ] **Step 4: Run** corridor_test, block_surface_test, fog_mask_test, light_layout_test → all passed.
- [ ] **Step 5: Commit** `Corridors: LevelView remembers terrain under glyphs`.

### Task 3: Rock placement and full-width corridor ground

**Files:**
- Modify: `game/level_view.gd` (`_ready`, `_build_blocks`, new `rock_kind`, `SURF_ROCK` enum value)
- Test: `game/tests/corridor_test.gd`, `game/tests/block_surface_test.gd`

**Interfaces:**
- Produces: `static func rock_kind(terrain: PackedByteArray, x: int, y: int) -> String` returning `""`, `"rock"` or `"front_rock"`. `SURF_ROCK` appended to the surface enum (value 5). Blocks `"rock"` (box 1 × WALL_H × 1, y WALL_H/2) and `"front_rock"` (1 × FRONT_WALL_H × 1, y FRONT_WALL_H/2), colour Color(0.24, 0.22, 0.2), surface SURF_ROCK. Task 4 swaps their meshes for subdivided ones.

Rule (the diagonal pinch, which the signature does not determine):
```
"" unless terrain_at(x, y) == T_STONE and some 8-neighbour is T_CORRIDOR
"front_rock" if is_front_wall(terrain, x, y)
"front_rock" if for some dx, dy in ±1: (x+dx, y) and (x, y+dy) are T_CORRIDOR
             and (x+dx, y+dy) is not T_CORRIDOR      # inside a diagonal step
"rock" otherwise
```

- [ ] **Step 1: Write the failing tests** in `corridor_test.gd` (all-stone level, corridors placed per test):
  - "north of corridor is rock": corridor (10..14, 5), stone (12, 4) → "rock".
  - "south of corridor is front_rock": stone (12, 6) → "front_rock".
  - "end of corridor is rock": stone (15, 5) → "rock".
  - "far stone is nothing": (12, 8) → "".
  - "non-stone is nothing": (12, 5) → "".
  - "diagonal step is cut": corridor (20, 10) and (21, 11) only; (21, 10) and (20, 11) → "front_rock".
  - "L-bend corner stays rock": corridor (30, 11), (31, 11), (31, 10); stone (30, 10) → "rock" (opposite corner (31, 11) is corridor, so not a diagonal step).
  - "border corridor": corridor (0..3, 0) → (0, 1) "front_rock", no error at (0, 0)'s out-of-bounds neighbours; `rock_kind(t, -1, 0) == ""`.
  - In `block_surface_test.gd` add `"rock": SURF_ROCK, "front_rock": SURF_ROCK` to the surface table.
- [ ] **Step 2: Run** corridor_test → ❌.
- [ ] **Step 3: Implement** `rock_kind`; in `_build_blocks` add `T_STONE:` → append to `xf[kind]` when kind != ""; corridor block size → `Vector3(1, 0.08, 1)`.
- [ ] **Step 4: Run** corridor_test, block_surface_test, fog_mask_test → all passed.
- [ ] **Step 5: Commit** `Corridors: rock blocks beside corridors, full-width ground`.

### Task 4: Rock look (wobble + surface)

**Files:**
- Modify: `game/level_view.gd` (BLOCK_SHADER `vertex()`/`fragment()`, new `surf_rock`, uniforms, rock meshes in `_ready`, `_box` gains subdivisions)
- Create: `game/tests/corridor_preview.gd` (pattern: `tests/model_preview.gd`; fake Snapshot with a lit room, a door, an east–west corridor, a diagonal step and an L-bend, Hero in the corridor; saves the PNG to the path given after `--` on the command line (use the session scratchpad))
- Test: `game/tests/shader_check.gd` (unchanged, must stay clean)

**Interfaces:**
- Consumes: `SURF_ROCK`, block names from Task 3.
- Produces: shader uniforms `rock_wobble` (default 0.12) and `rock_top_wobble` (0.08 for "rock", 0.03 for "front_rock"), set in `_add_block`/`_block_material` for rock kinds. `_box(size: Vector3, subdiv := Vector3i.ZERO) -> BoxMesh`; rock meshes use about (4, 4, 4) for "rock", (4, 1, 4) for "front_rock".

- [ ] **Step 1: Vertex displacement.** In `vertex()`, when `surface == 5`: from the world position `w` of the undisplaced vertex, add `rock_wobble * (vec2(noise(w.xz * 1.7 + w.y * 0.9), noise(w.zx * 1.7 - w.y * 0.9 + 17.0)) * 2.0 - 1.0)` to x/z, and for top-face vertices only (local `VERTEX.y` at the box's top) add `rock_top_wobble * (noise(w.xz * 2.3) * 2.0 - 1.0)` to y. Blocks have no rotation or scale, so apply the same offset to `VERTEX` and to `wpos`. The offset depends only on `w`, never on the normal. Frequencies are a starting point.
- [ ] **Step 2: Fragment.** `vec2 surf_rock(vec2 uv)`: large cracked-stone noise (two octaves, low-frequency dark cracks), height bumps for the existing normal perturbation. For `surface == 5` first rebuild the geometric normal from derivatives: `NORMAL = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)))` (check the sign against an unwobbled face in the preview), then use `top` from the rebuilt world normal. Add 5 to the "surfaces with height" condition.
- [ ] **Step 3: Run shader_check** → `done` with no shader errors; run block_surface_test → all passed.
- [ ] **Step 4: Preview.** `godot --path /Users/janimatkala/dev/nethack/game -s res://tests/corridor_preview.gd`; read the PNG. Check: no slots between neighbouring rock blocks, no torn corners, Hero visible in the east–west corridor, the diagonal step reads open, ground meets rock without a straight seam, remembered rock dim and dark. Tune constants; repeat.
- [ ] **Step 5: Run all checks** from Global Constraints → all passed (smoke: if it fails, save the log under the scratchpad and diagnose before going on).
- [ ] **Step 6: Commit** `Corridors: rock wobble and surface` (include the preview script).

### Task 5: README status

**Files:** Modify: `README.md` (status table)

- [ ] **Step 1:** Add row `| Corridors: rock walls beside corridors, wobbly faces, full-width ground, remembered terrain (spec 2026-12-07) | done, verified by tests + preview screenshot; developer look pending |`.
- [ ] **Step 2: Commit** `Corridors: README status`.
