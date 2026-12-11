# 34 — LevelView and CombatFx take the typed Snapshot

Status: resolved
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

## Comments

- `LevelView.Apply(Snapshot, float)`, `CombatFx.Play(IReadOnlyList<CombatEvent>, …)`; LevelView's helpers (RememberFeatures, LevelChanged, BuildCards, BuildLights, TakeDying, PlayVanishes, ShowHpDrop) read the typed fields, no array re-marshalled per method. Event kinds are `CombatEvent.Hit/Miss/Kill/HeroHit/HeroMiss/HeroDie` (C/Snapshot.cs, mirroring EVENT_KINDS in gdext); CombatFx, LevelView and Main use them.
- `raw` is gone from `NetHackBridgeClient.SnapshotReceived` (now `Action<Snapshot>`), the step queue (a `Queue<Snapshot>`; `QueuedStep` deleted) and `ApplySnapshot`. `Snapshot.Serial` deleted from the parser, the Core and gdext (field, counter, key; library rebuilt).
- Presence not modelled, against the Change text: `ShowHpDrop` skipped a Snapshot without "hp", but the Bridge sends it in every Snapshot and `TestContext.MakeSnap` (ticket 11) always sets it, so `int? Hp` would be a branch nothing reaches; `Hp` stays `int`. An empty `Vanishes` makes `PlayVanishes` a no-op, the same as the key missing.
- Tests: the level tests keep building Bridge-shaped Dictionaries (several edit them before applying); one test-only extension `LevelView.Apply(Dictionary, …)` in T/TestContext.cs passes them through `SnapshotParser`, as the game does. GameSession and TravelAnimTest follow the new event; SnapshotParserTest drops the serial.
- The ticket's grep finds no Snapshot key outside Bridge/ (only Vitals' own icon Dictionary uses `["kind"]`).
- Left out (reviewer nit): nothing pins the kind constants to gdext's EVENT_KINDS beyond the comment.
- LevelView.cs carried another session's `[DEBUG-a4f2]` lines: committed from HEAD plus this ticket's edits only.
- Proof: core 239, build 0 errors, mesh 205, level 160, parser 26, menu 29, ring 8, travel 13, smoke 26, restart 5, door 10 (one earlier run failed "Thwack!!": known flake).
