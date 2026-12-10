# 41 — Core: Level memory, terrain shapes, torch sight

Status: ready-for-agent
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
