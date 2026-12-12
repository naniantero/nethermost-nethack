#!/usr/bin/env bash
# Bench: deterministic perf and soak runs of the real game, one runner process per perf stop or soak seed, merged into
# one run file and compared with a baseline. Spec: docs/superpowers/specs/2026-12-11-bench-design.md.
#
#   scripts/bench.sh perf [--stops a,b]              every stop of game/Bench/perf-stops.json, or those named
#   scripts/bench.sh soak [--seeds 1,2] [--turns N]  seeds 1–5 and 2000 turns unless given
#   scripts/bench.sh compare <before.json> <after.json>
#
# A run writes tmp/bench/<mode>-<time>.json (its parts and logs beside it in tmp/bench/<mode>-<time>/) and prints its
# path. It takes the screen's Godot slot: it won't start, or go on to its next part, while another Godot runs.
# BENCH_LIMIT=<s> overrides each part's wall-clock limit (perf 600 s, soak turns/5 + 120 s).
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="$REPO/tmp/bench"
GODOT="${GODOT:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
CLI="$REPO/dotnet/NetHack3D.Bench/bin/Release/net10.0/NetHack3D.Bench.dll"
STOPS_FILE="$REPO/game/Bench/perf-stops.json"
PERF_LIMIT=600          # s per perf stop; medusa's walk takes 190–400 as the machine is loaded
SOAK_SEEDS="1,2,3,4,5"
SOAK_TURNS=2000         # the runner's own default too (BenchRunner.DefaultTurns)
SOAK_TURNS_PER_SEC=5    # a soak part's limit: turns / this + SOAK_START_SECS
SOAK_START_SECS=120
MAX_SEED=1000000000     # the runner's caps (BenchRunner.MaxSeed); turns are kept to what a run can finish
MAX_TURNS=1000000
ALARM_EXIT=142          # 128 + SIGALRM: the part was killed by its limit
SIGNAL_EXIT=128         # above it: the part died on a signal

die() { echo "bench: $*" >&2; exit 2; }

# The Godot executable runs (not command lines that name it); same test as scripts/agent-testers.sh.
refuse_if_godot() {
  local pids
  pids="$(ps -axo pid=,comm= | awk '/Godot_mono.app\/Contents\/MacOS\/Godot$/ {print $1}')"
  [[ -z "$pids" ]] || die "another Godot runs (pids: $(echo $pids)); the bench needs the window and the machine to itself${1:+. $1}"
}

whole() { [[ "$1" =~ ^[1-9][0-9]*$ ]]; }

build() {
  (cd "$REPO/game" && dotnet build -v q --nologo) >&2
  dotnet build "$REPO/dotnet/NetHack3D.Bench" -c Release -v q --nologo >&2
}

cli() { dotnet "$CLI" "$@"; }

# HEAD's short hash, "-dirty" when the tree has changes: the numbers may not belong to the commit alone.
commit() {
  local hash
  hash="$(git -C "$REPO" rev-parse --short HEAD)"
  [[ -z "$(git -C "$REPO" status --porcelain)" ]] || hash="$hash-dirty"
  echo "$hash"
}

# One part: the runner under a wall-clock limit. A part that wrote no JSON, or died on a signal after writing it (a crash
# while saving or freeing the game), gets a failed part from the CLI: hang when the limit killed it, else crash. A hung
# Core that blocks the quit after the runner wrote its own hang record keeps that record.
part() {
  local mode="$1" id="$2" limit="$3" dir="$4"; shift 4
  local json="$dir/$mode-$id.json" log="$dir/$mode-$id.log" rc=0
  refuse_if_godot "Parts so far: $dir"
  perl -e 'alarm shift; exec @ARGV or exit 127' "${BENCH_LIMIT:-$limit}" \
    "$GODOT" --rendering-method mobile --fixed-fps 60 --path "$REPO/game" -s res://Bench/BenchRunner.cs \
    -- "$mode" "$@" --out "$json" >"$log" 2>&1 || rc=$?
  if [[ ! -s "$json" ]] || (( rc > SIGNAL_EXIT && rc != ALARM_EXIT )); then
    local kind=crash
    (( rc == ALARM_EXIT )) && kind=hang
    cli part-failed --mode "$mode" --id "$id" --kind "$kind" --log "$log" --out "$json"
    echo "  $mode $id: $kind (exit $rc; log $log)" >&2
  else
    echo "  $mode $id: exit $rc" >&2
  fi
  PARTS+=("$json")
}

