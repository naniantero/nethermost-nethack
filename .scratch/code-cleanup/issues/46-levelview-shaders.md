# 46 — World shaders move from C# strings to game/Shaders/world_*.gdshader

Status: ready-for-agent
Category: split (read `.agents/skills/godot-shaders/SKILL.md` first)
Blocked by: 36
Risk: medium: a shader that fails to compile shows only at run time; `-- level` checks two of twelve
Audit: world3d 3.2, 2.2, 4.2 (row 97-987)

## Sites
~1000 lines of GLSL in strings: S/LevelView.cs:97-764 (block), 766-830 (item), 832-851 (orb), 856-883 (arrow), 886-908 (fx common), 914-937 (stream), 940-965 (flame), 967-987 (torch flame); S/CombatFx.cs:58-71 (rim), 73-135 (dissolve); S/DashTrail.cs:24-42; S/PoolMist.cs:115-161.

## Canonical
`.gdshader` resources loaded once, lazily: S/HudTheme.cs:197-204.

## Change
- One file per shader under game/Shaders/ (`world_block.gdshader`, `world_item.gdshader` …) and `world_common.gdshaderinc` for hash/noise/fog visibility.
- Values the strings took from C# (grid size, `SURF_*`, wall heights: ticket 36) become uniforms set once, or a generated include; state which under Comments.
- Loaders: `static Shader X => _x ??= GD.Load<Shader>("res://Shaders/world_x.gdshader")`.
- Add a fast check that every `world_*.gdshader` loads and compiles.
- Commit the new `.uid` files.

## Proof
`-- level`, `-- mesh`, the new compile check; screenshots of: a lit room with front walls, a corridor, water, a fountain and sink, an altar's flames, a torch, items on the floor, a hit and a kill (dissolve), a dash trail, pool mist: before and after, side by side.
