#!/bin/sh
# Build the Core (libnh.a: NetHack + Lua + bridge/nhbridge.o) for iOS, without touching the macOS
# objects in third_party/NetHack/src. Same sources and defines as the macOS libnh.a (README), minus
# what iOS lacks: NHUUID (macuuid.m needs AppKit), CRASHREPORT/GREPPATH (exec), and Lua's
# os.execute (LUA_USE_IOS). Run after the macOS build has generated src/date.c and include/nhlua.h.
# Usage: gdext/build-libnh-ios.sh iphoneos|iphonesimulator   -> build/ios/<sdk>/libnh.a
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
NH="$ROOT/third_party/NetHack"
SDK="${1:-iphoneos}"
OUT="$ROOT/build/ios/$SDK"
MIN=15.0
case "$SDK" in
  iphoneos)        TRIPLE="arm64-apple-ios$MIN" ;;
  iphonesimulator) TRIPLE="arm64-apple-ios$MIN-simulator" ;;
  *) echo "usage: $0 iphoneos|iphonesimulator" >&2; exit 2 ;;
esac
export CC="$(xcrun -sdk "$SDK" -f clang) -isysroot $(xcrun -sdk "$SDK" --show-sdk-path) -target $TRIPLE"
mkdir -p "$OUT/obj" "$OUT/lua"

cat > "$OUT/nhflags.rsp" <<EOF2
-g -O2 -I$NH/nhlua/lua/src -I$NH/include -I$ROOT/bridge -Wno-deprecated-declarations \
 -Wno-deprecated-octal-literals -DGNU_LIBC -DDLB -DHACKDIR=\".\" -DDEFAULT_WINDOW_SYS=\"shim\" \
 -DSYSCF -DSYSCF_FILE=\"./sysconf\" -DSECURE -DTIMED_DELAY -DNOMAIL -DCURSES_UNICODE \
 -DSHIM_GRAPHICS -DNOTTYGRAPHICS -DNOSHELL -DLIBNH -DZLIB_COMP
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
    if [ "$3" = lua ]; then $CC -O2 -DLUA_USE_IOS -c -o "$2" "$1"
    else $CC @"$4" -c -o "$2" "$1"; fi
  fi' _ || { echo "compile failed" >&2; exit 1; }

rm -f "$OUT/libnh.a"
libtool -static -o "$OUT/libnh.a" "$OUT"/obj/*.o "$OUT"/lua/*.o
echo "$OUT/libnh.a built."
