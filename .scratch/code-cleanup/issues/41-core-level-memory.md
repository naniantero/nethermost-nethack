# 41 — Core: Level memory, terrain shapes, torch sight

Status: claimed
Category: core (test-first)
Blocked by: 24, 34
Risk: medium. T/LevelViewTests.cs:88-129 and T/MeshAndFogTests (`RockKind` ×4, `MergeTerrain` ×3) move to xUnit; `HasTorchSight`, `DyingModel`, debris and `IsFrontDoor` have no test today: write theirs from the code's behaviour first.
Audit: world3d 4.1, 4.6, 4.16; tests-hygiene B8

## Canonical
Pure grid logic in a Core static class, the Godot file a thin adapter: S/FogMask.cs:21-27 over C/FogMaskLogic.cs:14; S/LevelView.cs:2146 over C/LightLayout.cs:32.

## Sites
S/LevelView.cs:1711-1722 `MergeTerrain`, :1652-1657 `ClearHeroTile`, :1724-1732 `LevelChanged` (a query that assigns `_level`), :1675-1698 `RememberFeatures`, stores `_knownByLevel`/`_featureCharsByLevel` (:1077-1079); :1782-1812 `RockKind`, :1814-1822 `IsFrontDoor`, :1769-1778 door axis; :1859-1860 "what gets a Card"; :1384-1405 `DyingModel`; :2298-2322 `HasTorchSight`/`BlocksTorch`; :1479-1550 debris scatter and the tile hash :1565. T/HudLayoutTest.cs:21-24 `WindowFit.Factor` is arithmetic too.

## Change
- `LevelMemory`: `Update(Snapshot) → (known terrain, feature kinds, bool changed)`, `Clear()`.
- `TerrainShapes`: `RockKind` returning an enum (not `"front_rock"`/`""` strings), `IsFrontDoor`, `DoorInRow`.
- `LightLayout.HasSight(known, from, to)`; `_previousLightFade` (S/LevelView.cs:1069) keyed by `(TilePos, kind)` instead of exact `Vector3`.
- Debris placement as a Core function returning positions from the tile hash (same sequence: compare positions before/after).
- LevelView keeps thin wrappers only where tests need them, then drops them (`IsFrontWall` :1780, `Flicker` :2247: tests call the Core).

## Proof
Core facts; `-- level`, `-- mesh` (minus the moved checks, listed under Comments); screenshot of one corridor: debris in the same places.

## Comments
- 41a: Core `LevelMemory` (C/LevelMemory.cs): `Note(Snapshot)` → Level changed (named as the Core's other per-Snapshot trackers, LockedDoors and SkillAdvance, not the ticket's `Update`), `Known`, `FeatureAt`, `Clear`, static `Merge`. One `Memory` (terrain plus features) per Level instead of two parallel stores. LevelView's MergeTerrain, LevelChanged, ClearHeroTile, RememberFeatures, FeatureAt and the stores are gone. The merge now runs at the top of Apply, before ForgetEffects/PoolMist.Clear/TakeDying, none of which reads them. Moved to xUnit from `-- level`: "merge keeps known under none", "merge takes new terrain", "never seen stays none", "level change resets known", "coming back remembers the Level" (level 160 → 155); "apply remembers" and "reset forgets Levels" stay as the view's wiring.
- 41b: Core `TerrainShapes` (C/TerrainShapes.cs): `RockAt(terrain, flags, x, y)` → `enum RockKind { None, Rock, FrontRock }` (LevelView maps it to its "rock"/"front_rock" blocks), `IsFrontDoor`, `GetsCard(GlyphClass, ch)` (what gets a Card; GLOSSARY's Card widened to match). LevelView's `IsFrontWall` wrapper dropped (MapConstants.IsFrontWall); `DoorInRow` was already in MapConstants. IsFrontDoor and GetsCard had no test: facts written from the code, each guard broken once. Moved to xUnit from `-- level`: "seen stone beside corridor is rock", "seen stone south of corridor is front_rock", "unseen stone ahead of corridor is nothing", "seen stone at dead end is rock" (level 155 → 151). The ticket's `MeshAndFogTests` RockKind/MergeTerrain checks were these LevelViewTests ones.
- 41c: LevelView's HasTorchSight/BlocksTorch → Core `LightLayout.HasSight(known, fromX, fromZ, toX, toZ)`, with facts written from the old code (blockers, the corner rule, end-Tile rounding at 14.4/14.5), each guard broken once. `_previousLightFade` is keyed by `LightKey(kind, Tile, Facing)` instead of the light's Vector3: one-to-one with the old positions (sources, torches, candles never shared one; same-Tile sources still share), so the fade carry-over is unchanged. The unused static `LevelView.Flicker` wrapper went. No live check moved.
- 41d: debris scatter → Core `Debris` (C/Debris.cs): `TileHash(x, y)` (also turns the floor blocks), `OnFloor` / `InCorridor(terrain, x, y, DebrisKinds, into)` append `DebrisPiece(Variant, X, Z, Scale, Yaw)` in the same random sequence; `DebrisKinds` carries LevelView's mesh counts and EnvMesh's reaches; LevelView turns the pieces into transforms. Proof: a temporary suite (not committed) dumped every block transform of six random 80×21 maps bit for bit before and after: identical (20 924 lines); the same dump with the anchor 0.18 → 0.181 differs on 581 lines, so it can fail. That replaces the corridor screenshot: identical transforms draw identical pixels. Facts written from the code (thresholds 6/25 %, walls on opposite sides cancel, the stone against the wall, counts, staying in the Tile); one mutation survives in xUnit (bare one corridor Tile in 10 → 11: the ratio check is loose), the dump pins the exact sequence. No live check moved. Smoke flaked (", picks up", then 6 checks on the next run), then passed twice alone.
  Review: a corridor bank fact added (rock only to the north: every piece off the centre line, most against the rock, some across), and the floor's one-to-three count asserted. Left as is: `LightLayout.Hash` is a second Tile hash with the same primes but int wrap + PosMod; merging it with `Debris.TileHash` would move torches and flicker.
