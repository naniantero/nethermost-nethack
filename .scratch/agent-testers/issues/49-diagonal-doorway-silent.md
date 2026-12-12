# 49 — A diagonal step into a doorway says nothing, and the wall words don't explain

Status: done
Category: clunky
Size: low
Seen in: 20261212-193558

## What players met
The Dlvl 1 newcomer tried to go through doorways diagonally. NetHack forbids it and, with `mention_walls` off, says
nothing. `dotnet/NetHack3D.Core/WallBumps.cs` (issue 33's fix) names a second bump into a wall, stone, tree or bars, but
has no words for a doorway, so that bump stays silent. The newcomer also found "It's a wall." and "It's solid stone."
(issue 33's words, now showing) too bare: they say what is there, not why the Hero can't pass.

## Evidence
- dlvl1-pad final report: "Doors can't be entered diagonally, and \"It's a wall / solid stone\" gives no explanation."
- dlvl1-pad (turn 60, depth 3, good): "doors can't be entered diagonally with no explanation"
- screenshots `20261212-193558/dlvl1-pad/screens/001.png` (turn 2, "It's a wall." beside a doorway), `002.png` (turn 11, "It's solid stone.")

## Fix proposal
- `dotnet/NetHack3D.Core/WallBumps.cs`: count a diagonal bump into or out of an intact doorway too, and say NetHack's
  own mention_walls words: "You can't move diagonally into an intact doorway." / "You can't move diagonally out of an
  intact doorway." (hack.c `test_move`). Cases in `WallBumpsTests`.
- `dotnet/NetHack3D.Core/NewcomerHints.cs`: a one-time `doorway` card on the first such bump: "Doorways are entered
  and left straight, never diagonally." Hints cost a veteran nothing (principle 2). The wall words stay NetHack's.

## Comments

2026-12-12: Fixed: `WallBumps` names a diagonal bump into or out of an open door with NetHack's mention_walls words (second bump, as the walls). Doorways without a door (or broken) let a diagonal through in NetHack, so they say nothing. No hint card: the words say why.
