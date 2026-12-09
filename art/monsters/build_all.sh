#!/bin/sh
# Build every monster model (art/monsters/*.json -> game/models/monsters/*.glb),
# one Blender process at a time (parallel runs fail silently), then import them
# into the Godot project.
#   art/monsters/build_all.sh [id ...]     default: every JSON here
set -e
GODOT=${GODOT:-$(command -v godot || echo /Applications/Godot_mono.app/Contents/MacOS/Godot)}
HERE=$(cd "$(dirname "$0")" && pwd)
ROOT=$(dirname "$(dirname "$HERE")")
if [ $# -eq 0 ]; then
  set -- $(cd "$HERE" && ls *.json | sed 's/\.json$//')
fi
for id in "$@"; do
  blender -b -P "$HERE/build.py" -- "$id" glb 2>&1 | grep -E "^wrote|^size|Error|Traceback" || true
done
"$GODOT" --headless --path "$ROOT/game" --import >/dev/null 2>&1
echo "imported $(ls "$ROOT"/game/models/monsters/*.glb | wc -l | tr -d ' ') models"
