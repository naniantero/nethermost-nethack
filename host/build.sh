#!/bin/sh
# Build the headless host against third_party/NetHack/src/libnh.a + the bridge.
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
"$ROOT/bridge/build.sh"
cc -O1 -Wall -o "$ROOT/host/nh_host" "$ROOT/host/nh_host.c" \
   "$ROOT/bridge/nhbridge.o" "$ROOT/third_party/NetHack/src/libnh.a" -lm -lpthread -lz
