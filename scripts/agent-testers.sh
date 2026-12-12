#!/usr/bin/env bash
# Agent testers: prepare a run (a frozen build and run.json), probe one scenario, tear a run down.
# Spec: docs/superpowers/specs/2026-12-11-agent-testers-design.md. Run folder: .local/agent-testers/<runId>/.
#
#   scripts/agent-testers.sh prepare [ids…]   build, freeze game/ into the run, write run.json; prints the run id
#   scripts/agent-testers.sh probe <id>       start that scenario's game and print what its tester would read
#   scripts/agent-testers.sh down [runId]     stop the run's games (only them, by their pid files)
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RUNS="$REPO/.local/agent-testers"
GODOT="${GODOT:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
SERVER="$REPO/dotnet/NetHack3D.Testers/bin/Release/net10.0/NetHack3D.Testers.dll"
FIRST_PORT=47300

die() { echo "agent-testers: $*" >&2; exit 1; }

godot_running() { ps -axo comm= | grep -q "Godot_mono.app/Contents/MacOS/Godot"; } # the executable, not command lines that name it

# Builds wait until no Godot runs: other sessions run suites and bench (memory: build-when-no-godot).
wait_for_no_godot() {
  local waited=0
  while godot_running; do
    (( waited >= 1800 )) && die "a Godot still runs after 30 min; try again later"
    (( waited == 0 )) && echo "waiting for the running Godot to finish…" >&2
    sleep 10
    waited=$((waited + 10))
  done
}

prepare() {
  local ids=() id
  (( $# > 0 )) && ids=("$@")
  if (( ${#ids[@]} == 0 )); then
    while IFS= read -r id; do ids+=("$id"); done < <(python3 -c 'import json,sys; print("\n".join(s["id"] for s in json.load(open(sys.argv[1])) if s["id"] != "smoke"))' "$REPO/testers/scenarios.json")
  fi
  wait_for_no_godot
  (cd "$REPO/game" && dotnet build -v q --nologo) >&2
  dotnet build "$REPO/dotnet/NetHack3D.Testers" -c Release -v q --nologo >&2

  local run_id run
  run_id="$(date +%Y%m%d-%H%M%S)"
  run="$RUNS/$run_id"
  mkdir -p "$run"
  # An APFS clone: the build as it is now, untouched by later builds in game/ during the run.
  cp -Rc "$REPO/game" "$run/game"

  local commit dirty
  commit="$(git -C "$REPO" rev-parse --short HEAD)"
  dirty=false
  [[ -n "$(git -C "$REPO" status --porcelain)" ]] && dirty=true

  python3 - "$run" "$run_id" "$commit" "$dirty" "$GODOT" "$REPO/testers/scenarios.json" "$FIRST_PORT" "${ids[@]}" <<'PY'
import json, sys, os
run, run_id, commit, dirty, godot, scenarios_path, first_port, *ids = sys.argv[1:]
scenarios = {s["id"]: s for s in json.load(open(scenarios_path))}
personas_dir = os.path.join(os.path.dirname(scenarios_path), "personas")
def device(persona):
    for line in open(os.path.join(personas_dir, persona + ".md")):
        if line.startswith("device:"):
            return line.split(":", 1)[1].strip()
    return "deck"
entries = []
for n, sid in enumerate(ids):
    if sid not in scenarios:
        sys.exit(f"agent-testers: no scenario '{sid}' in {scenarios_path}")
    persona = "_smoke" if sid == "smoke" else scenarios[sid]["persona"]
    entries.append({"id": sid, "port": int(first_port) + n, "device": device(persona), "persona": persona})
    os.makedirs(os.path.join(run, sid), exist_ok=True)
info = {
    "runId": run_id, "startedAt": __import__("datetime").datetime.now().astimezone().isoformat(timespec="seconds"),
    "commit": commit, "dirty": dirty == "true", "godot": godot, "game": os.path.join(run, "game"),
    "scenariosPath": scenarios_path, "scenarios": entries,
}
json.dump(info, open(os.path.join(run, "run.json"), "w"), indent=2)
PY
  ln -sfn "$run" "$RUNS/current"
  echo "$run_id"
}

probe() {
  [[ $# -eq 1 ]] || die "usage: probe <id>"
  [[ -e "$RUNS/current" ]] || die "no current run: prepare one first"
  (cd "$REPO" && dotnet "$SERVER" --probe "$1")
}

down() {
  local run
  if [[ $# -ge 1 ]]; then run="$RUNS/$1"; else run="$(cd "$RUNS/current" 2>/dev/null && pwd -P)" || die "no current run"; fi
  [[ -d "$run" ]] || die "no run folder $run"
  local pids=() pid
  for f in "$run"/*/game.pid; do
    [[ -f "$f" ]] || continue
    pid="$(cat "$f")"
    # Only a live process started for this run: its command line names the run folder.
    if kill -0 "$pid" 2>/dev/null && ps -o args= -p "$pid" | grep -qF "$run"; then
      kill "$pid" && pids+=("$pid")
    fi
  done
  if (( ${#pids[@]} > 0 )); then
    sleep 10
    for pid in "${pids[@]}"; do kill -0 "$pid" 2>/dev/null && kill -9 "$pid" || true; done
  fi
  local left=()
  for pid in "${pids[@]+"${pids[@]}"}"; do kill -0 "$pid" 2>/dev/null && left+=("$pid"); done
  [[ "$(cd "$RUNS/current" 2>/dev/null && pwd -P)" == "$run" ]] && rm -f "$RUNS/current"
  if (( ${#left[@]} == 0 )); then echo "no tester games left"; else echo "still alive: ${left[*]}"; exit 1; fi
}

cmd="${1:-}"; shift || true
case "$cmd" in
  prepare) prepare "$@" ;;
  probe) probe "$@" ;;
  down) down "$@" ;;
  *) die "usage: $0 prepare [ids…] | probe <id> | down [runId]" ;;
esac
