# NetHack, Diablo-style, in Unreal

NetHack 5.0 (NetHack General Public License) runs in-process as `libnh.a`. A custom
window-port callback turns its output into a 3D level with real lighting.

## Status
| Piece | State |
|---|---|
| `libnh.a` + `nhdat` build on macOS | done, verified |
| `host/nh_host.c` headless host (thread, callback, scripted input) | done, verified: game starts, hero walks, map mirrors |
| `bridge/` reads `cansee`/`couldsee`/`lit`/`seenv`, light-source list, hero pos | done, verified in the host |
| `unreal/Plugins/NetHackBridge` (subsystem, level actor, camera, light pool) | written, **never compiled**: Unreal is not installed on this Mac |
| Fog-of-war material, wall cutaway, click-to-move, UI, animation from diffs | not started |

## Build the native side
```sh
cd third_party/NetHack/sys/unix && ./setup.sh hints/macOS.501 && cd ../..
make -C src WANT_LIBNH=1 HACKDIR=. libnh.a      # NOT `make all`: top-level make is broken on this snapshot
make -C util WANT_LIBNH=1 makedefs dlb && make -C dat WANT_LIBNH=1
(cd dat && ../util/dlb cf nhdat cmdhelp help hh opthelp wizhelp keyhelp history license usagehlp optmenu data oracles rumors tribute bogusmon engrave epitaph *.lua symbols)
mkdir -p runtime/save && cp dat/nhdat dat/symbols sys/libnh/sysconf ../../runtime/ && touch ../../runtime/{perm,record,logfile,xlogfile,livelog}
cd ../.. && ./host/build.sh && ./host/nh_host "$PWD/runtime"
```
`HACKDIR=.` matters: otherwise `SYSCF_FILE` is an absolute path baked in at build time.

## Known problems (decide before the Unreal step)
- `nhmain()` ends with `exit()`. In Unreal that kills the editor/game when the hero dies or quits.
  Options: patch the core's exit path to `pthread_exit`/longjmp, or run NetHack in a child process
  and talk over a pipe (safest, costs a serialization layer).
- Core is not re-entrant: one game per process, bridge reads only valid on the NetHack thread.
- Role/race are fixed via `NETHACKOPTIONS`; menus (`select_menu`) are stubbed to "nothing selected",
  so inventory/pickup/commands that need a menu do nothing yet.
- `third_party/NetHack` is a shallow clone of the NetHack repo (not vendored); keep it out of git or add as a submodule.