run() {
  local mode="$1"; shift
  local stops="" seeds="$SOAK_SEEDS" turns="$SOAK_TURNS"
  while (( $# > 0 )); do
    [[ "$1" != --* || ( $# -ge 2 && -n "$2" ) ]] || die "$1 needs a value"
    case "$1" in
      --stops) [[ "$mode" == perf ]] || die "--stops is for perf"; stops="$2"; shift 2 ;;
      --seeds) [[ "$mode" == soak ]] || die "--seeds is for soak"; seeds="$2"; shift 2 ;;
      --turns) [[ "$mode" == soak ]] || die "--turns is for soak"; turns="$2"; shift 2 ;;
      *) die "unknown option $1" ;;
    esac
  done
  [[ -x "$GODOT" ]] || die "no Godot at $GODOT (set GODOT)"
  [[ -z "${BENCH_LIMIT:-}" ]] || whole "$BENCH_LIMIT" || die "BENCH_LIMIT is a whole number of seconds, not '$BENCH_LIMIT'"
  whole "$turns" && (( ${#turns} <= 7 && turns <= MAX_TURNS )) || die "--turns is a whole number from 1 to $MAX_TURNS, not '$turns'"

  local known ids=() id
  if [[ "$mode" == perf ]]; then
    known="$(python3 -c 'import json,sys; print(" ".join(s["id"] for s in json.load(open(sys.argv[1]))))' "$STOPS_FILE")"
    IFS=, read -r -a ids <<<"${stops:-${known// /,}}"
    for id in "${ids[@]}"; do
      [[ " $known " == *" $id "* ]] || die "no perf stop '$id' in $STOPS_FILE: $known"
    done
  else
    IFS=, read -r -a ids <<<"$seeds"
    for id in "${ids[@]}"; do
      whole "$id" && (( ${#id} <= 10 && id <= MAX_SEED )) || die "a seed is a whole number from 1 to $MAX_SEED, not '$id'"
    done
  fi
  (( ${#ids[@]} > 0 )) || die "nothing to run"
  [[ -z "$(printf '%s\n' "${ids[@]}" | sort | uniq -d)" ]] || die "a stop or seed is named twice: ${ids[*]}"

  refuse_if_godot
  build

  local stamp dir
  stamp="$(date +%Y%m%d-%H%M%S)"
  dir="$OUT/$mode-$stamp"
  mkdir -p "$dir"
  PARTS=()
  for id in "${ids[@]}"; do
    if [[ "$mode" == perf ]]; then
      part perf "$id" "$PERF_LIMIT" "$dir" --stop "$id"
    else
      part soak "$id" $(( turns / SOAK_TURNS_PER_SEC + SOAK_START_SECS )) "$dir" --seed "$id" --turns "$turns"
    fi
  done
  cli merge --mode "$mode" --commit "$(commit)" --out "$OUT/$mode-$stamp.json" "${PARTS[@]}" >&2
  echo "$OUT/$mode-$stamp.json"
}

case "${1:-}" in
  perf|soak) run "$@" ;;
  compare)
    (( $# == 3 )) || die "usage: scripts/bench.sh compare <before.json> <after.json>"
    dotnet build "$REPO/dotnet/NetHack3D.Bench" -c Release -v q --nologo >&2
    cli compare "$2" "$3"
    ;;
  *) die "usage: scripts/bench.sh perf [--stops a,b] | soak [--seeds 1,2] [--turns N] | compare <before.json> <after.json>" ;;
esac
