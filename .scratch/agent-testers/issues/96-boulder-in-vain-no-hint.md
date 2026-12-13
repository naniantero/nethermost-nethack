# 96 — A boulder that won't move says only "in vain"

Status: done
Category: clunky
Size: low
Seen in: 20261213-140731

## What players met
The Dlvl 1 newcomer pushed a boulder that wouldn't move and got only NetHack's "You try to move the boulder, but in
vain." She didn't know what to do next. The Dlvl 9 newcomer met the same line. The line and the rule are NetHack's: a
boulder won't move when something is behind it. The newcomer cards (`NewcomerHints`) teach doors, dead ends and stairs,
but nothing about boulders.

## Evidence
- dlvl1-pad final report: "Boulders that won't move give only \"in vain\" and no hint of what to do next."
- `dlvl1-pad/end.json` lastMessages: "You try to move the boulder, but in vain."
- screenshot `20261213-140731/dlvl9-pad/screens/009.png` (turn 85: "You try to move the boulder, but in vain.", the boulder east of the Hero in a corridor)

## Fix proposal
`dotnet/NetHack3D.Core/NewcomerHints.cs`: a one-time `boulder` card when a Snapshot brings NetHack's line (add it to
`CoreText`), on the boulder's Tile. Card text: "Something blocks it on the far side: another boulder, a wall or a
creature. Go round it, or push it from another side." Add the id to `Ids`. Per-input texts aren't needed. Hints can be
turned off, so no press for a veteran (principle 2). A case in `NewcomerHintsTests`.

## Comments

2026-12-13: done. A one-time `boulder` card on hack.c's "You try to move the boulder, but in vain." (`CoreText.PushInVain`): "Something blocks it on the far side: another boulder, a wall or a creature. Go round it, or push it from another side." Same words on every device; it stays until Got it. Case `NewcomerHintsTests.ABoulderThatWontMove_GivesTheBoulderHintOnce`.
