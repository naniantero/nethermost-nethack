## Agent skills

### Issue tracker

Issues and specs are local markdown files under `.scratch/<feature>/`. See `docs/agents/issue-tracker.md`.

### Triage labels

Default five-role vocabulary (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.

### Gamedev skills (`.agents/skills/`)

Read the relevant skill before working in these areas:
- `godot-csharp` (`.agents/skills/godot-csharp/SKILL.md`): Godot 4 C# nodes, signals, lifecycle, interop, and project patterns.
- `godot-shaders` (`.agents/skills/godot-shaders/SKILL.md`): Spatial/canvas `.gdshader` and inline shaders (blocks, rock, fog, items, VFX).
- `godot-3d-essentials` (`.agents/skills/godot-3d-essentials/SKILL.md`): 3D lighting, `WorldEnvironment`, shadows, SSAO/glow, `StandardMaterial3D`, and 3D scene setup.
- `shader-programming` (`.agents/skills/shader-programming/SKILL.md`): Cross-engine shader effect math (outlines, dissolves, fresnel/rim, procedural materials, VFX).
- `game-feel` (`.agents/skills/game-feel/SKILL.md`): Combat juice, hit-stop, camera/knockback/lunge feedback, animation polish.
- `create-game-assets` (`.agents/skills/create-game-assets/SKILL.md`): 3D GLB/glTF asset pipeline, monster models, LODs, and runtime validation.
- `performance-optimization` (`.agents/skills/performance-optimization/SKILL.md`): MultiMesh, draw-call, GC/allocation, and shader profiling/tuning.
