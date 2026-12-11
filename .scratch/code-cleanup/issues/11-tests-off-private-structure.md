# 11 — Tests read views through queries, and the parser gets a test

Status: claimed
Category: tests
Blocked by: 09
Risk: low per site; do it before tickets 34, 46-48: these are the tests a LevelView/CombatFx split breaks without a behaviour change
Audit: tests-hygiene B5, B7, B8, B12, B13, U9-U12, U21, E1

## Canonical
A small read-only query on the view, commented "for tests": `Vitals.IconTile`, `SpellsView.FailColumns`, `HudButton.Marked`, `MessageLog` :80-84, `GetposView` :25.

## Change
- T/LevelViewTests.cs: child names and shader parameter names (:44, :53-56, :160, :196-197, :205-206, :224), structure walks (:259, :350, :423-424, :489-499, :515-527, :596, :227-228), block keys as strings (:30-40, :49), T/MeshAndFogTests.cs:61, :228-232 → one query per assertion group on LevelView/CombatFx (`TorchFlameFade(i)`, `HeroFillLight`, `TrailCount()`, `WordAt(tile)`, `BlockSurface(name)` …).
- Retyped production numbers → the public constants: T/LevelViewTests.cs:46, :53-55, :165, :225, :267-308 (`LevelView.HeroLightEnergy`, make `HeroLightNearTorch` public), (U21).
- Wall-clock asserts driven by hand: T/LevelViewTests.cs:547-555, :172-178, :273-275 → `view._Process(delta)` as :68-73 does; T/MeshAndFogTests.cs:253-257 "fog fast enough": delete (B5).
- T/MeshAndFogTests.cs:236-280 repeats CT/FogAndLightTests.cs:43-106: keep only what the wrapper adds (image size/format, `AtTile`/`VisAtTile`) (U12). One `CheckMesh(label, mesh, minTris, maxTris)` for the three copies (U11). `RoomSnap`, `WithMonster`, `UseJackal` in TestContext (U9, U10). T/MeshAndFogTests.cs:170-175, 206-211 start from `MakeSnap` (E1).
- New in-engine check: `SnapshotParser.Parse(TestContext.MakeSnap(...))` round-trips every key MakeSnap sets; grow MakeSnap with `invent`, `status`, `messages`, `menu`, `spells`, `here` (B12). Add it to the `mesh` suite or a new fast `parser` suite.
- T/HudLayoutTest.cs:45-47, 125, 204: disable the Bridge node after the first Snapshot, as T/ItemShowcase.cs:29 (B13).
- T/SkillTest.cs:73, T/HintsTest.cs:28, 58, 64-65: pixels from `HudTheme` constants and `Root.Size / 2`.

## Proof
`-- mesh`, `-- level` green with at least the same behaviours named (the check count may change: list removed/added names under Comments); `-- layout`, `-- skill`, `-- hints`.

## Comments

Done in lettered steps: 11a mesh/fog tests and room fixtures, 11b HudLayout Bridge off and Skill/Hints pixels, 11c
LevelView/CombatFx test queries, 11d SnapshotParser suite.

11a (`-- mesh` 209 → 204 checks):
- Removed (covered by CT/FogAndLightTests.cs `FogMask_BaseAndCorridorAndVisibility`, or wall-clock): `fog reserved channels`,
  `fog fast enough` (B5), `vis unseen stone unexplored`, `vis closed door along X`, `vis closed door along Z`.
- Renamed: `fog deep in view` → `fog reads a Tile in view`, `fog deep remembered` → `fog reads a Tile out of view`; env
  meshes' `<label> colors aligned` → the shared `<label> arrays aligned` (now also normals).
- `TestContext.Room` / `RoomSnap` (U9) replace the rooms in LevelViewTests, ItemShowcase, MeshAndFogTests.
- Kept: MeshAndFogTests.cs:61 block names as strings: they are LevelView's own block vocabulary (`Blocks` keys); a name
  table for them is ticket 31/47 work.

11b (`-- layout` 67, `-- skill` 9, `-- hints` 16, same names):
- HudLayoutTest disables the Bridge node once the pack is there (B13), as ItemShowcase does.
- SkillTest clicks `Vitals.DiamondCenter()` (new, for tests) instead of `Position.Y + 26`.
- HintsTest: 800 / 450 → `Root.Size / 2`. Kept `> 200` and `< 500` in "a card about a tile is a callout beside it": loose
  bounds (not the top banner, near the hero), not layout numbers a HudTheme constant names.
