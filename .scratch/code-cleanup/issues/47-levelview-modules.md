# 47 — LevelView splits along its responsibilities

Status: ready-for-agent
Category: split (read `.agents/skills/godot-csharp/SKILL.md` and `performance-optimization/SKILL.md` first)
Blocked by: 11, 23, 34, 41, 46
Risk: medium-high in total, low per step. T/LevelViewTests (600 lines) reaches into `Blocks`, `Lights`, `Torches`, `Models`, `Cards`: ticket 11 must have moved it onto queries first.
Audit: world3d 4.2 (the responsibility map: use its line ranges), 4.3, 4.6, 4.15

## Steps (one commit each; build and run `-- level`, `-- mesh` between)
a. `LevelLights : Node3D`: light pool, torch placement, flicker, hero-light dimming, torch node and embers (S/LevelView.cs:2129-2243, 2259-2333, 2335-2533). `Rebuild(known, flags, sources, featureKinds, hero)`, `Tick(dt, heroPos)`. Parallel lists become records: `Torch(Root, Flame, Embers)`; `LightState` gains its `OmniLight3D`.
b. `Creatures : Node3D`: monster models, dying, corpses (:1326-1438, 1925-2108). `Place(monsters, glyphs, flags, events)`, `ModelAt`, `TakeDying`, `CorpseFollows`. Per-node state leaves string-keyed metadata (`"mon"`, `"tween"`, `"reveal"`, `"shade"`) for a `Creature` class held in the pools.
c. `HeroActor : Node3D`: model, tween, animation (:1161-1182, 1199-1203, 1281-1295, 1440-1474). `Place(tile, changed, stepTime)`, `Collapse()`.
d. `TerrainBlocks : Node3D`: block registry and instance transforms (:1093-1158, 1476-1650, 2535-2616). `_Ready`'s 45 statements + 9 post-hoc material casts become a data table `(name, mesh, tint, y, surface, accents?)[]`.
e. `FloorItems : Node3D` (:2618-2696) and `FogOfWar` (:1734-1767, 2253-2257).
f. LevelView keeps `Apply` orchestration, picking, the Card pool, HP-drop word and vanish trails. Public mutable collections (:1026-1036) become read-only views or queries. `_sameLevel` (:1080) or the `changed` parameter: one of the two.

## Proof
`-- level`, `-- mesh` after each step; `-- travel`, `-- smoke`, `-- restart` at the end; the screenshot set from ticket 46. LevelView.cs under ~700 lines.
