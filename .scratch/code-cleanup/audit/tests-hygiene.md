# Tests and repo hygiene audit (read-only, 2026-12-10, HEAD 358f2ac)

Scope read whole: every file in `game/Tests/`, every `.cs` in `dotnet/NetHack3D.Core.Tests/`, `NetHack3D.sln`, the three `.csproj`,
`game/project.godot`, `.gitignore`, `game/.gitignore`, `README.md`. Skimmed: `docs/superpowers/**`, `.scratch/**`, `art/`,
`.agents/skills/create-game-assets/scripts`. Nothing in the project was edited. Paths are relative to `/Users/janimatkala/dev/nethack`.

Item format: `[dead|dup|existing-pattern|bad] file:line(s) — what — evidence — smallest fix — risk`.

---

## How to run the checks

### Core suite (xUnit, pure C#) — run, result below
```sh
dotnet test /Users/janimatkala/dev/nethack/dotnet/NetHack3D.Core.Tests
```
Result now: ✅ `Passed! - Failed: 0, Passed: 154, Skipped: 0, Total: 154, Duration: 21 ms` (dotnet SDK 10.0.202; the test project
targets net10.0, Core targets net8.0). No compiler warnings.
Do NOT run `dotnet test /Users/janimatkala/dev/nethack/NetHack3D.sln`: the sln also holds `game/NetHack3D.csproj`, so it rebuilds
`game/.godot/mono/temp/bin/Debug/NetHack3D.dll` under a running Godot.

### Game project build — run on a scratch copy (a Godot instance, pid 38356, was running `--path game`; I did not touch its DLL)
```sh
cd /Users/janimatkala/dev/nethack/game && dotnet build
```
Result (scratch copy of `game/NetHack3D.csproj` + `Scripts` + `Tests` + `dotnet/NetHack3D.Core`): ✅ 0 errors, 3 warnings:
- `game/Scripts/HerePanel.cs(266,27)` CS0108: `HerePanel.Name(InventoryItem)` hides `Node.Name`.
- `game/Tests/RestartTest.cs(96,13)` and `(97,9)` CA1416: `File.SetUnixFileMode` unsupported on Windows.
None of CS0168/CS0169/CS0219/CS0414/CS0649/CS8321 fire. With IDE0051/0052/0059/0060 switched on (scratch `.editorconfig`,
`-p:EnforceCodeStyleInBuild=true`) only two more show:
- `game/Scripts/LevelView.cs(1858,21)` IDE0059: unnecessary assignment to `t`.
- `dotnet/NetHack3D.Core.Tests/LockedDoorsTests.cs(8,23)` IDE0051: private const `W` unused.
So the compiler is not a dead-code net here: dead members are `public` (see D7) and analyzers are off by default.

### Godot in-engine suite — NOT run (needs the engine, shared `user://` dirs, another session may hold them)
Discovery: there is none. `game/Tests/TestRunner.cs` is a `SceneTree` script; `RunAsync` (lines 18-82) is a hand-written
`if (suite is "all" or "<name>") await X.Run(ctx);` chain. A test file runs only if it has a line there.
```sh
(cd /Users/janimatkala/dev/nethack/game && dotnet build)   # first, after C# changes
godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- all
godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- level   # one suite
```
Suite names → entry point (TestRunner.cs line): `mesh` MeshAndFogTests.RunAll (32), `level` LevelViewTests.RunAll (34),
`travel` TravelAnimTest.Run (36), `smoke` SmokeTest.Run (38), `text` TextInputTest.Run (40), `getpos` GetposTest.Run (42),
`sheet` CharacterSheetTest.Run (44), `pad` PadTest.Run (46), `favs` FavouritesTest.Run (48), `hints` HintsTest.Run (50),
`skill` SkillTest.Run (52), `minimap` MinimapTest.Run (54), `layout` HudLayoutTest.Run (56), `restart` RestartTest.Run (58),
`settings` SettingsTest.Run (60), `hub` HubTest.Run (62), `menu` MenuKeysTest.Run (64), `spells` SpellsTest.Run (66),
`ring` RingKeysTest.Run (68), `door` DoorTest.Run (70). Exit code 0 when `ctx.Fails == 0`, last line `ALL PASSED (N checks)` or
`K FAILED (N passed)`.
No Core needed (fast, safe for a refactor loop): `mesh`, `level`, `menu`, `ring`. Everything else boots `main.tscn` with the real
Core in a fixed `user://test_runtime*` dir.
Screenshots: env `HUB_SHOTS=<dir>` (Favourites/Hub/Spells/Settings tests) or `HUD_SHOTS=<dir>` (HudLayout/Hints/Skill), with a
window (no `--headless`).
Not tests (own `SceneTree` scripts, run by hand): `game/Tests/ItemShowcase.cs` (`OUT=/abs/dir godot-mono --path game -s
res://Tests/ItemShowcase.cs`), `game/Tests/_restyle_shot.gd`.
Native lifecycle test (not in my scope, not run): `/Users/janimatkala/dev/nethack/host/test.sh`.

---

## 1. DEAD

D1. [dead] `game/Tests/DbgInput.cs.uid:1` — orphan uid, tracked in git, no `DbgInput.cs` anywhere — the only orphan `*.uid` in the
repo (checked every tracked/untracked `.uid` against its source) — `git rm game/Tests/DbgInput.cs.uid` — none.

D2. [dead] `game/Tests/_restyle_shot.gd:1-103` (+ `.uid`) — throwaway screenshot script, tracked; referenced by nothing (no README,
doc, skill or script mentions it). Stale against the code: `main.get("Inventory")` (91, 97) and `main.get("Hotbar")` (96) no longer
exist in `Main.cs` (the Hotbar and pack column were removed, ADR 0008; only a comment at `Main.cs:1618` mentions the Hotbar), so
states `verbs`, `hbedit`, `packoff`, `tippack` return null/crash. Also reaches into `MenuOverlay._rows` (75, 87) and hard-coded
pixels (92, 98-100). Fixed `user://inv_hints_off.cfg` (40) — delete both files; if a shot script is wanted, it is ItemShowcase's
pattern in C# — none (commit 358f2ac added it as "the restyle screenshot script"; confirm with the developer's sessions it is not in
use).

D3. [dead?] `game/Tests/ItemShowcase.cs:1-116` — not a test (0 `ctx.Check`), not in TestRunner; a preview renderer living in
`Tests/`. Still valid and documented (`README.md:81`, `.scratch/dungeon-lighting/spec.md:10` names it as the capture pattern), so
keep, but it is a preview tool: fixed runtime dir `user://preview_runtime_items` (20) breaks the "unique RuntimeDir per preview"
rule; 6 fixed frame loops (25-28, 79, 85, 90, 99, 108); `main.GetNode("Bridge")` by name (29) — smallest fix: leave, or move to a
`game/Preview/` folder and take the dir suffix from an env var — low.

D4. [dead] `game/Tests/SkillTest.cs` — has no `.cs.uid` (every other `.cs` under `game/` has one except `game/Scripts/PoolMist.cs`)
— Godot writes the uid when the editor/importer next scans; the file IS registered (`TestRunner.cs:51-52`) — run
`godot-mono --headless --path /Users/janimatkala/dev/nethack/game --import` once and commit the two new `.uid` files — none.

D5. [dead] `game/Tests/TestRunner.cs:9` — the Run doc line lists 20 suite names but not `skill` (registered at 51-52) —
`README.md:79` lists only `mesh|level|travel|smoke|text|getpos|sheet` (7 of 20) — fix both lists, or better print the valid names
from one array (see B1) — none.

D6. [dead] `dotnet/NetHack3D.Core.Tests/LockedDoorsTests.cs:8` — `private const int W = MapConstants.Cols;` never used (IDE0051) —
delete the line — none.

