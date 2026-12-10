# 34 — LevelView and CombatFx take the typed Snapshot

Status: ready-for-agent
Category: pattern
Blocked by: 11, 32
Risk: medium: 42 `view.Apply(TestContext.MakeSnap(...))` calls pass dictionaries
Audit: world3d 3.1, 2.8, 4.12; main-bridge-core 1b, 2.7 (event kinds)

## Sites
S/LevelView.cs:1224 `Apply(Dictionary s, float stepTime)` and string keys at :1226-1228, 1232, 1240, 1256, 1262, 1273, 1301-1305, 1313, 1348-1351, 1690-1692, 1726-1727, 1826-1832, 1845-1846, 2140 (arrays re-marshalled per method); S/CombatFx.cs:285-332 `Play(Array events, …)`. Event kinds as strings: `"hero_die"` S/Main.cs:513, `"kill"` S/LevelView.cs:1348, 1845, S/CombatFx.cs:332.

## Change
- `LevelView.Apply(Snapshot s, float stepTime)`; `CombatFx.Play(IReadOnlyList<CombatEvent>, …)`; event kinds as Core constants (`CombatEvent.Kill`, `HeroDie` …).
- Two behaviours to keep: `ShowHpDrop` skips Snapshots without an `"hp"` key (S/LevelView.cs:1273) and `PlayVanishes` runs only when `"vanishes"` is present (:1262). The typed object has `Hp = 0`/an empty list: model presence (`int? Hp`) in the parser and Snapshot.
- `TestContext.MakeSnap` returns (or has a twin returning) a typed Snapshot via `SnapshotParser.Parse`.
- After this, `raw` leaves `SnapshotReceived`, the step queue (`QueuedStep(Snap, Raw)`) and `ApplySnapshot`; `Snapshot.Serial` (no reader anywhere) is deleted from both sides.

## Proof
`-- level` 160, `-- mesh` 209, `-- travel`, `-- smoke`, `-- restart`; `grep -rn '\["' game/Scripts --include='*.cs' | grep -v Bridge/` shows no Snapshot key string outside the parser.
