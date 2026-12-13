#!/bin/sh
# Build the GDExtension Bridge for Android (arm64-v8a, and x86_64 for the emulator) into game/bin, and copy
# the Core's data files into game/nethack_data. Run after the macOS native build (README): it reuses the
# generated src/date.c, include/nhlua.h and dat/nhdat. Needs ANDROID_NDK_ROOT, or the newest NDK under
# ~/Library/Android/sdk/ndk.
# Usage: gdext/build-android.sh [template_debug|template_release] [arm64-v8a x86_64 ...]
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
TARGET="${1:-template_debug}"
[ $# -gt 0 ] && shift
ABIS="${*:-arm64-v8a}"
NDK="${ANDROID_NDK_ROOT:-$(ls -d "$HOME"/Library/Android/sdk/ndk/* | sort -V | tail -1)}"
for ABI in $ABIS; do
  "$ROOT/gdext/build-libnh-android.sh" "$ABI"
  case "$ABI" in arm64-v8a) ARCH=arm64 ;; x86_64) ARCH=x86_64 ;; esac
  B="$ROOT/build/android/$ABI/gdext-$TARGET"
  cmake -S "$ROOT/gdext" -B "$B" -DCMAKE_BUILD_TYPE=Release -DGODOTCPP_TARGET="$TARGET" \
        -DCMAKE_TOOLCHAIN_FILE="$NDK/build/cmake/android.toolchain.cmake" -DANDROID_ABI="$ABI" \
        -DANDROID_PLATFORM=android-24 \
        -DNETHACK_CORE_LIBS="$ROOT/build/android/$ABI/libnh.a" \
        -DNETHACK_OUT_DIR="$B/lib" >/dev/null
  cmake --build "$B" -j8
  cp "$(ls "$B"/lib/libnethack*.so | head -1)" "$ROOT/game/bin/libnethack.android.$TARGET.$ARCH.so"
done
mkdir -p "$ROOT/game/nethack_data"
cp "$NH/dat/nhdat" "$NH/dat/symbols" "$NH/sys/libnh/sysconf" "$ROOT/game/nethack_data/"
echo "Android $TARGET built: $ABIS."