D7. [dead] ~60 snake_case alias methods in `game/Scripts`, left from the GDScript tests that no longer exist
(`LevelView.cs:1047` says so: "GDScript-compatible accessors for remaining GDScript tests during transition") — no `.cs`, `.gd`,
`.tscn` or gdext C++ file calls any of them (searched by name and as `"name"` strings; the only hits are comments in
`MenuOverlay.cs:15-16`). Sites: `MessageLog.cs:20,141`; `RadialMenu.cs:137,225`; `FogMask.cs:19,29,37,49,54`;
`FollowCamera.cs:65,77,87,95`; `EnvMesh.cs:229,297`; `ItemMesh.cs:46`; `CombatFx.cs:138-144,456,479,670`; `TileTip.cs:70`;
`LevelView.cs:89,1048-1049 (_hero_body, _known),1200,1203,1218,1295,1335,1338,1341,2099`; `HeroHpBar.cs:53,62`;
`MenuOverlay.cs:33-35,414,418,519,551,706`; `Vitals.cs:388-391,409,602,605,611,614,620`; `DeathStage.cs:18-19`;
`DashTrail.cs:20-22,88` — delete them (list regenerated with
`grep -rnE 'public [^=(;]*\b[a-z]+(_[a-z]+)+\(' game/Scripts --include='*.cs'`) — low: `LevelView.tile_at` (1218) has a body of
its own, not a one-line forward; read before deleting. This is in the Scripts auditor's area; listed here because it is test debris.

D8. [dead] `game/Scripts/Main.cs:119` `SetHoverForTest` and `Main.cs:117` `CurrentRawSnapshot` — test hooks no test (or other
code) calls — delete — none.

D9. [dead] `game/Tests/PadTest.cs:151` — `ctx.Root.Size = new Vector2I(1600, 900);` at the end; PadTest never changes the size
after line 20 — delete — none.

D10. [dead] README test references to files that do not exist (the GDScript tests are gone): `README.md:16`
(`game/tests/smoke_test.gd`), `:20` (`LevelView._is_front_wall`; it is `MapConstants.IsFrontWall`), `:22`
(`tests/tile_commands_test.gd`), `:31` (`tests/wall_mesh_test.gd`), `:32` (`tests/hud_test.gd`), `:33`
(`tests/inventory_test.gd`, and the inventory column/Hotbar it describes are removed), `:100`
(`res://tests/model_preview.gd`: no such script, no preview script for models at all), `:39` ("Fog of war… not started" while
FogMask and its tests exist — unverified whether it means something else) — point each at the C# suite that replaced it
(`-- smoke`, `TileCommandsTests`, `-- mesh`, `-- layout`, `-- hub`) or drop the row — none.

D11. [dead/unverified] `README.md:133-139` Known problems: "`TestRunner -- all` aborts after the travel suite … seen 2026-12-08" and
"Smoke test failed once in 12 runs: the d-pad walks" — the d-pad no longer walks on the map (PadTest.cs:71 asserts it does not), so
the second is stale; the first is unverified (I did not run the engine suite). If still true, `-- all` is not a usable gate and
suites must be run one by one.

D12. [dead] Plan docs that are finished and describe deleted code: all of `docs/superpowers/plans/2026-12-07-*.md` (6 files) and
`2026-12-08-combat-feedback.md` — every checkbox still `- [ ]` (corridors 23, inventory-grid 15, lights 19, soft-light-edges 16,
tile-names 17, tile-textures 12, combat-feedback 38) though `README.md:25-31` marks each feature "done"; they cite only `.gd` files
(7-25 mentions each, 0 `.cs`), none of which exist. `2026-12-08-hud-phase1-bridge.md` is fully checked (11/11) and also `.gd`-only.
`2026-12-07-inventory-grid.md` and `specs/2026-12-07-inventory-grid-design.md`, `specs/2026-12-08-hud-bg3-design.md` describe the
inventory column/Hotbar that ADR 0008 removed — delete the 8 plans (git keeps them), keep the specs only where an ADR/spec links to
them (`.scratch/hud-hub/spec.md:7` links `2026-12-08-hud-bg3-design.md`) — none. Live: `plans/2026-12-10-floor-detail.md` (9 open
boxes, cites `.cs`, added in c810bf5 today) — unverified whether it is done.

D13. [dead] `.scratch` statuses that lag the work: `.scratch/hud-hub/spec.md:3` says `Status: ready-for-agent` while its 4 issues
are `Status: resolved` and the tests exist (HubTest, SpellsTest, FavouritesTest); `.scratch/dungeon-lighting/spec.md` 19/19 boxes
checked, no Status line; `.scratch/keyboard-cursor/spec.md` and `.scratch/locked-door/spec.md` have no `Status:` line (README:37
says locked-door is done; MenuKeysTest/SettingsTest cover keyboard-cursor); `.scratch/tab-style/variants.html` is a one-off variant
page; `.scratch/touch-device/issues/01…` is `wontfix` — set/ add `Status:` lines (docs/agents/issue-tracker.md asks for one), drop
`tab-style/variants.html` if the choice is made — none.

D14. [dead] Untracked files (`git status --short` shows only these two): `.DS_Store` and `.local/` (11 MB: a sandbox HOME with
`.dotnet`, `.nuget`, `Library`, `share`, plus old throwaway pages `inventory-page`, `inventory-page-3/4/5`, `step2-page`) — add
`.DS_Store` and `.local/` to `.gitignore`; the pages are prototypes of the removed inventory page and can be deleted by their owner
— none. The brief's "many *.cs.uid and font files untracked" is no longer true: commit 358f2ac tracked them.

D15. [dead] Tracked build artefacts: none. `bridge/libnhbridge.a`, `bridge/nhbridge.o`, `build-libnh.log`, `host/nh_host`,
`runtime/`, `gdext/build-template_debug/`, `game/.godot/`, `game/bin/`, `game/nethack_data/`, `dotnet/**/bin|obj` are all ignored
(`.gitignore`, `game/.gitignore`) and untracked. `build-libnh.log` (134 KB, 7 Dec) sits in the root, ignored: delete at will.

D16. [dead] `AGENTS.md` and `CLAUDE.md` are byte-identical, both tracked — make one a one-line pointer to the other (or a symlink) so
they cannot drift — none.

D17. [dead] `dotnet/NetHack3D.Core.Tests/NewcomerHintsTests.cs:61` `TempPath()` — every test writes
`$TMPDIR/hints_test_<guid>.cfg` and never deletes it: 693 such files are in `$TMPDIR` now (0 `favourites_test_*`, because
`FavouritesTests.cs:6-14` is `IDisposable` and deletes its file) — give NewcomerHintsTests the same `IDisposable` + list of made
paths — none.

D18. [dead] Assertions that cannot fail, or assert nothing of what the name says:
- `game/Tests/HubTest.cs:169` "a hero without spells sees the empty Spells view" asserts
  `main.Spells.RowLetters().Length == snap!.Spells.Count`: true for any number of spells — assert `== 0` and an empty-state text.
- `game/Tests/FavouritesTest.cs:146-148` "a spell row casts": `asked = prompt has "direction" || message has energy/cast ||
  count > sent`; `count > sent` holds as soon as any Snapshot arrived after Enter (NextSnap waited for one) — drop the third arm,
  as SpellsTest.cs:58 (`Cast()`) does.
- `game/Tests/SmokeTest.cs:138` `visibleLights >= wantTorches` and `:139` `casters <= … + TorchShadows`: vacuous when the random
  start room is dark (`wantTorches == 0`) — LevelViewTests.RunLevelLights (156-203) already asserts the exact counts on a fixture;
  delete or assert `==`.
- `game/Tests/SmokeTest.cs:87` `start.X > 0`: only fails at column 0, which NetHack never uses.
- `game/Tests/TestRunner.cs:20-23,31-70,78-81`: an unknown suite name (typo, e.g. `-- skills`) matches no `if`, prints
  `ALL PASSED (0 checks)` and exits 0 — fail when `ctx.Passes + ctx.Fails == 0`.
