# 36 — World shaders read the C# constants; one Shader per source

Status: resolved
Category: pattern (read `.agents/skills/godot-shaders/SKILL.md` first)
Risk: low; shader compile errors show only at run time: run `-- level` and look at a screenshot
Audit: world3d 2.2, 3.3, 3.4, 3.10, 4.14; hud-views-b §2 (GLSL), §3 (shader colours, loading)

## Sites and change
- Grid size literals `80.0`/`21.0` in GLSL: S/LevelView.cs:341, 342, 684, 872, 904 → interpolated from `MapConstants.Cols/Rows`.
- `surface == N` bare integers (40 comparisons, `grep -n "surface == [0-9]" game/Scripts/LevelView.cs`) → `const int SURF_*` emitted from the C# `Surf*` ids (S/LevelView.cs:69-76); defaults `wall_height = 1.6` (:106, 109) from `WallH` (:20).
- Value noise copied: S/LevelView.cs:137-148 ≡ :892-902 → one `const string NoiseCode`. Fog visibility lookup ×3 (:684-686, 872-874, 903-907) → the arrow shader concatenates `FxCommonCode`.
- A new `Shader` per call: S/LevelView.cs:2576 (`StreamShaderCode` compiled twice), :1140, :2650; S/PoolMist.cs:45 → cached with `??=` as S/LevelView.cs:2599.
- Lazy getter styles: `??=` everywhere (S/DashTrail.cs:81-85 uses if/assign; S/HudTheme.cs:118, S/HudButton.cs:151, 361 are eager; S/RadialMenu.cs:104 per instance).
- HUD GLSL copies (`hash21` in hud_panel/hud_radial; `sd_rounded_box` in hud_panel/hud_slot) → `game/Shaders/hud_common.gdshaderinc`.
- Shader colours not fed from HudTheme (hud_radial.gdshader:13-20, hud_slot.gdshader:9) differ from the tokens: feeding them changes colour slightly → not here; decision 4 in ticket 52.
- game/Shaders/hud_bar.gdshader: only the XP bar uses it; `mirror_x`, `pulse_strength`, `heal_flash`, `lag_color` never take effect → strip to a plain fill, fix the header comment and S/HudTheme.cs:270. hud_glass_bar.gdshader `gloss` (only ever 0.0) → remove.

## Proof
`-- level`, `-- mesh`; screenshots of a lit room with water, a fountain, a torch, the XP bar, the ring and a slot, before/after.

## Comments

Proof method for every step (throwaway suite, removed before the last commit): each shader source dumped and compiled headless (no SHADER ERROR); the dumps before/after compared after mapping the new names back to the old literals; windowed shots at `--fixed-fps 60` of a lit room with water, lava, a fountain, a sink, an altar, stairs, a tree, doors, a corridor and rock, and of the XP bar, an HP glass bar, a panel, two slots and the ring. Two runs of the same code differ by under ~1000 px of 1 M (the ambient dust); before/after stayed inside that.

- 36a: world GLSL reads the C# constants: `GlslConstants` emits `MAP_SIZE` (MapConstants.Cols/Rows) and `SURF_*` (the `Surf*` ids); every `surface == N` and the grid literals use them; `wall_height`/`rock_height` defaults come from `WallH`. One `NoiseCode` (hash/noise) for the block shader and `FxCommonCode` (was the renamed copy `fx_hash`/`fx_noise`); the stairs arrow concatenates `FxCommonCode` and calls `fx_vis` (its own fog lookup went). The fountain's and the sink's stream share one Shader; PoolMist's Shader is static `??=` (tests make several LevelViews). Left: the arrow, the items and the orb (audit :1140, :2650) already compile once per LevelView. `uniform int surface = 0` keeps its literal: a uniform default must be one (`= SURF_FLAT` failed to compile). Source dumps equal but for whitespace and the arrow's `fx_vis`; shots within noise. Proof: build 0 errors, mesh 205, level 160, parser 26, menu 29, ring 8, layout 77, smoke 26.
- 36b: shader getters lazy with `??=`: DashTrail.GetShader (was if/assign), HudTheme.BlurShader and HudButton.MarkShader (were eager `static readonly`), RadialMenu's ring shader (was a load per instance, now one static). Only when a shader loads moves. Proof: build 0 errors, layout 77, smoke 26, hub 71, ring 8; ring shot pixel-identical.
- 36c: `hash21` and `sd_rounded_box` live once in `game/Shaders/hud_common.gdshaderinc` (with its `.uid`), included by hud_panel, hud_radial and hud_slot. hud_bar (only the XP bar uses it) is a plain fill: its lag bar never drew (Vitals set `lag_ratio` = `fill_ratio`), and `mirror_x`, `pulse_strength`, `heal_flash` were always 0; header comment and `MakeBarMaterial` (no `mirrorX`) say what it is. hud_glass_bar's `gloss` (always 0) went. Not here, as the ticket says: the shader colours not fed from HudTheme (ticket 52, decision 4). Proof: every HUD shader compiles headless; XP bar and ring pixel-identical; glass bar, panel and slots differ only where the world's dust shows through, as between two runs of the old code; build 0 errors, mesh 205, level 160, parser 26, menu 29, ring 8, layout 77, smoke 26, hub 71. The throwaway suite is gone. Ticket resolved.
