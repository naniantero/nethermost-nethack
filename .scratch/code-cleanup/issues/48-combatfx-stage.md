# 48 — CombatFx talks to an interface; model helpers get a home

Status: ready-for-agent
Category: split
Blocked by: 47
Risk: medium; T/LevelViewTests.cs:538-600 builds a bare CombatFx
Audit: world3d 4.8, 4.9, 2.10, 4.3 (`Fire`)

## Sites
LevelView drives Fx (S/LevelView.cs:1265, 1277, 1320, 1415, 1457) and uses its statics for model plumbing that isn't combat (`CombatFx.ApplyRim` :1180, 1940; `RigOf` :1337, 2071; `Meshes` :2076; `BoundsOf` :2077; `CorpseShade` :2033, 2088; `FallTime` :1290, 2041); Fx calls back into the view (`view.ModelAt`, `BodyOf`, `AnimOf`, `Dying`, `CorpseFollows`, `CollapseHero`: S/CombatFx.cs:328-393).

## Change
- `ModelKit` (static): `RigOf`, `Meshes`, `BoundsOf`, `ApplyRim`, `PlayOnce`, `PlayAnim`, `AnimOf`.
- `interface ICombatStage { Node3D? ModelAt(TilePos); Node3D BodyOf(Node3D); AnimationPlayer? AnimOf(Node3D); Node3D? TakeDying(TilePos); bool CorpseFollows(TilePos); void CollapseHero(); }`; `CombatFx.Play(events, ICombatStage)`.
- S/CombatFx.cs:321-406 `Fire` (86 lines): one method per event kind; the literals per kind (:346-403) go through `FeedbackTier` or get names.
- One-shot particle bursts S/CombatFx.cs:692-712 ≡ :735-759 → `Burst(mesh, at, lifetime, config)`. Soft dot texture built twice (S/LevelView.cs:2385-2403, S/CombatFx.cs:632-654) → one.
- `Engine.TimeScale` written at S/CombatFx.cs:278, 313, 447, 452; `Clear()` resets it to 1.0 unconditionally: restore the value it found.

## Proof
`-- level` (combat and feel sections), `-- smoke`; fight one monster in the running game: hit, miss, kill, corpse.