No test without an assert in Core.Tests (154 facts/theory rows, all assert). No commented-out tests, no `Skip=` in either suite.

D19. [dead] Checks that silently do not run (the "N checks" total then varies run to run, nothing says so):
`SmokeTest.cs:170` (`if (loose != null)` — and the `,` pick-up check at 204-207 then depends on that Drop having happened),
`TravelAnimTest.cs:112` (`if (main.IsStepping())` skips 2 checks), `FavouritesTest.cs:139` and `SpellsTest.cs:78`
(`if (book.Count > 1)`), `SkillTest.cs:86`, `HudLayoutTest.cs:94`, `PadTest.cs:136-149` (this one prints "skipped": the only one
that does) — add a `ctx.Skip(name, reason)` to TestContext that prints and counts, use it in every `else` — none.

---

## 2. DUPLICATE

### Game tests (canonical home: `game/Tests/TestContext.cs`, plus one new `game/Tests/GameSession.cs` for the live-Core boot)

U1. [dup] Boot a game: `WipeDir(Rt)` + `Root.Size` + `GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>()` +
`RuntimeDir = Rt` (+ `DebugMode`/`Character`/`HintsPath`) + `Root.AddChild` — 17 sites: `SmokeTest.cs:44-48`,
`TravelAnimTest.cs:15-18`, `RestartTest.cs:72-75`, `SkillTest.cs:20-25`, `DoorTest.cs:26-31`, `MinimapTest.cs:16-20`,
`TextInputTest.cs:28-32`, `GetposTest.cs:17-21`, `CharacterSheetTest.cs:18-22`, `PadTest.cs:19-23`, `FavouritesTest.cs:20-25`,
`HintsTest.cs:93-96`, `HudLayoutTest.cs:25-29`, `SettingsTest.cs:225-228`, `HubTest.cs:22-26`, `SpellsTest.cs:20-25`,
`ItemShowcase.cs:19-24` — one `TestContext.StartGame(string rt, Vector2I size, Action<Main>? setup = null)` returning a session
object — low; keep each suite's own Rt name.

U2. [dup] Snapshot capture + "wait for the next settled Snapshot":
- identical `NextSnap` (bool, 5 s, waits `!Step && !IsStepping`, +1 frame): `TextInputTest.cs:42-50`, `GetposTest.cs:31-39`,
  `CharacterSheetTest.cs:32-40`, `PadTest.cs:33-41`; near copy without the extra frame `SmokeTest.cs:61-68`; without IsStepping
  `TravelAnimTest.cs:30-37` (`NextFinal`).
- identical `NextSnap` (void, 4 s, +0.1 s): `FavouritesTest.cs:45-52`, `HubTest.cs:46-53`, `SpellsTest.cs:47-54`.
- "wait for the first Snapshot" loop: `RestartTest.cs:77-79`, `MinimapTest.cs:24-26`, `FavouritesTest.cs:33-35`,
  `HintsTest.cs:99-101`, `SettingsTest.cs:231-233`, `HubTest.cs:34-36`, `SpellsTest.cs:33-35`, `HudLayoutTest.cs:33-35`.
- `Until(cond)`: identical `SkillTest.cs:29-36` and `DoorTest.cs:42-49`; `FavouritesTest.cs:53-59`; snapshot-count form
  `SmokeTest.cs:70-77`; inline deadline loops `TravelAnimTest.cs:101-103`, `SettingsTest.cs:177-179`.
