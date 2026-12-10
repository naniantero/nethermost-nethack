# 12 — Repo hygiene: orphans, ignores, README, scripts

Status: ready-for-agent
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
