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

### Bench (`scripts/bench.sh`)

A deterministic bot plays the real game on fixed seeds (spec `docs/superpowers/specs/2026-12-11-bench-design.md`).
`perf` walks each stop of `game/Bench/perf-stops.json` and records tris and draws per Level; `soak` plays seeds 1–5 for
2000 turns each and records hangs, crashes, Godot errors and the Core's `impossible()`.

It runs at most once a day, on a schedule: `scripts/bench-nightly.sh` at 03:00 (launchd, `scripts/bench-nightly.plist`)
writes `tmp/bench/nightly/latest.md`. A session starts a run only when the developer asks. Changes to Level meshes,
lighting, fog, items, monsters, shaders or Snapshot parsing are judged by the next scheduled run:
- `scripts/bench.sh perf [--stops d01-s1,d05-s1]`, `scripts/bench.sh soak [--seeds 1,2] [--turns N]`: each prints the
  path of its run file (`tmp/bench/<mode>-<time>.json`, parts and logs beside it).
- `scripts/bench.sh compare reports/bench/perf.json <run file>` (or `soak.json`): ✅ or ❌ with a table; exit 1 on a
  regression (tris/draws over 2 %, a new error signature, a worse outcome). `LevelChanged` means the stop's terrain
  differs, so its numbers aren't judged.

A run that moves the numbers updates `reports/bench/perf.json` / `soak.json` in its own commit, naming the commits since
the last run that moved them. A new
soak error that isn't fixed goes into the baseline as known and gets a ticket under `.scratch/bench/issues/`.

The run takes the screen's Godot slot: it refuses to start while another Godot runs, and nothing else should start one
until it ends (perf ~16 min, soak ~4 min on the developer's Mac). Windowed only: headless draws nothing.
