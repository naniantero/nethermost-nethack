# Tile Textures (masonry base look) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Floors, walls, corridors and doors get a masonry look worked out in the block shader, with bumps, without changing the fog-of-war glow.

**Architecture:** `BLOCK_SHADER` in `game/level_view.gd` gains a `surface` uniform; each surface kind computes a colour factor and a joint height from world position; the height bends the normal through screen derivatives. `_block_material` passes the surface per block kind.

**Tech Stack:** Godot 4.7 GDScript, Godot shading language (spatial).

**Spec:** `docs/superpowers/specs/2026-12-07-tile-textures-design.md`. Mockup "B Masonry": https://claude.ai/artifact/NK36d48cTkRsLcX1wnj7mX

## Global Constraints

- Fog of war unchanged: GLOW_IN_VIEW 0.45, GLOW_REMEMBERED 0.12, REMEMBERED_SHADE 0.55; ALBEDO = base·pattern·mix(shade, 1, in_view), EMISSION = base·pattern·mix(glow_remembered, glow_in_view, in_view).
- The texture adds no light (ADR 0003, light only from Core Light sources).
- Stairs, feature, tree, bars, water, lava stay flat (surface 0) and must look exactly as today.
- Keep shader maths small (iOS/Android targets): no loops, no texture lookups, one pattern evaluation per pixel.
- Smoke test stays green: `timeout 280 godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd`

## Review Focus

- Shader compile errors are silent headless (dummy renderer): the windowed run in Task 1 Step 6 must show no `SHADER ERROR`.
- Front walls (height FRONT_WALL_H 0.25) must line up with full walls' brick courses: pattern from world y, not from local mesh coordinates.
- Joints must fall on Tile edges (Tile centres are at integer x/z): offset pattern coords by 0.5.
- Door blocks are rotated by `_door_transform`: face axis must come from the world normal, so planks run vertical on both orientations.
- Remembered Tiles must still read as dimmer than in-view ones after the pattern darkens everything: check in the developer look (Task 2).

---

### Task 1: Masonry surfaces in the block shader

**Files:**
- Modify: `game/level_view.gd` (constants near line 24–43, `_ready` lines 65–77, `_add_block` line 416, `_block_material` line 443)
- Create: `game/tests/block_surface_test.gd`

**Interfaces:**
- Produces: `enum { SURF_FLAT, SURF_FLOOR, SURF_WALL, SURF_CORRIDOR, SURF_DOOR }` on `LevelView`; `_add_block(block_name: String, mesh: Mesh, color: Color, y: float, surface := SURF_FLAT)`; `_block_material(color: Color, surface: int) -> ShaderMaterial`; shader uniform `int surface`.

- [ ] **Step 1: Write the failing test** `game/tests/block_surface_test.gd` (`extends SceneTree`, same `check()` helper and exit code as `tile_commands_test.gd`). Instantiate `LevelView.new()`, add it to `root`, await one frame, then for each block read `view._blocks[k].material_override.get_shader_parameter("surface")` and check:
  - `floor` → `LevelView.SURF_FLOOR`
  - `wall`, `front_wall` → `SURF_WALL`
  - `corridor` → `SURF_CORRIDOR`
  - `door`, `front_door` → `SURF_DOOR`
  - `stairs_up`, `stairs_down`, `feature`, `tree`, `bars`, `water`, `lava` → `SURF_FLAT`
  - every block still has `glow_in_view` 0.45, `glow_remembered` 0.12, `remembered_shade` 0.55

- [ ] **Step 2: Run it, expect FAIL**

Run: `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/block_surface_test.gd`
Expected: parse error on `SURF_FLOOR` or ❌ lines.

- [ ] **Step 3: Wire the surface kind** — add the enum, the `surface` parameter to `_add_block` and `_block_material` (`set_shader_parameter("surface", surface)`), and pass it in `_ready` for the six textured blocks.

- [ ] **Step 4: Run the test, expect PASS** (same command; all ✅, exit 0).

