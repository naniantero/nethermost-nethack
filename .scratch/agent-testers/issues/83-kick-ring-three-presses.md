# 83 — Each kick at a locked door costs three presses on the pad

Status: done
Category: clunky
Size: low
Seen in: 20261212-231038

## What players met
The pad newcomer liked that a locked door opens its ring by itself. But a door often takes several kicks, and each one
was a push into the door (the ring opens), the stick to Kick, then Ⓐ. The game-opened ring opens with nothing aimed
(`RadialMenu.Open`; issue 01's note: "The ring still opens with nothing aimed"), so Kick, its first entry
(`TileCommands.LockedDoorRing`), must be aimed every time.

## Evidence
- dlvl1-pad (turn 175, depth 3, good): "Clunky: ... locked-door kick needs W, N, A each time, the ring doesn't remember Kick".
- dlvl1-pad final report: "Each kick at a locked door needs W, N, A (three presses). The ring does not remember Kick."
- dlvl1-pad `end.json` lastMessages: "Thwack!!" "This door is locked." "Thwack!!" "This door is locked." "As you kick the door, it crashes open!"

## Fix proposal
`game/Scripts/Main.cs` `OpenTileRing` / `game/Scripts/RadialMenu.cs` `Open(..., byGame)`: a game-opened locked-door ring
opens with the entry picked last on a locked door aimed (Kick the first time), so a push and Ⓐ kick again: two presses.
Keys are unchanged (the game's ring takes no digits, issue 40; Ctrl-D stays one key). A `RingKeysTest` pad case.

## Comments

2026-12-13: done. On the pad, the ring a locked door opens has its last pick aimed (`Main._doorPick`, Kick at first;
`RadialMenu.Open(..., aim)`), so a push and Ⓐ kick again: two presses. Keys and touch unchanged (no aim drawn for them).
Case in `DoorTest` (the real Core: push, Kick aimed, Ⓐ, "Whammm!!").
