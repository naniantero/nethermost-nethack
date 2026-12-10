# 32 — Vitals, LevelInfo, MessageLog take the typed Snapshot

Status: ready-for-agent
Category: pattern
Risk: medium; one view per commit-step
Audit: hud-views-b §3 (first bullet), §2 (`GetString` ×2); main-bridge-core 1b, 2.6, 4.3, 4.9

## Canonical
`SnapshotParser` (S/Bridge/SnapshotParser.cs:13) builds `Snapshot` once; `HerePanel.Apply(Snapshot)`, `Minimap.Apply(Snapshot)`, `MapScreen.Apply(Snapshot)` take it. Key strings belong to the parser alone.

## Sites
- S/Vitals.cs:436-483: raw `Dictionary`, regex `ParseInt` (:644) on "hp"/"hpmax" although `Snapshot.Hp/HpMax` exist; "status_info" raw (:449-455) although `Snapshot.StatusInfo` exists.
- S/LevelInfo.cs:92-111; S/MessageLog.cs:110-120.
- S/Main.cs:478, 480, 505, 417, 446, 590 pass `raw`. S/Main.cs:479 `Spells.SetPw(Vitals.Pw)` and :218 `Pw = () => Vitals.Pw`: the Hero's Pw is read back out of a view.
- S/Main.cs:615, 626 `Menu.Apply(new Dictionary())` to close, because `MenuOverlay.Close` (S/MenuOverlay.cs:772) is private.

## Change
1. `Vitals.Apply(Snapshot)`, `LevelInfo.Apply(Snapshot)`, `MessageLog.Apply(Snapshot)`; their `GetString(Dictionary, …)` helpers go.
2. A Core helper for the Hero's Pw from the Snapshot's status (`snap.Status["ene"]` or what the parser calls it), test-first; Main gives it to SpellsView and FavouritesView; `Vitals.Pw` is no longer read by Main.
3. `MenuOverlay.Close()` public; Main calls it.
4. Tests that feed these views dictionaries (T/HudLayoutTest, T/SmokeTest readers) get a typed Snapshot (the parser round-trip from ticket 11 helps).

## Proof
`-- layout`, `-- smoke`, `-- spells`, `-- favs`, `-- text`, `-- menu`.
