#!/usr/bin/env bash
# The scheduled bench: perf, then soak, each compared with its baseline in reports/bench/. launchd starts it at 03:00
# (scripts/bench-nightly.plist, installed as ~/Library/LaunchAgents/fi.matkala.nethermost-bench-nightly.plist).
# It skips the night when another Godot runs. Each night writes tmp/bench/nightly/<date>.md; latest.md is the newest.
set -uo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DIR="$REPO/tmp/bench/nightly"
DAY="$(date +%Y-%m-%d)"
REPORT="$DIR/$DAY.md"
mkdir -p "$DIR"

godot_runs() { ps -axo comm= | grep -q 'Godot_mono.app/Contents/MacOS/Godot$'; }

finish() { cp "$REPORT" "$DIR/latest.md"; exit "${1:-0}"; }

{
  echo "# Bench $DAY $(date +%H:%M), $(git -C "$REPO" rev-parse --short HEAD)"
  echo
} > "$REPORT"

if godot_runs; then
  echo "skipped: another Godot was running" >> "$REPORT"
  finish 0
fi

status=0
for mode in perf soak; do
  # Keep the display awake: a sleeping screen draws nothing and perf records "couldn't draw".
  out="$(caffeinate -dimsu "$REPO/scripts/bench.sh" "$mode" 2>"$DIR/$DAY-$mode.log")"
  run="$(echo "$out" | tail -1)"
  if [[ ! -f "$run" ]]; then
    { echo "## $mode"; echo "❌ no run file; log $DIR/$DAY-$mode.log"; echo; } >> "$REPORT"
    status=1
    continue
  fi
  cmp="$("$REPO/scripts/bench.sh" compare "$REPO/reports/bench/$mode.json" "$run" 2>>"$DIR/$DAY-$mode.log")" || status=1
  { echo "## $mode"; echo "run file: $run"; echo; echo '```'; echo "$cmp"; echo '```'; echo; } >> "$REPORT"
done

finish "$status"
