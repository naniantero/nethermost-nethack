# NetHack, in lit 3D (Godot)

NetHack 5.0 (NetHack General Public License) runs in-process as `libnh.a`. A custom
window-port callback turns its output into a 3D level with real lighting. Targets macOS, then iOS,
then Android. Vocabulary: `GLOSSARY.md`. Decisions: `docs/adr/`.

## Status
| Piece | State |
|---|---|
| `libnh.a` + `nhdat` build on macOS | done, verified |
| `host/nh_host.c` headless host (thread, callback, scripted input) | done, verified: game starts, hero walks, map mirrors |
| `bridge/` reads `cansee`/`couldsee`/`lit`/`seenv`, light-source list, hero pos | done, verified in the host |
| Unreal plugin | deleted, see ADR 0001 (licence); design carries over to Godot |
| Exit / new game / background save in the headless host (ADR 0002) | done, verified: `host/test.sh` |
| NetHack fork as pinned submodule (ADR 0004) | done, verified: `host/test.sh` |
| Godot project + GDExtension Bridge | **next** |
| Fog of war, wall cutaway, tap/click-to-move, native UI panels, Cards, animation from diffs | not started |

## Plan
1. Headless host: intercept `exit`, start a second game in the same process, background save. Mobile depends on it.
2. Fork NetHack, pin a commit, move patches there, add as submodule.
3. Godot first milestone (macOS): Level as 3D blocks, Hero moves with keys and clicks, light only from
   NetHack's Light sources, following camera. No menus or UI yet.
4. Time one monster model, then decide how far models go (Cards until then). Models: own + CC0 packs.
5. Native UI panels for menus, inventory and messages; tooltips for newcomers. Touch: tap to move,
   long press for context actions, small action bar. Gamepad later.
6. iOS, then Android. Background save, Tips, About screen with the release's source link (ADR 0005).

## Build the native side
```sh
git submodule update --init      # shallow clone of the pinned fork commit
cd third_party/NetHack/sys/unix && ./setup.sh hints/macOS.501 && cd ../..
make -C src WANT_LIBNH=1 HACKDIR=. libnh.a      # NOT `make all`: top-level make is broken on this snapshot
make -C util WANT_LIBNH=1 makedefs dlb && make -C dat WANT_LIBNH=1
(cd dat && ../util/dlb cf nhdat cmdhelp help hh opthelp wizhelp keyhelp history license usagehlp optmenu data oracles rumors tribute bogusmon engrave epitaph *.lua symbols)
mkdir -p runtime/save && cp dat/nhdat dat/symbols sys/libnh/sysconf ../../runtime/ && touch ../../runtime/{perm,record,logfile,xlogfile,livelog}
cd ../.. && ./host/build.sh && ./host/nh_host "$PWD/runtime"
./host/test.sh    # lifecycle test: quit, second game, Background save + restore
```
`nh_host <runtime> [script ...]` plays one game per script; `@Q` quits, `@S` does a Background save.

## Patches to NetHack
Fork [naniantero/NetHack](https://github.com/naniantero/NetHack), branch `nethack-godot`, on top of
upstream `ca3c89bf113b` (NetHack-5.0). The submodule pins the branch tip; one commit per change:
- `nethack_exit()` is a function under `LIBNH` (`extern.h`, `libnhmain.c`): it `longjmp`s back
  into `nhmain()`, which returns the exit status instead of killing the process.
- `nh_request_save()` (`libnhmain.c`): Background save via `hangup()`; call on the Core thread,
  then answer the pending input with ESC.
- `ZLIB_COMP` for `WANT_LIBNH` (`hints/macOS.501`); hosts link `-lz`.
- Second game in one process: `init_blstats()` guard derived from `gb` (`botl.c`);
  `allopt_array_reset()` from `early_init()` (`options.c`, `allmain.c`); NETHACKOPTIONS parsed
  from a copy, since `parseoptions()` splits the `getenv()` buffer in place (`cfgfiles.c`).
New patch: commit on `nethack-godot` inside `third_party/NetHack`, push to the fork, commit the new
submodule pointer here. New upstream: rebase the branch, check old saves still load (ADR 0004).
`HACKDIR=.` matters: otherwise `SYSCF_FILE` is an absolute path baked in at build time.

## Known problems
- Menus (`select_menu`) are stubbed to "nothing selected", so inventory/pickup/menu commands do nothing yet.
- Role/race are fixed via `NETHACKOPTIONS`.
- After a Background save the status buffers leak (`freedynamicdata` skips `status_finish()`
  once hang-up window procs are installed). Small, once per save.
- `MAGICCHECK` in `decl.c` still calls `exit(1)` (startup sanity check only).
