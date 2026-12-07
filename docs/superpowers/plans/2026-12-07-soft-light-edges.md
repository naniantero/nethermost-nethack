# Soft light edges Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** In-view and lit values blend roundly across Tile edges and fade in time, instead of switching per Tile.

**Architecture:** A pure `FogMask` builds a small RGBA image from the Snapshot (R in view, G lit) with stone dilated and a blur at Tile resolution, then upscales natively. `LevelView` uploads it as a global shader texture (previous + current, mixed by a global fade value), and `BLOCK_SHADER` samples it by world position instead of the MultiMesh instance colour.

**Tech Stack:** Godot 4, GDScript, Godot shading language; headless test scripts (`extends SceneTree`).

**Spec:** `docs/superpowers/specs/2026-12-07-soft-light-edges-design.md`

## Global Constraints

- ADR 0003: fog semantics unchanged. R = F_CANSEE; G = F_LIT and F_SEEN (not F_LIT alone).
- Level `LevelView.COLS` × `LevelView.ROWS` = 80 × 21; Tile (x, y) at world (x, 0, y), centres on integers; shader uv = `(wpos.xz + 0.5) / vec2(80.0, 21.0)`.
- Blockless Tiles = terrain `T_NONE` or `T_STONE` (what `_build_blocks` draws nothing for).
- Fog values unchanged: GLOW_IN_VIEW 0.45, GLOW_REMEMBERED 0.12, REMEMBERED_SHADE 0.55, cold fill COLD_FILL × 0.15.
- B channel 0, A channel 1: reserved, unused.
- Fade FOG_FADE ≈ 0.15 s; no fade on the first Snapshot or when `depth` differs from the previous Snapshot's.
- Must not hitch: `FogMask.build` under 5 ms average on desktop (measured in its test).
- New global class: run `godot --headless --path /Users/janimatkala/dev/nethack/game --import` once before tests see `FogMask`.
- Headless MultiMesh keeps no instance data: test pure helpers and GDScript state, not instances.

## Review Focus

1. Tiles on the Level border (x 0 / 79, y 0 / 20): the blur reads outside the grid. Expected: clamp to the edge, no darkening or crash. Test in Task 1 (`border in view stays bright`).
2. A Snapshot dict without `depth` (older callers, test scenes). Expected: no crash, treated as depth 0. Test in Task 2.
3. Snapshots arriving faster than FOG_FADE (held key). Expected: each restarts the fade from the latest current mask, never a flash to full new or old. Test in Task 2 (`rapid snapshots keep blend in [0,1] and restart`).
4. Remembered Tile beside stone beside an in-view Tile: stone takes the max of its neighbours, so it brightens slightly. Expected and accepted (spec); no test, visual only.
5. Global shader parameters headless: setting them must not error in `--headless` runs (smoke test, block surface test). Covered by running those in Task 2.

---

### Task 1: FogMask builder

**Files:**
- Create: `game/fog_mask.gd`
- Test: `game/tests/fog_mask_test.gd`

**Interfaces:**
- Consumes: `LevelView.COLS`, `ROWS`, `F_CANSEE`, `F_SEEN`, `F_LIT`, `T_NONE`, `T_STONE`.
- Produces:
  - `class_name FogMask extends RefCounted`
  - `const RES := 4` (pixels per Tile)
  - `static func build(terrain: PackedByteArray, flags: PackedByteArray) -> Image` — `FORMAT_RGBA8`, size `COLS*RES × ROWS*RES`.
  - `static func at_tile(img: Image, t: Vector2i) -> Color` — the pixel at the Tile centre `(t.x*RES + RES/2, t.y*RES + RES/2)`.

- [ ] **Step 1: Write the failing test** `game/tests/fog_mask_test.gd`, same `check()`/`fails`/`quit(1 if fails else 0)` style as `tests/block_surface_test.gd`. Helper `level(fill_t, fill_f)` makes 80×21 terrain/flags arrays. Cases:

