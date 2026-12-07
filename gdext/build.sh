#!/bin/sh
# Build the GDExtension Bridge into game/bin and copy the Core's data files
# into game/nethack_data. Run after libnh.a and nhdat are built (README).
# Usage: gdext/build.sh [template_debug|template_release]
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
TARGET="${1:-template_debug}"
"$ROOT/bridge/build.sh"
cmake -S "$ROOT/gdext" -B "$ROOT/gdext/build-$TARGET" -DCMAKE_BUILD_TYPE=Release \
      -DGODOTCPP_TARGET="$TARGET" -DCMAKE_OSX_ARCHITECTURES=arm64 >/dev/null
cmake --build "$ROOT/gdext/build-$TARGET" -j8
mkdir -p "$ROOT/game/nethack_data"
cp "$NH/dat/nhdat" "$NH/dat/symbols" "$NH/sys/libnh/sysconf" "$ROOT/game/nethack_data/"
