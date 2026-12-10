# 12 — Repo hygiene: orphans, ignores, README, scripts

Status: resolved
Category: hygiene
Risk: none
Audit: tests-hygiene D1-D4, D10, D11, D14-D16; main-bridge-core 1d

## Change
- `git rm game/Tests/DbgInput.cs.uid` (no DbgInput.cs exists).
- T/_restyle_shot.gd (+ .uid): reads `main.get("Inventory")`, `main.get("Hotbar")` (removed) and `MenuOverlay._rows`. Ask the
  project's other sessions whether one still uses it (ListAgents → SendMessage); unclaimed → delete both files.
- `.gitignore`: add `.DS_Store` and `.local/`.
- Missing uids: run `godot-mono --headless --path /Users/janimatkala/dev/nethack/game --import` once; commit `game/Tests/SkillTest.cs.uid` and `game/Scripts/PoolMist.cs.uid`.
- Delete the ignored root file `build-libnh.log`.
- host/test.sh: call `"$ROOT/host/build.sh"` first (it ran a stale `host/nh_host` binary on 2026-12-10).
- README.md: rows that name deleted GDScript tests and removed HUD parts (:16, :20, :22, :31-33, :100, the inventory column, PadInput as the button map) point at the C# suite that replaced them or go; :133-139 "Known problems" rewritten from the baseline in spec.md.
- T/ItemShowcase.cs:20 fixed `user://preview_runtime_items` → suffix from an env var or the pid.
- AGENTS.md and CLAUDE.md are byte-identical: leave (two agent conventions), note only.

## Proof
`git status --short` shows only intended changes; `-- skill` still runs; `host/test.sh` builds then runs (run it once).

## Comments
- Deleted `DbgInput.cs.uid`, `_restyle_shot.gd` (+uid; the iOS session said it isn't theirs), `build-libnh.log`. Tracked the
  generated `SkillTest.cs.uid`, `PoolMist.cs.uid`. `.gitignore`: `.DS_Store`, `.local/` (another session's `build/` line left
  to it).
- `host/test.sh` runs `host/build.sh` first (ran: all passed).
- README: rows naming the deleted GDScript tests point at the C# suites; rows for the replaced item grid and inventory column
  and the gamepad row say what holds now (ADR 0008); `model_preview.gd` line dropped; "Fog of war" dropped from the not-started
  row (the fog mask exists); Known problems: the `-- all` abort is gone (808 checks run), random-map flakes noted.
- ItemShowcase: its folder and hints file via `TestContext.Rt`/`RunFile`, removed by `RemoveRunPaths` (ran windowed: exit 0,
  16 PNGs, nothing left in user://). It can't run headless (no screenshots there).
- AGENTS.md = CLAUDE.md: left as is.