Fix: the session object from U1 owns `Snap`, `Count`, `Said`, `NextSnap()`, `Until(cond, seconds)`. Risk: medium — the variants
differ on purpose in places (TravelAnim must not wait for IsStepping; Smoke's has no trailing frame); keep those as parameters, and
move one suite at a time.

U3. [dup] `Pad(JoyButton)` press-2 frames-release-2 frames, byte-identical: `GetposTest.cs:105-113`, `CharacterSheetTest.cs:122-130`,
`PadTest.cs:43-51`, `FavouritesTest.cs:213-221`, `HintsTest.cs:107-115`, `SettingsTest.cs:257-265`, `HubTest.cs:277-285`,
`SpellsTest.cs:175-183`; 1-frame variant `TextInputTest.cs:132-141`; inline `SkillTest.cs:59-63` — `ctx.Pad(params JoyButton[])`
— low.

U4. [dup] Key press helpers, 9 shapes: identical `Key(ctx, k, ch)` via `Input.ParseInputEvent` + 0.15 s:
`FavouritesTest.cs:203-211`, `HubTest.cs:267-275`, `SpellsTest.cs:165-173`; `PushInput` form `SettingsTest.cs:239-245`; event
factories `SmokeTest.cs:16-21` (`MakeKey`), `TextInputTest.cs:17-24`, `RingKeysTest.cs:14`, `DoorTest.cs:19-22` (`Digit`),
`MenuKeysTest.cs:100-107` (`Press`); inline `new InputEventKey{…}` `GetposTest.cs:80,83,124`,
`CharacterSheetTest.cs:45,62,67,71,85,90`, the "reset device to keys" line `HudButton.NoteDevice(new InputEventKey { Pressed =
true, Keycode = Key.Shift })` at `DoorTest.cs:57`, `FavouritesTest.cs:43`, `HubTest.cs:44,75,184`, `SpellsTest.cs:45`,
`MenuKeysTest.cs:23,78` — `ctx.Key(Key, char = auto, ctrl/shift/meta)` + `ctx.UseKeys()` — low, but note the two delivery paths
behave differently (B6).

U5. [dup] Screenshot helper: identical `Shot` (HUB_SHOTS, 0.4 s) `FavouritesTest.cs:194-201`, `HubTest.cs:258-265`,
`SpellsTest.cs:156-163`, `SettingsTest.cs:248-255`; (HUD_SHOTS, 0.3 s) `HudLayoutTest.cs:209-216`; inline `HintsTest.cs:31-36`,
`SkillTest.cs:51-56` — one `ctx.Shot(name)`; one env var (two names, HUB_SHOTS vs HUD_SHOTS, one letter apart) — none.

U6. [dup] "Settle" = 4 frames: `HudLayoutTest.cs:233-237`; inline `HintsTest.cs:24-25,39-40,44-45`, `FavouritesTest.cs:118-119`,
`SpellsTest.cs:143-144`, `SkillTest.cs:62-63` (3 frames), `MinimapTest.cs:32-33,43-44,48-49` (2 frames) — `ctx.Settle()` — none.

U7. [dup] Mouse click: `CharacterSheetTest.cs:95-103` (`Click`), `SkillTest.cs:74-76`, `SmokeTest.cs:23-30` (`MakeMouse`,
`MakeMotion`), hover `HudLayoutTest.cs:72,80,97,106` — `ctx.Click(Vector2)`, `ctx.Hover(Vector2)` — none.

U8. [dup] Map scans that re-implement the same search: farthest visible floor `SmokeTest.cs:109-121` (Manhattan) vs
`TravelAnimTest.cs:39-56` (`FarthestFloor`, Chebyshev, skips monsters); free floor neighbour `PadTest.cs:78-82` and `:126-135` —
one helper each on the session object — none.

U9. [dup] Fixture rooms as Dictionary Snapshots: `LevelViewTests.cs:137-149` (`RoomSnap`), `ItemShowcase.cs:31-43`,
`MeshAndFogTests.cs:259-267`, and (as typed arrays) `FogAndLightTests.cs:30-41` (`CarveRoom`), `:77-86` — add
`TestContext.RoomSnap(x0,y0,x1,y1,…)` beside `MakeSnap` — none.

U10. [dup] Monster placement in a Snapshot: `LevelViewTests.cs:410-421` (`DashSnap`) and `:469-484` (`CombatSnap`) are the same
three-array edit; jackal model registration `:406-408` = `:465-467` — one `WithMonster(snap, tile, mon)` + one `UseJackal(view)` —
none.

U11. [dup] Mesh validation, three copies of "one surface, tri count in range, unit normals, arrays aligned":
`MeshAndFogTests.cs:67-97` (`CheckWallMesh`), `:99-119` (`CheckEnvMesh`), `:140-164` (inline in `RunItemMesh`) — one
`CheckMesh(label, mesh, minTris, maxTris)` returning the arrays for the extra per-kind checks — none.

U12. [dup] The same logic tested twice, once slowly: `MeshAndFogTests.cs:236-280` (`RunFogMask`) repeats
`FogAndLightTests.cs:43-106` with the same room (`y 5..15, x 10..30`; vis room `5..10 × 10..16`, doors at (12,9), (10,7), (15,7))
and the same expectations; `FogMask` is a thin Image wrapper over `FogMaskLogic` (`game/Scripts/FogMask.cs`, 55 lines) — keep in the
Godot test only what the wrapper adds (image size/format 247, `AtTile`/`VisAtTile` sampling), drop 249-251 and 272-279 — none.

### Core.Tests (canonical home: a new `dotnet/NetHack3D.Core.Tests/Fixtures.cs`, `internal static class`)

U13. [dup] A full-map Snapshot builder, 6 copies: `NewcomerHintsTests.cs:10-37` (`Room`), `LockedDoorsTests.cs:11-30` (`Room`),
`TileCommandsTests.cs:10-28` (`FloorRoom`), `MinimapModelTests.cs:8-25` (`Level`), `FogAndLightTests.cs:12-19` (`Level`),
`MapConstantsTests.cs:8-13` (`BlankStone`); they differ in fill (Floor/Stone), `Glyphs` fill (0 vs -1) and which arrays exist —
`Fixtures.Map(TerrainKind fill, TilePos hero, …)` — low; the `Glyphs` 0-vs-(-1) difference is load-bearing in NewcomerHintsTests
(`Names[0] = "floor of a room"`).

U14. [dup] "Copy a Snapshot with one property changed" written out field by field because `Snapshot` is a `sealed class` with
init-only properties (`dotnet/NetHack3D.Core/Snapshot.cs:48`), not a record: `NewcomerHintsTests.cs:158-162`,
`LockedDoorsTests.cs:79-83`, `:108-120`, `:174-178` — each copy silently drops the fields it does not list (e.g. `Flags` at
LockedDoors) — give the builders the parameters (hero, depth, messages, invent, spells), or make `Snapshot` a record so `with`
works — low for the builder route.

U15. [dup] `InventoryItem` factory `Item(...)`, 7 copies with different positional args: `CharacterSheetTests.cs:10-11`,
`FavouritesTests.cs:16-17`, `ItemQuestionTests.cs:8-9`, `HereActionsTests.cs:8`, `ItemVerbsAndPromptsTests.cs:8-9`,
`ItemsListTests.cs:8-9`, `LockedDoorsTests.cs:73-74`; in the game suite `HudLayoutTest.cs:160` — one
`Fixtures.Item(letter, cls = ")", name = "a thing", slot = "", buc = "", glyph = 0, qty = 1)` — none.

U16. [dup] `MenuLine` factories: `CharacterSheetTests.cs:143-144` (`Line`), `ItemQuestionTests.cs:18-20` (`Obj`/`Head`/`Extra`),
`HereActionsTests.cs:80` (`Text`), `SpellQuestionTests.cs:14-15` (`Head`/`Line`), `ItemMenuPickTests.cs:8-9` (`Line`), inline
`ItemsListTests.cs:54-57`, `HereActionsTests.cs:104` — `Fixtures.Head/Obj/Pick/Text` — none.

U17. [dup] The wield menu: `ItemQuestionTests.cs:25-33` is a literal copy of `WieldWithEverything()` at `:76-84` in the same file;
`ItemsListTests.cs:52-58` builds it a third time — use `WieldWithEverything()` at 25, share it via Fixtures — none.

U18. [dup] Keys-to-string and labels helpers: `LockedDoorsTests.cs:87` (`Keys`), `TileCommandsTests.cs:33-38` (`KeysOf`),
`ItemVerbsAndPromptsTests.cs:11-14` (`VerbCodes`); `Labels`: `TileCommandsTests.cs:30-31`, `HereActionsTests.cs:17`, inline
`LockedDoorsTests.cs:97,123` — Fixtures — none.

U19. [dup] `SpellEntry` literals: `FavouritesTests.cs:19`, `SpellQuestionTests.cs:8-12`, `LockedDoorsTests.cs:119`, game
`SpellsTest.cs:138-139` — `Fixtures.Spell(letter, name)` — none.

U20. [dup] Production strings retyped in tests: `LockedDoorsTests.cs:9` `Locked = "This door is locked."` duplicates the public
`LockedDoors.Message` (DoorTest.cs:87 uses the constant); "You feel more confident in your weapon skills." is typed 5× in
`SkillAdvanceTests.cs:35,44,55,64,74` and 2× in `game/Tests/SkillTest.cs:46,91` — a test-local const per file is enough (the
literal is the Core's wording, so one literal per file is the contract) — none.

### Production logic re-implemented inside tests

U21. [dup] `LevelViewTests.cs:225` — `Energy(motion) = TorchEnergy * (1 + 0.4 * FlickerAmplitude * motion)` is the production
flicker formula retyped; `:303` retypes the fill easing `Lerp(0.25, 0.8, 1 - exp(-1))`; the hero-fill energies 0.8 / 0.25 are
typed 12× (`:267,268,272,275,281,283,285,291,303,305,308`) though `LevelView.HeroLightEnergy = 0.8f` is public
(`LevelView.cs:44`) and `HeroLightNearTorch = 0.25f` is private (`:45`); `:46` retypes `ColdFill * ColdFillStrength`
(`LevelView.cs:66-67`, public); `:53-55` retype `GlowInView`/`GlowRemembered`/`RememberedShade` (`LevelView.cs:55-56,65`, public);
`:165` types `1.5f` where `:225` uses `LevelView.TorchEnergy` — use the public constants, make `HeroLightNearTorch` public — none;
a tuning change then no longer needs test edits.

---

## 3. A PATTERN ALREADY EXISTS

`game/Tests/TestContext.cs` API (the whole of it):
| line | member |
|---|---|
| 11 | `SceneTree Tree` |
| 12 | `Window Root` |
| 13-14 | `int Fails`, `int Passes` |
| 16 | `TestContext(SceneTree tree)` |
| 21 | `void Check(string name, bool ok, string detail = "")` — prints ✅/❌, counts |
| 30 | `Task WaitFrame()` |
| 35 | `Task WaitSeconds(double seconds)` (scaled by `Engine.TimeScale`) |
| 40 | `static byte[] FilledBytes(byte value)` (TileCount long) |
| 47 | `static int[] FilledInts(int value)` |
| 54 | `static Dictionary MakeSnap(terrain?, flags?, hero?, depth = 1, dnum = 0, events?)` |
| 81 | `static void WipeDir(string path)` |
Use counts outside TestContext: WaitFrame 143, WaitSeconds 58, FilledBytes 14, FilledInts 2, MakeSnap 16, WipeDir 19. It has no
input, no boot, no wait-on-condition helper: that is why section 2 exists.

E1. [existing-pattern] `game/Tests/MeshAndFogTests.cs:170-175,206-211` — builds the Snapshot Dictionary by hand instead of
`TestContext.MakeSnap(terrain, flags, hero)`; the hand-made one lacks `glyphs`, `events`, `hp`, `hp_max` that MakeSnap supplies
(works today only because `LevelView.Apply` tolerates missing keys) — start from `MakeSnap` and overwrite `gclass`/`color`/`chars`
as ItemShowcase.cs:43-76 does — none.

E2. [existing-pattern] `game/Tests/MeshAndFogTests.cs:260` and `LevelViewTests.cs:117,140` — `new byte[C * R]` /
`new byte[MapConstants.TileCount]` for flags where `TestContext.FilledBytes(0)` is the house form — cosmetic, skip unless touching.

E3. [existing-pattern] `game/Tests/LevelViewTests.cs:535-536` — local `WaitReal` (a timer that ignores time scale) because
`TestContext.WaitSeconds` (35-38) cannot — add `bool realTime = false` to `WaitSeconds` — none.

E4. [existing-pattern] `SmokeTest.cs:80-84`, `TravelAnimTest.cs:60-64`, `SkillTest.cs:39-43`, `DoorTest.cs:52-56`,
`FavouritesTest.cs:38-42`, `HubTest.cs:39-43`, `SpellsTest.cs:38-42`, `HudLayoutTest.cs:37-41` return early when the Core did not
start; `TextInputTest.cs:59`, `GetposTest.cs:41-45`, `CharacterSheetTest.cs:42`, `PadTest.cs:53,67`, `MinimapTest.cs:28`,
`HintsTest.cs:103`, `SettingsTest.cs:235` do not and go on to `snap!.…` — follow the first group (falls out of U1) — none.

E5. [existing-pattern] Core.Tests: tile index typed as `y * W + x` where `TilePos.Index` exists and other tests use it
(`NewcomerHintsTests.cs:55-58`, `LockedDoorsTests.cs:33`): `TileCommandsTests.cs:53,61,76,86,91,108,115,142-158`,
`MinimapModelTests.cs:69-70,82-83,102`, `MapConstantsTests.cs:29-31,43-45`, `FogAndLightTests.cs` throughout — cosmetic; do it
when moving to Fixtures.

E6. [existing-pattern] Temp file cleanup: `FavouritesTests.cs:6-14` (`IDisposable`, deletes) is the pattern; NewcomerHintsTests
does not follow it (D17).

E7. [existing-pattern] Sending a command to the game: `main.SendKey(int)` (Main's own entry, used in Door/Skill/Getpos/Hub/Spells)
exists, yet `SmokeTest.cs:103` uses `main.Bridge.SendKey(ch)` (skips Main's bookkeeping, e.g. the locked-door aim and pointer
flag) and `SmokeTest.cs:187-205` calls `main._UnhandledInput(MakeKey(...))` directly (skips `Main._Input`/`NoteDevice` and the GUI)
— unverified whether the bypass is deliberate; use `ctx.Root.PushInput` like TextInputTest unless it is.

---

## 4. BAD PATTERNS

B1. [bad] `game/Tests/TestRunner.cs:29-76` — one `try/catch` round all 20 suites: an exception in one (and the suites use
`snap!`, `batch[^1]`, `mi!.Mesh`, `.First()`, `.Single()` freely: `TravelAnimTest.cs:93`, `MeshAndFogTests.cs:31`,
`LevelViewTests.cs:259,490`, E4's list) skips every later suite and is reported as 1 failure — a table
`(string name, Func<TestContext, Task> run)[]`, loop with try/catch per suite; the same table gives the valid names (D5) and the
"unknown suite" error (D18) — none.

B2. [bad] Order/shared-state dependence between suites in `-- all` (one process, one SceneTree):
- `HudButton` static device state (`game/Scripts/HudButton.cs:553,561` `_padKeys`, `_pointerLast`): suites that need "keys" reset
  it by hand (U4 list); `SettingsTest`, `HintsTest`, `SkillTest`, `MinimapTest`, `HudLayoutTest`, `RingKeysTest` do not and inherit
  whatever the previous suite left (PadTest ends on pad input; MenuKeysTest.cs:73 leaves a mouse click then resets at 78).
- `Engine.TimeScale`: `LevelViewTests.cs:547-555,572-574,595-602` change it; a failure or exception between set and restore leaves
  every later suite's `WaitSeconds` slowed 12-20×.
- `ctx.Root.Size`: `MeshAndFogTests`, `LevelViewTests`, `MenuKeysTest` never set it (headless default 64×64 at first, else the
  previous suite's size); the others each set their own.
- `Main.HintsDefault` (static, `TestRunner.cs:27`) and `Input` axis state (`PadTest.cs:83-87`, `TextInputTest.cs:167-200`).
Fix: `ctx.ResetShared()` called by the runner before each suite (NoteDevice keys, `Engine.TimeScale = 1`, a default Root.Size,
release pad axes) — low.

B3. [bad] Fixed `user://` paths, one process-wide: `user://test_runtime` (Smoke), `test_travel_anim`, `test_restart_a|b|probe|locks`,
`test_runtime_skill|door|minimap|text|getpos|sheet|pad|favs|hints|layout|settings|hub|spells`, `user://test_hints_off.cfg`
(TestRunner.cs:27), `user://test_hints.cfg` (HintsTest.cs:14), `user://test_settings_hints.cfg` (SettingsTest.cs:18),
`user://preview_runtime_items` (ItemShowcase.cs:20) — two sessions running the same suite at once share the Core's lock files and
saves (the project's own memory note: "preview scripts need a unique user:// RuntimeDir or hang") — one
`TestContext.Rt(name)` that appends `OS.GetEnvironment("TEST_RT")` or the process id — low.

B4. [bad] Fixed sleeps instead of waiting on a condition — 45 literal `WaitSeconds(0.x)` in the game tests: FavouritesTest 6,
HubTest 8, SpellsTest 7, SettingsTest 7, LevelViewTests 4, DoorTest 3, HintsTest 3, SkillTest 2, TextInputTest 2, HudLayoutTest 1,
PadTest 1, SmokeTest 1. The costly ones: the shared `Key` helper sleeps 0.15 s per key (`FavouritesTest.cs:210`,
`HubTest.cs:274`, `SpellsTest.cs:172`): HubTest presses 34 keys ≈ 5 s, Favourites 15, Spells 10; every `NextSnap`/`Until` in
Favourites/Hub/Spells/Skill/Door adds 0.1 s (`FavouritesTest.cs:51,58`, `HubTest.cs:52`, `SpellsTest.cs:53`, `SkillTest.cs:34`,
`DoorTest.cs:47`); "wait then assert nothing happened" `SmokeTest.cs:195`, `FavouritesTest.cs:80`, `HubTest.cs:79,164`,
`SpellsTest.cs:76`, `SettingsTest.cs:104` (legitimate, but should be one named helper `ctx.Quiet(0.3)`); `DoorTest.cs:73`
0.5 s after `wizloaddes`; frame counts `SmokeTest.cs:148` (40 frames before unprojecting the hero), `ItemShowcase.cs` (6 loops).
Counting Snapshots instead of waiting for the state: `CharacterSheetTest.cs:46-47,68-69,91-92` (two `NextSnap` "the Core's window,
then its answer") and `:80-81` — replace with `Until(() => main.Sheet.IsOpen())`. Fix order: after U2/U4.

B5. [bad] Wall-clock assertions (flaky under load, e.g. two sessions building): `MeshAndFogTests.cs:253-257` "fog fast enough"
(avg `FogMask.Build` < 5 ms); `LevelViewTests.cs:547-555` hit-stop windows of 30/40/70 ms real time; `:172-178,273-275` step
timing via `WaitSeconds(HeroStep * 2)`; `TravelAnimTest.cs:97-99` "not teleported on frame 1" — drive `_Process(delta)` by hand as
`LevelViewTests.cs:68-73,190-202,263` already do; move the perf check to a benchmark or drop it.

B6. [bad] Five ways to deliver input, with different timing and coverage: `Input.ParseInputEvent` (queued, next frame, whole
pipeline: Favourites/Hub/Spells `Key`, all `Pad`), `ctx.Root.PushInput` (synchronous: TextInput, Settings, RingKeys, Getpos,
CharacterSheet, DoorTest.cs:104,119), `main.GetViewport().PushInput` (SkillTest.cs:74-76), `main._UnhandledInput` direct
(SmokeTest.cs:187-205), `menu.HandleKey` direct (MenuKeysTest.cs:106), plus `EmitSignal(BaseButton.SignalName.Pressed)` for
clicks (FavouritesTest.cs:99,130,167,169; HubTest.cs:76,181,185; GetposTest.cs:131; SettingsTest.cs:118; SpellsTest.cs:107) and
direct view calls (`main.Items.PickVerb`, `main.Favs.Activate`, `main.Settings.PressHints`). A refactor of Main's input routing
(`_Input`/`_UnhandledInput` order, focus) is only really exercised by the ParseInputEvent and Root.PushInput tests — pick
ParseInputEvent for "the player pressed", keep direct calls for view-unit tests, say so in TestContext.

B7. [bad] Tests tied to private structure (each breaks on a harmless refactor):
- underscore members made public for tests: `MenuKeysTest.cs:32,37,39,76` (`menu._cursor`), `:34` (`menu._selected`)
  (`MenuOverlay.cs:43-45`, `_rows` at 44 used by `_restyle_shot.gd:75,87`) — add `CursorLine()` / `IsMarked(i)`.
- child node names and shader parameter names: `LevelViewTests.cs:160` ("Embers"), `:196,205-206` ("Flame"), `:197`
  ("discovery_fade"), `:224` ("flicker_motion"), `:44` ("surface"), `:53-56` ("glow_in_view", "glow_remembered",
  "remembered_shade", "cold_fill"), `:317` (`GetNode<WorldEnvironment>("Environment")` in main.tscn, and the literal 0.006).
- structure walks: `:259` `view.Hero.GetChildren().OfType<OmniLight3D>().Single()` (a second light on the hero throws), `:350`
  FogVolume search, `:423-424` trails found by shader identity, `:489` Label3D search, `:490` first MeshInstance3D's
  `MaterialOverlay`, `:496-499,515-518` material `NextPass`/shader identity, `:522,527` Decal search, `:596`
  `fx.GetChildren().OfType<CpuParticles3D>()`, `:227-228` light slot order (`view.Lights[sourceCount]`), `MeshAndFogTests.cs:228-232`.
- block keys as strings: `LevelViewTests.cs:30-40,49`, `MeshAndFogTests.cs:61` ("wall", "front_wall", "arrow_", "fx_" prefixes).
- pixels: `SkillTest.cs:73` (`diamond.Position.Y + 26`), `HintsTest.cs:28,64-65` (800 / 450 = half of 1600×900 typed out; `:58`
  `> 200`, `< 500`), `HubTest.cs:94` (`StyleBoxFlat { BorderWidthLeft: 0 }`).
- Core internals from a view test: `HudLayoutTest.cs:32,53-55` takes the raw Dictionary and `ItemText.ToInventoryItem`.
Fix: one small query method on the view per assertion group (the code base already does this: `Vitals.IconTile`,
`SpellsView.FailColumns`, `HudButton.Marked`, "for tests" comments at `ItemsView.cs:400`, `MessageLog.cs:80,83`,
`GetposView.cs:25`). Risk: these are exactly the tests a LevelView/CombatFx refactor will break; fix them BEFORE the refactor.

B8. [bad] View tests asserting pure logic that is, or should be, a 20 ms Core test:
- `LevelViewTests.cs:88-94` (`LevelView.MergeTerrain`, static, `LevelView.cs:1711`) and `:116-129` (`LevelView.RockKind`, static,
  `LevelView.cs:1782`): byte-array logic with no Godot types; `LevelView.IsFrontWall` (`:1780`) already forwards to
  `MapConstants` — move both to Core (`MapConstants` or a `LevelMemory`), test in `MapConstantsTests`.
- `HudLayoutTest.cs:21-24` (`WindowFit.Factor`): arithmetic on a size; only `Vector2I` ties it to Godot.
- `MeshAndFogTests.cs:236-280` (U12): already in Core.
- `SkillTest.cs:97-98`: asserts `TileCommands.ForTile(...)` (Core; `TileCommandsTests.cs:57-70` covers it) instead of what the
  view shows.
- `MeshAndFogTests.cs:220-224` (`LevelView.ItemCustomData`, static colour maths) — unverified whether it needs Godot beyond `Color`.
- `HubTest.cs:101,107` recompute the expectation with `ItemsList.Classes/ClassOf` (fine as wiring checks; the logic itself is in
  `ItemsListTests`).

B9. [bad] Random-game dependence: no seed is set anywhere (no "seed" in `Main.cs`, the Bridge client or `game/nethackrc`), so every
live-Core suite plays a different level: `SmokeTest.cs:100-107,127-133` (retry loops to find a move/travel), `PadTest.cs:78-91`
(may find no free neighbour → the check at 91 fails), `PadTest.cs:136-149`, `GetposTest.cs:48-52` (optional farlook tip),
`SettingsTest.cs:134-135,152-153,188-189` (a hint card may or may not be up), `FavouritesTest.cs:178-183` (pick-up may or may not
ask) — DoorTest's `#wizloaddes` room (`DoorTest.cs:59-78`) is the deterministic pattern: build the room in debug mode. Risk of the
fix: medium (debug mode changes some prompts, see SkillTest.cs:71).

B10. [bad] One function = one suite of 20-60 sequential checks sharing one game (`HubTest.Run` 234 lines/63 checks,
`SettingsTest.Run`+2 helpers/54, `TextInputTest.Run`/33, `LevelViewTests.RunLevelLights` 177 lines): a failed step leaves the game
in the wrong state and every later check fails or passes by accident; there is no way to run one case. `HubTest.cs:115,146`:
the local function `Sideways` is used at 115 before its declaration at 146 (legal, hard to follow). Fix (cheap, after U1/U2):
split at the existing `// ── … ──` banners into methods that each start from "map, nothing open".

B11. [bad] `game/Tests/RestartTest.cs:96-97` — CA1416 (Unix-only API) in a project that also targets Android/iOS TFMs
(`game/NetHack3D.csproj:4-5`); and `game/Tests/*.cs` compile into the shipped game assembly (the csproj has no
`<Compile Remove="Tests/**" />` for export configurations) — unverified whether an export excludes them; if not, test code and
`SetHoverForTest`-style hooks ship. Smallest fix: `Condition="'$(Configuration)' == 'ExportRelease'"` Compile Remove.

B12. [bad] Two Snapshot shapes, two fixture families: view tests feed `LevelView.Apply(Dictionary)` via `MakeSnap`
(`TestContext.cs:54-79`), Core tests build `Snapshot` objects (U13); the converter between them,
`game/Scripts/Bridge/SnapshotParser.cs` (235 lines), has no test of its own — it is only exercised through a live Core, so a key
rename shows up as a distant failure in `-- smoke`. `MakeSnap` also lacks keys the parser reads (`invent`, `status`, `messages`,
`menu`, `spells`, `here`…) so it cannot be parsed into a full Snapshot — add one in-engine test `SnapshotParser.Parse(MakeSnap(...))`
round-trip, and grow MakeSnap from it — none.

B13. [bad] `game/Tests/HudLayoutTest.cs:45-47,125,204` — the test calls `main.Here.Hide()` and feeds `Here.Apply`/`Messages.Apply`/
`Vitals.Apply` with hand-made data while the real Core keeps publishing into the same views; the next real Snapshot can overwrite
the fixture between `Settle` and the assert (ItemShowcase.cs:29 disables the Bridge node for exactly this reason) — set
`main.GetNode("Bridge").ProcessMode = Disabled` after the first Snapshot, as ItemShowcase does — low.

---

## Safety net per file

What a refactoring agent can lean on. "Fast" = no Core (`-- mesh`, `-- level`, `-- menu`, `-- ring`, a few seconds); "live" =
boots the real Core (slower, random level). Public-member counts are from a name match against `game/Tests/*.cs`, so approximate.

| File (lines) | Tests that touch it | Covered behaviour | NOT covered — do not trust the tests here |
|---|---|---|---|
| `LevelView.cs` (2697) | fast: `LevelViewTests` (96 checks: RunBlockSurface 24-83, RunCorridor 85-132, RunLevelLights 134-311, RunPoolMist 313-394, RunLevelDash 396-452, RunCombatFx 454-531), `MeshAndFogTests` 58-64, 166-233; live: Smoke 135-139, TravelAnim 97-127, Hints 56 | block→surface id per kind; fog fade/snap on depth/dnum; terrain memory per level + `Reset`; `MergeTerrain`, `RockKind`; torch count, shadows (2), discovery fade, flicker phase; hero step/idle/snap; hero fill light vs torches/doors/walls; pool mist volumes (merge, reuse, hide); dash/vanish trails; item MultiMesh counts, orbs, unknown-object Card; model placement, rim, kill → dissolve → freed, blood decal | `TileAt` picking (mouse→tile) and `tile_at`; the inline block shader's look (only "compiles" + a few uniforms, line 60); `FeatureBlock` per feature char (altar/fountain/throne/sink/grave blocks); monster Cards (letters) and model fallback; `CollapseHero`/`Corpses`/`CorpseFollows`/`Dying`; `AffectsHero`; candle/source light constants; LOD/perf (draw calls, allocations); anything visual. ~53 of 99 public members are never named in a test. Many checks hang on node names/shader params/child order (B7): they break on a structural refactor without a behaviour change |
| `Main.cs` (1829) | live only: every live suite (Smoke, TravelAnim, Text, Getpos, Sheet, Pad, Favs, Hints, Skill, Minimap, Layout, Restart, Settings, Hub, Spells, Door) | boot/stop/second game/dead locks (Restart); new game + save-and-quit (Settings 150-212); key routing for Esc/F1/~/Ctrl-P/Cmd-P/Ctrl-M/Ctrl-X/`i`/`#`/Tab; pad routing A/B/X/Y/Start/Back/LB/RB/D-pad/left stick; right-click ring + drag-release (Smoke 148-160); step queue (`IsStepping`, `FlushSteps`, `AnimateMovement`); view open/close/cycle; prompt mode for Items/Spells; locked-door ring; skill mark | touch (tap, long press: `LongPress`, `TapSlop`, `Moved`, `Msec` — README:23 says "verified by smoke test (emulated touches)"; no touch event exists in any test now); mouse hover tips on the map (`HasHover`, `RefreshTip`, `SetHoverForTest` unused); left-click-to-move through the viewport (tests call `Bridge.SendClick` directly: Smoke 129, TravelAnim 71, Getpos 63); prompt answer rings after a pointer command (`PromptAnswers` wiring, `_promptRing`); `OnRingChosen` "More…" submenus, `HasPendingThen` (travel-then-key); death (`Death`, `Staging`, `Fade`, `DeathStage`); right stick aim; `KeyToCommand`, `IsMapKey`/`IsHistoryKey`/`IsFavouritesKey` as units; `PruneDeadLocks` only via Restart. No fast test at all: every Main check needs the Core and a random level (B9) |
| `EnvMesh.cs` (1116) | fast: `MeshAndFogTests` 45-56, 99-136 | `Floor`, `Door` (2 sizes), `StairsUp`, `StairsDown`, `Bars`, `Feature`: one surface, tri count ≥ min and < 1500, unit normals, colours aligned, some angled normals; floor stone ids | `Altar`, `AltarFlames`, `Arrow`, `FloorFragment`, `Fountain`, `FountainStream`, `FountainWater`, `Grave`, `Sink`, `SinkStream`, `SinkWater`, `Throne`, `TorchFlame` (13 of 19 builders) have no test; no check of shape, bounds (except walls), UVs, winding or vertex colour meaning. The mesh tests only catch "empty/NaN/huge", not "looks different": golden screenshots (ItemShowcase) are the only shape net, and they are manual |
| `ItemMesh.cs` (944) | fast: `MeshAndFogTests` 138-164, 213-218 | every kind in `ItemChars.Values` through `Build(kind)`: one surface, 16-800 tris, unit normals, tinted verts, grounded at y=0, fits 0.65 tile, height range; one MultiMesh instance per kind in a LevelView | the per-kind builders are only reached via `Build`; nothing on shape/colour; `ItemChars` mapping char→kind is only checked by the instance counts at 213-218 (17 hand-typed chars at 177-196) |
| `CombatFx.cs` (875) | fast: `LevelViewTests` RunCombatFx 454-531, RunCombatFeel 533-617, line 61-62 | hit → word "Hit" + flash + clear; kill → fall, dissolve shader, freed, blood decal, cleared on level change; rim shader on hero/monster; hit-stop overlap restores TimeScale; squash settles at One; `Feedback(Medium)` wires trauma+stop+sparks; `HitHeight` | `Lunge`, `Knock`, `Dust`, miss words/colours, `EventStagger` ordering of several events, `PlayOnce`, `SpawnDissolveEcho`, vanish dissolve, hero death sparks, `Sparks` counts/tiers other than Medium, `BoundsOf`, `RigOf`. 46 of 61 public members unnamed in tests. The feel tests are wall-clock (B5) |
| `MenuOverlay.cs` (829) | fast: `MenuKeysTest` (16 checks); live: Smoke 122,145 (`IsOpen`), others only assert "no menu open" | keys' cursor: start on Primary, Tab/Shift-Tab/↓, Space toggles, Enter answers, pick-one/pick-any/pick-none, mouse hides cursor | the grid layout (`IsGrid`, `Columns`, `TILE`) — README:25 "Item Menus as a grid… verified by smoke test" is no longer true, nothing opens a grid menu; mouse clicks on rows; `MoveCursor`/`PressCursor` (the pad path); `Confirm`; scrolling long menus; object lines with glyphs/BUC; the count prefix; letters beyond the first page. Test reads `_cursor`/`_selected` (B7) |
| `ItemsView.cs` (803) | live: `HubTest` 96-143, 197-251; `FavouritesTest` 83-102, 173-176; `HudLayoutTest` 49-67; Smoke 162-185; CharacterSheet 77-79 | rows = pack; class tabs + `[`/`]` + arrows + focus moves; letter selects; verbs list, keycap runs verb; star toggle (key, pad Y, button); prompt mode (lit/dimmed order, bare hands row, Esc, letter, list-everything path); scroll into view | no fast test: all need a live Valkyrie/Wizard pack; `Move` on the pad, `StepClass`, `Accept`/`Ask`/`EndAsk`/`AskCancelled` as units, BUC column, badge, widths. The row/ordering logic itself IS safe: it lives in Core (`ItemsList`, `ItemQuestion`, `ItemVerbs`) with fast tests |
| `HudButton.cs` (801) | indirect only: `Marked` (Settings 38,45; Hub 93,121-127), `HasCursor`, `MarkLineShown`, `NoteDevice` | "selected mark shows / cursor frame shows" on 3-4 buttons; device switching hides/shows the keys' cursor (MenuKeys 71-80, Settings 88-98) | effectively no net: `Make`, `Style`, `SetKey`/`SetKeycapKey`/`PlaceKeycap`/`DrawKeycap`/`KeycapWidth`, `SetToggle`, `SetSelected`, `SetBareLit`, `Compass*`, `TabFace`, fonts, `PadKeys`/`PadKeysChanged` — 35 of 39 public members unnamed. Keycap text is asserted only through `HerePanel.ButtonTexts()` prefixes (Pad 59, 65; Hints 75). Visual regressions need screenshots (`HUB_SHOTS`/`HUD_SHOTS`), compared by eye |
| `RadialMenu.cs` (526) | fast: `RingKeysTest` (8 checks); live: Smoke 150-159, Door 86-123, Skill 64-68 | number keys 1…n, digit past n, keypad digit, echo, Shift+1, other key closes, prompt ring takes no numbers; right-press opens, drag-release on an entry picks; labels for a locked door | click-to-open-then-click-pick, touch long-press open, pad right-stick aim (`Hovered`), dwell (`DWELL`, `STILL`), "More…" nesting, centre entry (`Center`, e.g. "Self"), `CommandIcons`, drawing/geometry (`INNER`, `OUTER`, `GAP`) |

Other nets worth knowing:
- Core (`dotnet/NetHack3D.Core`, 24 files): every class is named in at least one test file; 154 tests, 21 ms. This is the reliable
  net: `TileCommands`, `HereActions`, `ItemVerbs`, `ItemsList`, `ItemQuestion`, `ItemMenuPick`, `SpellQuestion`/`SpellsList`,
  `Favourites`, `NewcomerHints`, `LockedDoors`, `SkillAdvance`, `CharacterSheet`, `MinimapModel`, `GetposCursor`, `PadKeyboard`,
  `PadDirection`, `PromptAnswers`, `MessageHistory`, `ExtCommandMatcher`, `HubNav`, `FogMaskLogic`, `LightLayout`, `MapConstants`.
  `Snapshot.cs` itself has no behaviour to test. Moving logic from a view into Core is the cheapest way to gain a net.
- No test: `SnapshotParser.cs` (B12), `WallMesh` beyond shape sanity, `PoolMist.cs` as a unit (via LevelViewTests 313-394 only),
  `DeathStage.cs`, `HeroHpBar.cs`, `TileTip.cs`, `HudTip.cs` (via HudLayout 69-108 only), `KeyCursor.cs`, `ContextList.cs`,
  `ItemTile.cs`, `HudText.cs`, `HudTheme.cs`, `NetHackPalette.cs`, `PadInput.cs`, all shaders under `game/Shaders/`.
- `host/test.sh` (native lifecycle: quit, second game, background save) — not read in depth, not run.

---

## Conventions observed

Game (in-engine) tests, `game/Tests/`:
- One file = one suite = `public static class XxxTest` (older two: `XxxTests` with `RunAll` calling several `RunYyy`), namespace
  `NetHack3D.Tests`, entry `public static async Task Run(TestContext ctx)`.
- Registered by hand: one `if (suite is "all" or "<short>") await XxxTest.Run(ctx);` in `TestRunner.cs:31-70`, and the short name
  added to the doc comment at `TestRunner.cs:9` (and, in theory, `README.md:79`). Nothing discovers tests.
- A `/// <summary>` on the class says in prose what the suite proves and how to get screenshots.
- A live suite: `private const string Rt = "user://test_runtime_<short>";` → `TestContext.WipeDir(Rt)` → `ctx.Root.Size = …`
  (1280×800 = Steam Deck, or 1600×900) → instantiate `res://main.tscn` as `Main`, set `RuntimeDir` (and `DebugMode`, `Character`,
  `HintsPath`) BEFORE `AddChild` → subscribe `main.Bridge.SnapshotReceived += (s, raw) => …` → wait for the first Snapshot →
  `ctx.Check("<short>: Core starts", …)` and return early if not → checks → `main.QueueFree(); await ctx.WaitFrame();`
  (the Bridge saves and stops on EXIT_TREE: `gdext/src/nethack_bridge.cpp:648-649`; some suites also call `Bridge.SaveAndStop()`).
- A unit-style suite (`RingKeysTest`, `MenuKeysTest`, `LevelViewTests`, `MeshAndFogTests`): `new` the node, `ctx.Root.AddChild`,
  `await ctx.WaitFrame()`, feed it `TestContext.MakeSnap(...)` Dictionaries or hand-made entries, `QueueFree` at the end.
  Time is advanced by calling `view._Process(delta)` directly.
- Assertion: only `ctx.Check("<suite>: <sentence in the game's words>", bool, detail)`; the detail string carries the actual
  values. No exceptions for failures, no assert library. Names read as behaviour ("hub: Esc closes it"); a precondition is written
  in brackets ("settings: (A opens the Other… commands)").
- Sections inside a long Run are marked `// ── title ──`.
- Views expose small read-only query methods for tests (`IsOpen()`, `RowLetters()`, `ButtonTexts()`, `CursorText()`,
  `ShownRect()`, `Marked(b)`), commented "for tests"; layout asserts compare `GetGlobalRect()` against `HudTheme` constants
  (`Edge`, `PanelGap`, `SpaceM`, `TipGap`) with `< 1` px tolerance.
- Hints are off for every suite but HintsTest/SettingsTest (`TestRunner.cs:27-28` points `Main.HintsDefault` at a test file).
- Debug-mode Core (`main.DebugMode = true`, `#wizloaddes`, `^W` wish) for deterministic rooms: DoorTest, SkillTest.

Core tests, `dotnet/NetHack3D.Core.Tests/`:
- xUnit 2.9.3, `net10.0`, implicit usings, nullable on. One `public class XxxTests` per Core class, file `XxxTests.cs`, namespace
  `NetHack3D.Core.Tests`; found by xUnit through `[Fact]`/`[Theory]+[InlineData]` — no registration.
- Two naming styles coexist: `Sentence_with_underscores_reading_as_a_spec` (newer: CharacterSheet, Favourites, ItemsList,
  PadKeyboard, MinimapModel, GetposCursor, MessageHistory, HubNav, ExtCommandMatcher, SpellQuestion) and
  `Subject_Behaviour` PascalCase (TileCommands, LockedDoors, HereActions, SkillAdvance, NewcomerHints, MapConstants, ItemQuestion,
  ItemMenuPick, FogAndLight, ItemVerbsAndPrompts).
- Each file has its own private static fixture builders at the top (`Room`, `Item`, `Line`, `Labels`…): no shared fixture file.
- Files on disk go to `Path.GetTempPath()` with a Guid; `FavouritesTests` cleans up via `IDisposable`.
- Expected values are literals in the Core's own wording (messages, key bytes like `"\u0004l"`, labels).

Repo:
- Specs/issues: `.scratch/<feature>/spec.md` + `issues/NN-slug.md` with a `Status:` line; older plans/specs in
  `docs/superpowers/{plans,specs}/` (GDScript era). ADRs in `docs/adr/`. README's Status table names the test that verifies each
  feature.
- Every `.cs`/`.gdshader` under `game/` has a tracked `.uid` sibling (2 missing: D4).

---

## Not yet audited

- Godot in-engine suite was not run (by instruction): every claim about it is from reading. README:133-139 "Known problems"
  (`-- all` aborting after `travel`) is unverified (D11).
- `host/test.sh`, `host/`, `bridge/`, `gdext/` sources: only grepped for the Bridge's shutdown path, not audited.
- `art/monsters/build.py` (2260 lines): only listed, not read; `art/monsters/build_all.sh` read (nothing dead).
  `.agents/skills/create-game-assets/scripts/{asset_report.py,build_preview_sheet.py}` and
  `.agents/skills/godot-3d-essentials/assets/check_3d_scene.gd`: only checked that their SKILL.md references them (not dead, not
  duplicates of `art/`); contents not read.
- `docs/superpowers/specs/*.md` and `.scratch/**/spec.md`: skimmed by checkbox/status/`.gd`-mention counts and first lines only;
  `plans/2026-12-10-floor-detail.md` done-or-not is unverified (D12).
- D7 (snake_case aliases): found by regex for `public … name_with_underscore(`; single-word lowercase aliases (`FogMask.res()`,
  `FogMask.build()`, `FogMask.cs:19,29`) and underscore properties (`LevelView._hero_body`, `_known`) were spotted by hand, there may
  be more. Each deletion should be compiled.
- "Safety net per file" member lists come from a name match (`.Name` in any test file), so same-named members of other classes
  count as hits (e.g. `Apply`, `IsOpen`, `Items`); the NOT-covered column is reliable, the covered counts are upper bounds.
- B11 (tests compiled into exported builds) and E7 (whether SmokeTest's `_UnhandledInput`/`Bridge.SendKey` bypass is deliberate):
  unverified.
- Static events `HudButton.PadKeysChanged` / `PointerUsed` (`HudButton.cs:559,567`): whether freed views of an earlier suite stay
  subscribed was not checked.
- `game/main.tscn` and `game/Shaders/` were not read.
