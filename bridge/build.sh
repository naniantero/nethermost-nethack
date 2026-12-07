#!/bin/sh
# Compile nhbridge.o with the same defines as libnh.a. Run after libnh.a is built.
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
cc -g -I"$NH/nhlua/lua/src" -I"$NH/include" -I"$ROOT/bridge" \
   -Wno-deprecated-declarations \
   -DNHUUID -DGNU_LIBC -DDLB -DHACKDIR=\".\" -DDEFAULT_WINDOW_SYS=\"shim\" \
   -DSYSCF -DSYSCF_FILE=\"./sysconf\" -DSECURE -DTIMED_DELAY -DNOMAIL \
   -DCURSES_UNICODE -DSHIM_GRAPHICS -DNOTTYGRAPHICS -DNOSHELL -DLIBNH \
   -c -o "$ROOT/bridge/nhbridge.o" "$ROOT/bridge/nhbridge.c"
ar rcs "$ROOT/bridge/libnhbridge.a" "$ROOT/bridge/nhbridge.o"
