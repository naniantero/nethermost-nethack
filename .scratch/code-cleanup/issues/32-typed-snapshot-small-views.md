# 32 — Vitals, LevelInfo, MessageLog take the typed Snapshot

Status: resolved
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

## Comments

- 32a (steps 1-2 for Vitals and LevelInfo, one commit: they share Main.cs and the status-field reader). Vitals and LevelInfo take `Apply(Snapshot)`; their `GetString`, Vitals' regex `ParseInt` and `Vitals.Pw` are gone. Status-line reading has one Core home, `StatusLine` (C/StatusLine.cs): `Field` (was `CharacterSheet.FieldValue`), `Number`, `Pw`; tests in CT/StatusLineTests.cs, test-first, the Pw test checked by breaking it once. Main gives `StatusLine.Pw(snap)` to SpellsView and FavouritesView.
  - Not `Snapshot.Hp/HpMax` in Vitals, though the Sites line suggests it: those are the live `u.uhp`/`u.mh` (bridge/nhbridge.c), the bars show the bottom line's figures; switching would change what is shown. A comment in Vitals says so.
  - "A Snapshot without a status leaves the last shown" is now `Status.Count == 0`: the Bridge sends every status field in every Snapshot (gdext nethack_bridge.cpp), so only test Snapshots are empty.
  - Left out: the status key words ("hpmax", "hunger"…) as named constants mirroring the Bridge's `STATUS_KEYS` (conventions-reviewer nit).
  - Proof: core 225 → 239, build 0 errors, mesh 205, level 160, parser 26, menu 28, ring 8, layout 77, smoke 26, spells 20, favs 29 (one run inside the gate failed "a spell row casts" — the random spell was detect monsters — plus "D-pad ↑ opens it": known flakes, 29/29 twice alone).
- 32b (step 1 for MessageLog): `MessageLog.Apply(Snapshot)` reads `Messages` and `Prompt`; Main's four calls pass the Snapshot (FlushSteps reads `QueuedStep.Snap`). `QueuedStep.Raw` stays for `Level.Apply` and `Menu.Apply` (tickets 34, 33). HudLayoutTest and SmokeTest feed typed Snapshots. Proof: core 239, build 0 errors, mesh 205, level 160, parser 26, menu 28, ring 8, layout 77, smoke 26, text 33.
- 32c (step 3): `MenuOverlay.Close()` is public (beside `IsOpen`); Main's two `Menu.Apply(new Dictionary())` call it. Step 4 (tests on typed Snapshots) went with 32a and 32b. Commits: 32a c665504, 32b f5abf96, 32c this one. Proof: core 239, build 0 errors, mesh 205, level 160, parser 26, menu 28, ring 8, smoke 26, spells 20.