- [ ] **Step 5: Write the shader** in `BLOCK_SHADER`. Keep the existing uniforms and `in_view` varying. Add `uniform int surface;`, a `varying vec3 wpos` (`(MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz` in `vertex()`) and `varying vec3 wnrm` (`normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz)`). In `fragment()`:
  - Face coords: top (`abs(wnrm.y) > 0.5`) → `uv = wpos.xz + 0.5`; side → `uv = vec2(abs(wnrm.x) > abs(wnrm.z) ? wpos.z : wpos.x, wpos.y) + vec2(0.5, 0.0)`.
  - One function per surface returning `vec2(factor, height)`; height is 0 in a joint and `JOINT_DEPTH` 0.015 on stone, softened over the joint edge with `smoothstep`. Values (from the mockup):
    - floor, top: flagstones 0.5 × 0.5, rows offset by half a stone, joint 0.025; factor `(0.82 + 0.3·hash(cell)) · (0.88 + 0.24·noise(uv·5))`, joint factor 0.3.
    - wall side: bricks 0.5 wide × 0.3 tall, rows offset by half, mortar 0.03, same factor formula; grime `· (0.66 + 0.34·clamp(wpos.y / 1.2, 0, 1))`. Wall top: cap stones 0.5 along the wall's long axis (use the flagstone function with height 1.0 rows).
    - corridor: `0.78 + 0.35·noise(uv·3)`, gravel specks where `hash(floor(uv·22)) > 0.93` → factor ·1.55, no height.
    - door: planks 0.25 wide along the horizontal axis, gap where `fract(u·4) < 0.07` (factor 0.35, height 0); iron bands where `abs(fract(wpos.y) − b) < 0.05` for b in {0.25, 0.75} → factor 0.5 tinted toward grey, otherwise `(0.8 + 0.25·hash(plank)) · (0.85 + 0.3·noise(vec2(u·2, v·14)))`.
    - flat (0): factor 1, height 0 (today's look exactly).
  - `hash(vec2 c) = fract(sin(dot(c, vec2(127.1, 311.7))) * 43758.5453)`; `noise` = value noise from four hashes with smoothstep interpolation.
  - Bump from screen derivatives, strength 1.0 on the world-unit height:
    ```glsl
    vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
    float hx = dFdx(h), hy = dFdy(h);
    vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
    float det = dot(dpdx, r1);
    NORMAL = normalize(abs(det) * NORMAL - sign(det) * (hx * r1 + hy * r2));
    ```
  - `vec3 c = base * factor;` then ALBEDO / EMISSION as in Global Constraints; ROUGHNESS 0.9.

- [ ] **Step 6: Check the shader compiles** (opens a window for ~2 s)

Run: `godot --path /Users/janimatkala/dev/nethack/game --quit-after 120 2>&1 | grep -iE "shader|error" ; echo done`
Expected: only `done` (no `SHADER ERROR` lines).

- [ ] **Step 7: Run the smoke test**

Run: `timeout 280 godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd`
Expected: all ✅, exit 0.

- [ ] **Step 8: Commit**

```bash
git add game/level_view.gd game/tests/block_surface_test.gd
git commit -m "Tile textures: masonry floors and walls, dirt corridors, plank doors in the block shader"
```

### Task 2: Developer look, tuning, README

**Files:**
- Modify: `game/level_view.gd` (only shader values from Task 1)
- Modify: `README.md` (Status table)

- [ ] **Step 1: Developer looks** — ask the developer to run `godot --path /Users/janimatkala/dev/nethack/game` and compare with the mockup: joints readable from the play camera, torch catches the bumps, remembered Tiles still clearly dimmer, Cards and models still stand out.
- [ ] **Step 2: Tune** only the values the developer names (stone sizes, joint widths, factors, JOINT_DEPTH); rerun Task 1 Steps 4, 6, 7 after each change.
- [ ] **Step 3: README** — add a Status row: `| Tile textures: masonry base look in the block shader (spec 2026-12-07) | done, verified by smoke test + developer look |`.
- [ ] **Step 4: Commit**

```bash
git add game/level_view.gd README.md
git commit -m "Tile textures: tuned after a look; README status"
```
