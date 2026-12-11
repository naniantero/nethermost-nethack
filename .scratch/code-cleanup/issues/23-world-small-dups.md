# 23 — 3D world: small helpers written out many times

Status: resolved
Category: dup
Risk: low
Audit: world3d 2.3-2.7, 2.9, 2.14, 3.5, 3.6, 3.11, 3.12, 4.7

## Sites and change
- Tile → world `new Vector3(x, 0, y)`: S/LevelView.cs:1014, 1199, 1277, 1374, 1442, 1564, 1774, 1935, 1949, 2028, 2683, 2693; S/CombatFx.cs:330-331; S/Main.cs:237, 535 → `LevelView.TileCentre(int x, int y)` (+ `Vector2I`/`TilePos` overloads) beside the rule at S/LevelView.cs:13. `HeroPosition()` (:1199) is bypassed inside its own class at :1014, 1277, 1442, 1949.
- Kill the tween kept in node meta: helper `KillMetaTween` S/LevelView.cs:1991-1995, bypassed at S/LevelView.cs:1371-1372, 1431-1436, 2052-2057; S/CombatFx.cs:466-470, 555-571, 805-809 → `KillMetaTween(Node, StringName key)` public static on CombatFx.
- Kill `_heroTween` ×3: S/LevelView.cs:1008-1012, 1283-1288, 1444-1449 → `StopHeroTween()` (also call it from `Reset`, world3d 4.17).
- `FindChild("AnimationPlayer", true, false)` ×6: S/LevelView.cs:1167, 1948, 2068, 2097; S/CombatFx.cs:245, 574 → `AnimOf` (:2096) everywhere, cached per model (:1948 searches per visible monster per Snapshot).
- S/LevelView.cs:1953-1975 walk and dash branches → `MoveModel(model, to, secs, dash)`; name `0.25f`, `0.12f`, `2.0f` beside `HeroStep`.
- MultiMesh setup S/LevelView.cs:2535-2551, 2624-2637, 2640-2659 → `NewInstances(mesh, material, y)`.
- StringName per call: S/LevelView.cs:2256 (`"fog_blend"`, per frame), :1763-1766; S/PoolMist.cs:34; S/DashTrail.cs:71; the meta keys `"tween" "reveal" "mon" "shade" "rest" "fx_tween" "scale_tween" "hit_h" "word_h"` (36 calls) → `static readonly StringName`, as S/LevelView.cs:40-41.
- Bounds by hand S/LevelView.cs:1213, 1655 → `new TilePos(x, y).InBounds`.
- EnvMesh placement numbers restated in LevelView: `0.27f` (S/LevelView.cs:1122-1137) = `EnvMesh.FeatureBase` (S/EnvMesh.cs:329), `0.21f` (:1120) = stairs `y0` (S/EnvMesh.cs:161), `0.335f` (:1126), `(0, -0.19f)` (:1132) → `internal const` in EnvMesh, used by LevelView. Lava `0.05f`/`-0.15f` (:1150) → `WaterThickness`/`WaterCenterY` (:23-24).
- Identical colour literals S/LevelView.cs:1099=1100, 1117=1118, 1125=1149; `new Color(0, 0, 0, 0.8f)` at S/LevelView.cs:2120 and S/CombatFx.cs:501 → named beside `RockColor` (:26).
- S/DeathStage.cs:14-16 `DEATH_STAGE/ZOOM/FADE` → PascalCase like every other constant in the area.

## Proof
`-- level` 160, `-- mesh` 209, `-- travel`, `-- smoke`.

## Comments
- 23a: `LevelView.TileCentre(int, int)` (+ `Vector2I`, `TilePos`) beside the class's rule, at LevelView, CombatFx, Main and
  the tests (Smoke, TravelAnim, ItemShowcase); `HeroPosition()` inside LevelView. Left: `new Vector3(fx0, 0, fy0)` (float
  coordinates from a travel entry) and `new Vector3(d.X, 0, d.Y)` (a direction). `TilePos.InBounds` (and `.Index` in
  `ClearHeroTile`) at the two hand bounds. EnvMesh `internal` `FeatureBase`, `StairsBase`, `FountainSpoutLanding`,
  `SinkNozzle` used by LevelView's blocks; lava uses `WaterThickness`/`WaterCenterY`. `WallColor`, `DoorColor`,
  `WaterColor`, `WordOutline` (LevelView; CombatFx uses `WordOutline`). DeathStage `StageTime`, `Zoom`, `FadeTime`.
  Seen: CombatFx's dust puff is the wall colour's literal, not named as the wall's (its own meaning: left).
- 23b: `CombatFx.KillMetaTween(Node, StringName)` (true when the meta exists: Fall's position/scale resets and the
  corpse's RemoveMeta still only then) at every site; meta keys as `static readonly StringName` (CombatFx
  `WalkTweenMeta` public, the rest private; LevelView `MonMeta`, `ShadeMeta`, `RevealMeta`, `AnimMeta`).
  `StopHeroTween()` ×3. `LevelView.FindAnim(Node)`: the AnimationPlayer found once and kept in meta (HasMeta first),
  used by `AnimOf`, PlaceModel (per Snapshot), the Hero body, corpses, CombatFx's ghost and Fall. `MoveModel(model,
  anim, to, dash)` with `MonsterStepTime` 0.25, `MonsterDashFrom` 2.0, `MonsterDashTime` 0.12 (`LookAt(to)`).
  `NewInstances(mesh, material, y, customData)` for blocks, items and orbs. StringNames for the per-Snapshot/per-frame
  shader parameters (fog_now/was/blend, vis_mask, PoolMist, DashTrail); one-time material setup literals left.
- Not done: `StopHeroTween` from `Reset` (world3d 4.17): that changes behaviour, a bug fix of its own.
- Proof: core 168, build 0 errors, mesh 204, level 160, travel 13, smoke (", picks up" flaked once, known), door
  fails its pet checks ("kitten in the way", "Thwack!!" = the kick hit the pet) on HEAD with 23b parked too:
  map-dependent, not this change.
