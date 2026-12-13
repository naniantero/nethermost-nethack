# Nethermost: NetHack, in lit 3D (Godot)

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
| Godot project + GDExtension Bridge (`gdext/`, `game/`) | done, verified: `TestRunner -- smoke` |
| First milestone: Level as blocks, keys + click-to-travel, lights from Light sources, follow camera, letter Cards | done, verified by smoke test + screenshot |
| Time one monster model (plan step 4): little dog, Blender script, ~5 min incl. pipeline | done, verified by smoke test + preview; scope in ADR 0006 |
| Rough models for early-level monsters (ADR 0006) | done for difficulty ≤ 3 body plans, verified by preview |
| Wall cutaway: walls south of open ground drawn low (`MapConstants.IsFrontWall`) | done, verified by preview + smoke test |
| Messages and Core Menus over the 3D view (letters, clicks, Enter, Esc) | done, verified by smoke test |
| Command ring on the right button: hold-drag-release or click; Tile Commands first, "More…" for the rest | done, verified by smoke test + `TileCommandsTests` |
| Touch: tap moves, long press opens the Command ring; prompts after a pointer Command get a ring of answers (compass, Yes/No) | done, verified by smoke test (emulated touches) |
| Gamepad: stick moves, B Esc, X the Here panel's first action (else pick up), Y search; Start opens the Hub, A the Here panel, D-pad ↑ Favourites (ADR 0008) | done, verified by `TestRunner -- pad` |
| Pad search and run (2026-12-12, agent-tester issues 22, 23): Ⓨ held ~0.5 s searches 20 turns (the Core stops it); the Hero's ring shows Ⓨ on Search; right trigger held + a stick push runs (Shift+direction) | done, verified by `TestRunner -- pad` + `-- ring` |
| Camera zoom (2026-12-12, agent-tester issue 07): the mouse wheel, a trackpad's or two fingers' pinch on the map, the right stick on the map; 0.8–1.8 of the screen's distance | done, verified by `TestRunner -- pad` + `PinchTests` |
| Item Menus as a grid (Glyph, letter, name; grouped by kind; mouse, touch, keys, 2D gamepad cursor) | replaced by the Hub's Items view (ADR 0008), verified by `TestRunner -- hub` |
| Tile names: mouse tooltip and ring middle, from the Glyph (spec 2026-12-07) | done, verified by smoke test |
| Tile textures: masonry base look in the block shader (spec 2026-12-07) | done, verified by smoke test + developer look; more variety later |
| Lights: wall torches in lit rooms, inner fills, flicker, cold blue fill (spec 2026-12-07) | done, verified by tests + developer look; phones follow-up |
| Soft light edges: blurred view/lit mask sampled in the block shader, fade between Snapshots (spec 2026-12-07) | done, verified by tests + preview screenshot; developer look pending |
| Corridors: rock walls beside corridors, wobbly faces, full-width ground, remembered terrain (spec 2026-12-07) | done, verified by tests + preview screenshot; developer look pending |
| Stone meshes: 3D masonry walls (`WallMesh`), flagstone floors, planked doors, stairs, bars, features (`EnvMesh`); cracks, mould, per-stone tint (stone id in vertex alpha) in the block shader. Per instance: wall 538 tris, rock 160, floor 58 | done, verified by `TestRunner -- mesh` + preview screenshot; developer look pending |
| HUD phase 2 (spec 2026-12-08): vitals (HP/Pw bars, Lvl + XP bar, condition icons with tooltips) at the bottom, Dlvl/gold/turn/AC box top-right; status text removed | done, verified by `TestRunner -- layout` + smoke test + screenshot; a more graphic look later |
| HUD phase 3 (spec 2026-12-08): inventory column on the right (2-col named tiles by class, BUC border, worn badge, burden), context list of verbs per item (key + auto-picked item Menu line), item tips on hover / long press; Tab or a narrow screen collapses it | removed: the Hub's Items view replaced the column and its Hotbar (ADR 0008), verified by `TestRunner -- hub` |
| HUD phase 5 (spec 2026-12-08): message history window (Ctrl-P / Cmd-P, left column, tabs by type), getlin text field, `#` command list with autocomplete (the Bridge waits for the UI's answer) | done, verified by `TextInputTest` + `MessageHistoryTests` / `ExtCommandMatcherTests` + screenshot |
| HUD phase 6 (spec 2026-12-08): minimap top-right (whole level, LevelInfo row under it, click travels), full-screen map (Ctrl-M / pad Back), getpos cursor (frame on the tile, info line with Travel here/Select and Cancel; mouse, stick, minimap move it); the Bridge publishes `getpos` | done, verified by `GetposTest` + `MinimapModelTests` / `GetposCursorTests` + screenshot |
| HUD phase 7 (spec 2026-12-08): Character sheet on Ctrl-X (pad B closes): paper doll laid out like a body, weapons row below, empty slots faded; Str..Cha, AC, Lvl, XP, alignment, hunger, conditions; the Core's attributes text, its window answered at once | done, verified by `CharacterSheetTest` + `CharacterSheetTests` + screenshot |
| Locked door (spec `.scratch/locked-door/spec.md`, 2026-12-10): walking into one opens the Command ring on it (Kick, Unlock with a key, Check for traps, Cast); the door is remembered as locked; ring entries take 1…9; `autounlock:none` | done, verified by `LockedDoorsTests` + `TestRunner -- ring` + `-- door` (real Core, debug mode) |
| Skill can rise (2026-12-10): after "You feel more confident…" Enhance is first among the Hero's commands (ring, Other…, pad Ⓐ) and the level diamond turns gold with a ▲ mark, a click runs #enhance, until a raise or "Current skills:"; a Newcomer hint says it once | done, verified by `SkillAdvanceTests` + `TestRunner -- skill` (real Core, debug mode) + screenshot |
| Animation from diffs | not started |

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
./host/test.sh    # lifecycle test (builds the host first): quit, second game, Background save + restore
```

## Build and run the Godot app (macOS, arm64)
Godot 4.7 (`brew install --cask godot`), CMake. godot-cpp is a submodule pinned at
`godot-4.5-stable` (extensions built against 4.5 load in later 4.x).
```sh
./gdext/build.sh                 # bridge + godot-cpp + libnethack dylib into game/bin, Core data into game/nethack_data
godot-mono --path game           # play: arrows/hjklyubn move (Shift runs), left click moves/travels,
                                 # right button: Command ring (hold-drag-release, or click to open and pick)
                                 # touch: tap moves, long press opens the ring
                                 # gamepad: buttons in Main.PadButton, sticks and D-pad in PadInput
                                 # Hub (Esc, pad Start, top-right button): Items, Spells, Character, Map; Settings under it (↓ ↓)
                                 # Settings: also pad Select and the ≡ button; Tab: the Here panel's buttons
                                 # Favourites (~ or F1, pad D-pad ↑, the ★ button); star with * / pad Y
                                 # Ctrl-P / Cmd-P: message history; # opens the command list
                                 # Ctrl-M (or the Hub's Map) opens the full map: click travels
                                 # `;` / `_`: a cursor on the map, confirm with . / Enter / A or the button
(cd game && dotnet build)        # after C# changes, before running Godot from the command line
godot-mono --headless --path game -s res://Tests/TestRunner.cs -- all   # or one suite: names in TestRunner.Suites (game/Tests/TestRunner.cs)
dotnet test dotnet/NetHack3D.Core.Tests   # pure logic: ring Commands, item verbs, favourites, history, # matching, map model and frame, getpos cursor, character sheet
scripts/bench.sh perf | soak            # deterministic tris/draws per Level and a seeded soak (hangs, errors); compare with reports/bench/ (AGENTS.md "Bench")
OUT=/abs/dir godot-mono --path game -s res://Tests/ItemShowcase.cs   # renders every floor item, both stairs and an altar to PNGs
```
The app copies `nethack_data/*` and `nethackrc` (options, mouse binding) into `user://nethack`
and runs the Core there. Closing the window does a Background save; the next start restores it.
Messages, prompts and Core Menus show over the 3D view; y/n prompts and directions wait for a key.
Commands the ring sends that need a direction or an item ask for it like the keyboard ones do;
after a pointer Command a direction or y/n prompt opens a ring of its answers (`PromptAnswers`),
after a key the keyboard answers it.
Outside lit areas the scene has only a faint ambient light so Remembered Tiles stay readable.
Lit rooms are lit by flickering wall torches (`LightLayout`), with dim fills where floor is beyond a torch's reach.
## Build and run on iOS (iPhone, iPad)
Xcode, an Apple Development certificate (team in `game/export_presets.cfg`), Godot 4.7 .NET export
templates (Editor → Manage Export Templates, or unpack the release's `.tpz` into
`~/Library/Application Support/Godot/export_templates/<version>.mono`). Do the macOS native build first:
the iOS one reuses its generated `date.c`, `nhlua.h` and `nhdat`.
```sh
./gdext/build-ios.sh             # Core + Bridge for iphoneos and iphonesimulator -> game/bin/libnethack.ios.template_debug.xcframework
./gdext/build-ios.sh template_release
godot-mono --headless --path game --export-debug iOS ../build/ios/export/NetHack3D.ipa   # signed .ipa
xcrun devicectl list devices     # the phone's identifier
xcrun devicectl device install app --device <id> build/ios/export/NetHack3D.ipa
xcrun devicectl device process launch --device <id> --console --terminate-existing fi.matkala.nethermost   # phone unlocked
```
On a phone or tablet the HUD is drawn in the screen's points (`WindowFit`, 3× on an iPhone) and shows no keys
(`HudButton.KeysShown`): no keycaps, key hints or their room, but a pad button's keycap while the pad is used
(`HudButton.CapShown`).

## Build and run on Android (phone, tablet)
Android SDK and NDK (Android Studio's SDK Manager, `~/Library/Android/sdk`), a JDK 17+ set in Godot's Editor Settings
(`export/android/java_sdk_path`) and Godot 4.7 .NET export templates. Do the macOS native build first: the Android one
reuses its generated `date.c`, `nhlua.h` and `nhdat`. The debug key is Android Studio's (`~/.android/debug.keystore`).
```sh
./gdext/build-android.sh                     # Core + Bridge for arm64-v8a -> game/bin/libnethack.android.template_debug.arm64.so
./gdext/build-android.sh template_release
GODOT_ANDROID_KEYSTORE_DEBUG_PATH=~/.android/debug.keystore GODOT_ANDROID_KEYSTORE_DEBUG_USER=androiddebugkey \
  GODOT_ANDROID_KEYSTORE_DEBUG_PASSWORD=android \
  godot-mono --headless --path game --export-debug Android ../build/android/export/Nethermost.apk
~/Library/Android/sdk/platform-tools/adb install -r build/android/export/Nethermost.apk   # USB debugging on
~/Library/Android/sdk/platform-tools/adb shell monkey -p fi.matkala.nethermost -c android.intent.category.LAUNCHER 1
~/Library/Android/sdk/platform-tools/adb logcat -s godot   # the game's output
```
The HUD is drawn in Android's dp (`WindowFit`: screen dpi / 160, 1.33 on a Galaxy Tab A9), with no keys, as on iOS.
The export runs C# on .NET for Android, which Godot still calls experimental; only arm64-v8a is built (add `x86_64` to
`build-android.sh` and the preset's architectures for an emulator).

## Monster models
A species with `game/models/monsters/<species>.glb` (spaces as `_`) stands in the Level as a
model instead of its Card: idle loop, walk loop when it moves, facing the Hero at rest.
Models are built by Blender 5 from data, no hand modelling:
```sh
blender -b -P /Users/janimatkala/dev/nethack/art/monsters/build.py -- little_dog glb    # -> game/models/monsters/
blender -b -P /Users/janimatkala/dev/nethack/art/monsters/build.py -- little_dog still --yaw 90 [--action walk --frame 4]
godot --headless --path /Users/janimatkala/dev/nethack/game --import                    # after a new or changed .glb
/Users/janimatkala/dev/nethack/art/monsters/build_all.sh [id ...]                        # every JSON (or the ids) + import
```
`art/monsters/<id>.json` holds a body plan (`quadruped`, `humanoid`, `blob`, `eye`, `bug`,
`flyer`), sizes (Tile = 1), `scale` (game size: real animals ×1.8, tiny ones more, so they read
from the play camera; humanoids are authored at game size), colours (a missing one takes the
first) and optionally its own loops as sine channels per bone; without `anims` the plan's
defaults are used. `<id>` is the Core's gender-neutral name (`gnome leader`, not `gnome lord`).
Stills go to `art/monsters/out/` (ignored). 158 species so far (ADR 0006 lists the plans and options).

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
- `freedynamicdata()` frees the status buffers after a hangup too (`save.c`): hup window procs
  have `wincap2 == 0`, which hid `VIA_WINDOWPORT()`.
- `MAGICCHECK` (`decl.c`) calls `nethack_exit()`, not `exit(1)`; `raw_printf()` before
  `choose_windows()` goes to stderr instead of a NULL window proc (`pline.c`).
- `savemonchn()` frees monsters' inventories in a free-only pass too (`save.c`): it called
  `saveobjchn()` on `minvent` only when writing, so a game ended without a save leaked them.
New patch: commit on `nethack-godot` inside `third_party/NetHack`, push to the fork, commit the new
submodule pointer here. New upstream: rebase the branch, check old saves still load (ADR 0004).
`HACKDIR=.` matters: otherwise `SYSCF_FILE` is an absolute path baked in at build time.

## Known problems
- The live suites play a random game (no seed): `travel`, `favs` and `smoke` fail now and then on a map
  that doesn't suit them (seen 2026-12-10). Rerun one before blaming a change.
- `godot --headless --import` crashed once on the very first import of the project; not reproduced since.
- Role/race are fixed via `NETHACKOPTIONS`.
