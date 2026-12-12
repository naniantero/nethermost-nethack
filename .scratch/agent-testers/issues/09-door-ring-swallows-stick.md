# 09 — The locked-door ring pops up in a fight and takes the stick

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-141213

## What players met
The newcomer bumped a locked door while a sewer rat was next to them. The game opened the door's Command ring
(Kick, Check for traps, More…) by itself; the next stick pushes aimed the ring instead of moving or attacking, and the
rat kept biting (HP 12/18 at the screenshot).

## Evidence
- dlvl1-pad (turn 41, depth 2): "stick presses near a locked door opened a ring menu that swallowed my moves while a rat bit me."; expected: "attack not blocked by door ring."; screenshot `20261212-141213/dlvl1-pad/screens/003.png` (turn 15, "locked door" ring open, HP 12/18)

## Fix proposal
`game/Scripts/Main.cs` (around line 507–513): `_doors.Note(...)` → `OpenTileRing(door)` opens the ring whenever a
locked door was found, in a fight too. Skip the automatic ring while a hostile monster is in view next to the Hero
(the hostile test `NewcomerHints` uses, `dotnet/NetHack3D.Core/NewcomerHints.cs`), leaving Kick in the ring the
player opens with Ⓐ. Or, in `game/Scripts/RadialMenu.cs` `HandlePad`, let a stick push on a game-opened ring
(`_stickFree` false) close it and go on to the game, as any key already does for the keyboard.

## Comments

2026-12-12: the first proposal. The game no longer opens a locked door's ring while it sees a hostile next to the
Hero (`Hostiles.Beside`, the hostile test the newcomer hints use, now shared in the Core). Core cases in
`HostilesTests`.
