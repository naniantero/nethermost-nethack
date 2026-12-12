# 40 — The locked-door ring opens for keyboard players and takes their keys

Status: done
Category: bug
Size: medium
Seen in: 20261212-193558

## What players met
The keyboard veteran walked into locked doors and the game opened the door's Command ring (Kick, Check for traps,
More…) by itself. Keys typed while it was up were swallowed. In `game/Scripts/RadialMenu.cs` `_Input`, a top-row
digit 1–9 picks that entry on a Command ring, and a held key's repeats are eaten. A veteran's count (`20s`) after the
bump becomes "pick entry 2". Other keys close the ring and go on. Issue 09 kept the ring out of fights; with keys it
still comes at every locked door. The keyboard has Ctrl-D one key away, so the ring adds nothing there (principle 2).

## Evidence
- dlvl5-keys final report: "Walking into a locked door opens a popup ring (Kick / Check for traps / More); stray keys typed while it was open were swallowed. The ring can also be dismissed with Esc."
- dlvl5-keys verdict (turn 583, good): "the first tips and ring popups ate keys sometimes"
- Which keys were lost isn't on record (no diary note at the moment).

## Fix proposal
- `game/Scripts/Main.cs` `ApplySnapshot` (the `OpenTileRing(door)` branch): open the locked-door ring only while
  `_pointer` is set (the bump came from the stick, a click or a tap), as `ShowQuestions` already does for a prompt's
  ring. A key bump leaves NetHack's own "This door is locked." alone.
- `game/Scripts/RadialMenu.cs` `_Input`: digits pick entries only on a ring the player opened, not on a game-opened one,
  so a count goes on to the game.
- A keys case in `RingKeysTest`: `l` into a locked door opens no ring; `2`, `0`, `s` searches 20 turns.

2026-12-12: developer's choice 3b: back to the ring after a key's bump too; the game-opened ring still takes no digits.
DoorTest: a key bump opens the ring, `20s` over it searches 20 turns, the stick's bump opens it too.