```gdscript
# room: whole Level T_FLOOR, F_SEEN; x 10..29, y 5..14 also F_CANSEE
var img := FogMask.build(t, f)
check("size", img.get_width() == 320 and img.get_height() == 84 and img.get_format() == Image.FORMAT_RGBA8)
check("deep in view", FogMask.at_tile(img, Vector2i(20, 10)).r >= 0.99)
check("deep remembered", FogMask.at_tile(img, Vector2i(50, 10)).r <= 0.01)
# row y=10, pixels x from 25*4 to 35*4: non-increasing, no adjacent step > 0.35,
# some pixel strictly between 0.2 and 0.8
check("edge soft and monotonic", ...)
check("reserved channels", FogMask.at_tile(img, Vector2i(20, 10)).b <= 0.01 and FogMask.at_tile(img, Vector2i(20, 10)).a >= 0.99)
# lit: same room plus F_LIT on all Tiles -> G >= 0.99 at (20,10); F_LIT without F_SEEN everywhere -> G <= 0.01
check("lit needs seen", ...)
# corridor: all T_STONE, flags 0; row y=10, x 5..40 T_CORRIDOR with F_SEEN|F_CANSEE
check("one-wide corridor stays bright", FogMask.at_tile(img2, Vector2i(20, 10)).r >= 0.9)
# border: all T_FLOOR, F_SEEN|F_CANSEE
check("border in view stays bright", FogMask.at_tile(img3, Vector2i(0, 0)).r >= 0.99 and FogMask.at_tile(img3, Vector2i(79, 20)).r >= 0.99)
check("deterministic", FogMask.build(t, f).get_data() == img.get_data())
# 20 builds of the room level, average Time.get_ticks_usec() delta < 5000
check("fast enough", ...)
```

- [ ] **Step 2: Run, expect FAIL** (FogMask unknown):
  `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/fog_mask_test.gd`

- [ ] **Step 3: Implement `game/fog_mask.gd`.** Algorithm (all at Tile resolution in `PackedFloat32Array`s, one per channel):
  1. Per Tile: r = 1 if F_CANSEE, g = 1 if F_LIT and F_SEEN.
  2. Dilate: every blockless Tile (T_NONE, T_STONE) takes the max r and max g of its 8 neighbours (read from the step-1 values, not the dilated ones).
  3. Separable blur, kernel [1, 2, 1] / 4 in x then y, clamping indices at the border.
  4. Write an 80×21 RGBA8 Image (b 0, a 1), then `img.resize(COLS*RES, ROWS*RES, Image.INTERPOLATE_CUBIC)`. Cubic does the rounding natively; clamp is implicit in RGBA8.
  Add the `fog_mask_test` run line to its header comment. Then run the import once:
  `godot --headless --path /Users/janimatkala/dev/nethack/game --import`

- [ ] **Step 4: Run the test, expect "all passed".** If "edge soft and monotonic" fails on cubic overshoot, switch the resize to `INTERPOLATE_BILINEAR` and re-run.

- [ ] **Step 5: Commit** `game/fog_mask.gd`, `game/fog_mask.gd.uid`, `game/tests/fog_mask_test.gd*`: "Soft light edges: FogMask builds the blurred view/lit mask".

### Task 2: Shader samples the mask, fade in time

**Files:**
- Modify: `game/project.godot` (new `[shader_globals]` section)
- Modify: `game/level_view.gd` (`BLOCK_SHADER`, `apply`, `_build_blocks`, `block_color` removed, `_add_block` `use_colors` removed, `_process`, new fog state)
- Test: `game/tests/block_surface_test.gd`

**Interfaces:**
- Consumes: `FogMask.build`, `FogMask.RES`.
- Produces in `LevelView`:
  - `const FOG_FADE := 0.15`
  - `var _fog_blend := 1.0` (0 → 1 over FOG_FADE), `var _fog_depth := -1`, `var _fog_now: ImageTexture`, `var _fog_was: ImageTexture`
  - `func _apply_fog(terrain: PackedByteArray, flags: PackedByteArray, depth: int) -> void` called from `apply` with `s.get("depth", 0)`.
  - Global shader parameters: `fog_now` (sampler2D), `fog_was` (sampler2D), `fog_blend` (float).

- [ ] **Step 1: Update the test.** In `block_surface_test.gd` delete the `block_color` block and add (snapshot dicts as in `tests/shader_check.gd`, all Tiles T_FLOOR, F_SEEN|F_CANSEE):

