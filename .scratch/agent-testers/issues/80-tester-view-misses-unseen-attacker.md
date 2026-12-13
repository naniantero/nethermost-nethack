# 80 — Tester text screen: an unseen attacker's marker is missing from the view line

Status: done
Category: bug
Size: low
Seen in: 20261212-231038

## What players met
Blind from a trap (issue 87), the pad newcomer was bitten by things she couldn't see ("It bites!") and couldn't tell
from which side. When an unseen monster attacks, NetHack marks its Tile with the remembered-unseen `I` (mhitu.c
`map_invisible`). The 3D view draws that as mist (`TerrainShapes.IsUnseenMarker`), but the testers' `[view]` line
lists a creature only where a monster is seen (`ViewSummary.Lines`: `inView && s.Monsters[i] >= 0`), so the marker never
reads. This is the tester tool. Unconfirmed whether the mist is readable on the Deck: screenshot 013 shows a reddish
smear south-east of the Hero after the fight.

## Evidence
- dlvl1-pad (turn 138, depth 2, good): "I got from 18 to 3 HP in two moves while blind from a flash trap with unseen biters: no warning, and I did not know what was hitting me (\"It bites!\")."; expected: "some hint what hit me." Text screen `[view] stairs up 1 W 2 N · a door 2 W 1 N`: no creature, no marker.
- dlvl1-pad final report: "While blind, the log only says \"It bites!\". I could not tell what was attacking or from which side."
- screenshots `20261212-231038/dlvl1-pad/screens/011.png` (turn 135, HP 3/18, Blind and Deaf icons), `013.png` (turn 149, "It misses!" "It bites!" "You can see again.")

## Fix proposal
`dotnet/NetHack3D.Core/Testers/ViewSummary.cs` `Lines`: add "something unseen 1 E" for a Tile where
`TerrainShapes.IsUnseenMarker` holds (remembered, not only in view). A case in `ViewSummaryTests`. Then judge the mist
on a Deck screenshot: if it doesn't read at arm's length, give it the hostile outline's colour.

## Comments

2026-12-13: done. `ViewSummary.Lines` reads "something unseen 1 E" for a remembered `I` (`TerrainShapes.IsUnseenMarker`,
known, in view or not). Case `ViewSummaryTests.Lines_UnseenAttackerReadsAsSomethingUnseen`. Not done: judging the mist on
a Deck screenshot; the next run's blind tester is the check.
