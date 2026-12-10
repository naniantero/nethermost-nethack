# 36 — World shaders read the C# constants; one Shader per source

Status: ready-for-agent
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
