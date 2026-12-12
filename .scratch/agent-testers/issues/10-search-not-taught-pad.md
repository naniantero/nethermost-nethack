# 10 — A pad newcomer isn't told that dead ends need searching, or that Ⓨ searches

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-141213

## What players met
The newcomer reached two dead ends on Dlvl 9, guessed Search was the way on, and could only look for it in the ring
(issue 01). Nothing in the game said a dead end hides a passage, and nothing named Ⓨ, which already searches on the
pad.

## Evidence
- dlvl9-pad (turn 19, depth 9): "I hit a dead end with no hint to search."
- dlvl9-pad (turn 59, depth 9): "The game never tells a newcomer that dead ends need searching."; expected: "A reachable Search slice, or a hint about dead ends."

## Fix proposal
Pad Ⓨ sends `s` (`game/Scripts/Main.cs` `PadButton`, `case JoyButton.Y: SendKey('s')`), but the only hint naming Ⓨ
is the low-HP one ("rest (Ⓨ)"); the start hint names the stick, Ⓐ and Start only.
`dotnet/NetHack3D.Core/NewcomerHints.cs`: add a `dead_end` hint when the Hero stands on a corridor Tile with one known
walkable neighbour and no door or stairs in view: "Dead end? Search here a few times (Ⓨ / s / touch and hold
yourself, Search): hidden doors and corridors show up." Add its id to `Ids`. Hints are off for veterans who turn
them off, so no keypress is added (principle 2).

## Comments

2026-12-12: a `dead_end` newcomer hint: the Hero on a corridor with rock or wall on 7 of 8 sides. Pad: "Press Ⓨ a
few times to search here"; keys: s (or 10s); touch: the Hero's ring, Search. Cases in `NewcomerHintsTests`.
