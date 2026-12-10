#!/bin/sh
# Build the GDExtension Bridge for iOS (device + simulator, arm64) as an xcframework in game/bin,
# and copy the Core's data files into game/nethack_data. Run after the macOS native build (README):
# it reuses the generated src/date.c, include/nhlua.h and dat/nhdat.
# Usage: gdext/build-ios.sh [template_debug|template_release]
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
TARGET="${1:-template_debug}"
for SDK in iphoneos iphonesimulator; do
  "$ROOT/gdext/build-libnh-ios.sh" "$SDK"
  B="$ROOT/build/ios/$SDK/gdext-$TARGET"
  cmake -S "$ROOT/gdext" -B "$B" -DCMAKE_BUILD_TYPE=Release -DGODOTCPP_TARGET="$TARGET" \
        -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_SYSROOT="$(xcrun --sdk "$SDK" --show-sdk-path)" -DCMAKE_OSX_ARCHITECTURES=arm64 -DCMAKE_SYSTEM_PROCESSOR=arm64 \
        -DCMAKE_OSX_DEPLOYMENT_TARGET=15.0 \
        -DNETHACK_CORE_LIBS="$ROOT/build/ios/$SDK/libnh.a" \
        -DNETHACK_OUT_DIR="$B/lib" >/dev/null
  cmake --build "$B" -j8
done
XCF="$ROOT/game/bin/libnethack.ios.$TARGET.xcframework"
rm -rf "$XCF"
xcodebuild -create-xcframework \
  -library "$(ls "$ROOT"/build/ios/iphoneos/gdext-"$TARGET"/lib/libnethack*.dylib | head -1)" \
  -library "$(ls "$ROOT"/build/ios/iphonesimulator/gdext-"$TARGET"/lib/libnethack*.dylib | head -1)" \
  -output "$XCF"
mkdir -p "$ROOT/game/nethack_data"
cp "$NH/dat/nhdat" "$NH/dat/symbols" "$NH/sys/libnh/sysconf" "$ROOT/game/nethack_data/"
echo "$XCF built."