```gdscript
view.apply(snap(1))              # first Snapshot
check("first snapshot no fade", view._fog_blend == 1.0)
view.apply(snap(1))
check("same depth fades", view._fog_blend == 0.0)
view._process(LevelView.FOG_FADE / 2)
check("fade advances", view._fog_blend > 0.0 and view._fog_blend < 1.0)
view.apply(snap(1))
check("rapid snapshots restart fade", view._fog_blend == 0.0)
view._process(1.0)
check("fade ends at 1", view._fog_blend == 1.0)
view.apply(snap(2))
check("depth change snaps", view._fog_blend == 1.0)
var s := snap(2); s.erase("depth")
view.apply(s)
check("missing depth ok", true)  # reaching here without error
check("no instance colours", not view._blocks.floor.multimesh.use_colors)
```

- [ ] **Step 2: Run, expect FAIL:** `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/block_surface_test.gd`

- [ ] **Step 3: Declare the globals** in `game/project.godot`:

```
[shader_globals]

fog_now={"type": "sampler2D", "value": ""}
fog_was={"type": "sampler2D", "value": ""}
fog_blend={"type": "float", "value": 1.0}
```

- [ ] **Step 4: Change `BLOCK_SHADER`.** Remove the `in_view`/`lit` varyings and the `COLOR` reads in `vertex()`. Add `global uniform sampler2D fog_now; global uniform sampler2D fog_was; global uniform float fog_blend;`. In `fragment()`, before the four lighting lines:

```glsl
vec2 fuv = clamp((wpos.xz + 0.5) / vec2(80.0, 21.0), vec2(0.001), vec2(0.999));
vec2 fog = mix(texture(fog_was, fuv).rg, texture(fog_now, fuv).rg, fog_blend);
float in_view = smoothstep(0.15, 0.85, fog.r);
float lit = fog.g;
```

  The four existing lines (ALBEDO, ROUGHNESS, EMISSION ×2) stay as they are. If Godot rejects filter hints on global samplers, rely on the default (linear) filter; the clamp above replaces repeat-disable.

- [ ] **Step 5: Wire it in `LevelView`.** Remove `block_color`, the colour half of the `[at, c]` pairs in `_build_blocks` (keep transforms only), `set_instance_color`, `mm.use_colors = true`. `_apply_fog`: build the mask; if `_fog_now` is null or `depth != _fog_depth`, set both textures to the new image and `_fog_blend = 1.0`; otherwise `_fog_was` takes `_fog_now`'s image, `_fog_now` the new one, `_fog_blend = 0.0`. Store `_fog_depth`. Set the three globals with `RenderingServer.global_shader_parameter_set`. Use `ImageTexture.update` after the first creation. `_process` advances `_fog_blend = minf(1.0, _fog_blend + delta / FOG_FADE)` and sets `fog_blend` only while it is below 1. Update the shader comment block above `GLOW_IN_VIEW` to say values come from the fog mask.

- [ ] **Step 6: Run all checks, expect green and a clean shader check:**
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/block_surface_test.gd` → "all passed"
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/fog_mask_test.gd` → "all passed"
  - `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/light_layout_test.gd` → "all passed"
  - `timeout 280 godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd` → passes, no "global shader parameter" errors in output
  - `godot --path /Users/janimatkala/dev/nethack/game -s res://tests/shader_check.gd 2>&1 | grep -iE "shader|error"; echo done` → only "done"

- [ ] **Step 7: Commit** project.godot, level_view.gd, block_surface_test.gd: "Soft light edges: blocks sample the fog mask, fade between Snapshots".

### Task 3: Tune by eye, developer look

**Files:**
- Modify: `game/fog_mask.gd` / `game/level_view.gd` constants only (RES, kernel, smoothstep range, FOG_FADE)
- Modify: `README.md` (new row after line 28, the Lights row)

- [ ] **Step 1: Look in the game** (`godot --path /Users/janimatkala/dev/nethack/game`): a lit room edge, a dark corridor, a dark room 3×3 patch, a door. Check against the anti-goals: edge Tiles in view readable, seen/remembered boundary clear at a glance, no blocky steps (if blocky: RES 8), no visible pop when moving. Re-run Task 2 Step 6 checks after any change.

- [ ] **Step 2: README row:** `| Soft light edges: blurred view/lit mask sampled in the block shader, fade between Snapshots (spec 2026-12-07) | done, verified by tests; developer look pending |`

- [ ] **Step 3: Commit** "Soft light edges: tuning, README status".

- [ ] **Step 4: Developer look.** Give the developer the launch command and what to look at (step 1 list); update the README row after their answer.
