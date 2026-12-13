#!/bin/sh
# Build the Core (libnh.a: NetHack + Lua + bridge/nhbridge.o) for Android with the NDK, without touching
# the macOS objects in third_party/NetHack/src. Same sources and defines as gdext/build-libnh-ios.sh: no
# NHUUID (macuuid.m is macOS), and NOCRASHREPORT/NOPANICTRACE: bionic has no glibc backtrace() and
# nothing to open a report with. unixtty.c includes <curses.h> on Linux for the tty's colours only, which
# the shim window port never uses: an empty stub stands in. Run after the macOS build has generated src/date.c
# and include/nhlua.h. Needs ANDROID_NDK_ROOT, or the newest NDK under ~/Library/Android/sdk/ndk.
# Usage: gdext/build-libnh-android.sh [arm64-v8a|x86_64]   -> build/android/<abi>/libnh.a
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
ABI="${1:-arm64-v8a}"
OUT="$ROOT/build/android/$ABI"
API=24 # Godot 4's minimum SDK
NDK="${ANDROID_NDK_ROOT:-$(ls -d "$HOME"/Library/Android/sdk/ndk/* | sort -V | tail -1)}"
TC="$NDK/toolchains/llvm/prebuilt/darwin-x86_64/bin"
case "$ABI" in
  arm64-v8a) TRIPLE="aarch64-linux-android$API" ;;
  x86_64)    TRIPLE="x86_64-linux-android$API" ;;
  *) echo "usage: $0 arm64-v8a|x86_64" >&2; exit 2 ;;
esac
export CC="$TC/clang --target=$TRIPLE -fPIC"
export AR="$TC/llvm-ar"
mkdir -p "$OUT/obj" "$OUT/lua" "$OUT/stub"
: > "$OUT/stub/curses.h"

cat > "$OUT/nhflags.rsp" <<EOF2
-g -O2 -I$NH/nhlua/lua/src -I$NH/include -I$ROOT/bridge -I$OUT/stub -Wno-deprecated-declarations \
 -Wno-deprecated-octal-literals -DGNU_LIBC -DDLB -DHACKDIR=\".\" -DDEFAULT_WINDOW_SYS=\"shim\" \
 -DSYSCF -DSYSCF_FILE=\"./sysconf\" -DSECURE -DTIMED_DELAY -DNOMAIL -DCURSES_UNICODE \
 -DSHIM_GRAPHICS -DNOTTYGRAPHICS -DNOSHELL -DLIBNH -DZLIB_COMP -DNOCRASHREPORT -DNOPANICTRACE
EOF2

# The objects libnh.a merges (src/Makefile, WANT_LIBNH), minus macuuid.o.
SRC="allmain alloc apply artifact attrib ball bones botl calendar cfgfiles cmd coloratt dbridge decl
 detect dig display dlb do do_name do_wear dog dogmove dokick dothrow drawing dungeon earlyarg eat end
 engrave exper explode extralev files fountain getpos glyphs hack iactions insight invent isaac64 light
 lock mail makemon mcastu mdlib mhitm mhitu minion mklev mkmap mkmaze mkobj mkroom mon mondata monmove
 monst mplayer mthrowu muse music nhlua nhlsel nhlobj nhmd4 objects o_init objnam options pager pickup
 pline polyself potion pray priest quest questpgr read rect region report restore revision rip rnd role
 rumors save selvar sfbase sfstruct shk shknam sit sounds sp_lev spell stairs symbols sys steal steed
 strutil teleport timeout topten track trap u_init uhitm utf8map vault vision weapon were wield windows
 wizard wizcmds worm worn write zap version date hacklib"
OTHER="$NH/sys/share/posixregex.c $NH/sys/libnh/libnhmain.c $NH/sys/share/ioctl.c
 $NH/sys/share/unixtty.c $NH/sys/unix/unixunix.c $NH/sys/unix/unixres.c $NH/win/shim/winshim.c
 $ROOT/bridge/nhbridge.c"
LUA="lapi lcode lctype ldebug ldo ldump lfunc lgc llex lmem lobject lopcodes lparser lstate lstring
 ltable ltm lundump lvm lzio lauxlib lbaselib lcorolib ldblib liolib lmathlib loadlib loslib lstrlib
 ltablib lutf8lib linit"

JOBS=$(sysctl -n hw.ncpu)
{
  for f in $SRC; do echo "$NH/src/$f.c $OUT/obj/$f.o nh $OUT/nhflags.rsp"; done
  for f in $OTHER; do echo "$f $OUT/obj/$(basename "${f%.c}").o nh $OUT/nhflags.rsp"; done
  for f in $LUA; do echo "$NH/nhlua/lua/src/$f.c $OUT/lua/$f.o lua"; done
} | xargs -P "$JOBS" -L 1 sh -c '
  if [ "$1" -nt "$2" ] || [ ! -f "$2" ]; then
    if [ "$3" = lua ]; then $CC -O2 -DLUA_USE_POSIX -c -o "$2" "$1"
    else $CC @"$4" -c -o "$2" "$1"; fi
  fi' _ || { echo "compile failed" >&2; exit 1; }

rm -f "$OUT/libnh.a"
$AR rcs "$OUT/libnh.a" "$OUT"/obj/*.o "$OUT"/lua/*.o
echo "$OUT/libnh.a built."
