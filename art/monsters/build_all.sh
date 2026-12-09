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
# Every model has a painted eye texture: embed it (=3); the default (=1) writes loose PNGs
# the imported scene then depends on. A new GLB gets its .import on the first pass.
M="$ROOT/game/models/monsters"
flip() { grep -l "embedded_image_handling=[^3]" "$M"/*.glb.import 2>/dev/null | xargs -r sed -i '' 's/embedded_image_handling=[0-9]/embedded_image_handling=3/'; }
flip
"$GODOT" --headless --path "$ROOT/game" --import >/dev/null 2>&1
if grep -q "embedded_image_handling=[^3]" "$M"/*.glb.import; then
  flip
  "$GODOT" --headless --path "$ROOT/game" --import >/dev/null 2>&1
fi
echo "imported $(ls "$ROOT"/game/models/monsters/*.glb | wc -l | tr -d ' ') models"
