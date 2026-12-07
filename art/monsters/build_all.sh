#!/bin/sh
# Build every monster model (art/monsters/*.json -> game/models/monsters/*.glb),
# four Blender processes at a time, then import them into the Godot project.
#   art/monsters/build_all.sh [id ...]     default: every JSON here
set -e
HERE=$(cd "$(dirname "$0")" && pwd)
ROOT=$(dirname "$(dirname "$HERE")")
if [ $# -eq 0 ]; then
  set -- $(cd "$HERE" && ls *.json | sed 's/\.json$//')
fi
printf '%s\n' "$@" | xargs -P 4 -I{} sh -c \
  'blender -b -P "$0/build.py" -- {} glb 2>&1 | grep -E "^wrote|Error|Traceback" || true' "$HERE"
godot --headless --path "$ROOT/game" --import >/dev/null 2>&1
echo "imported $(ls "$ROOT"/game/models/monsters/*.glb | wc -l | tr -d ' ') models"
