# 17 — Model: pit

Status: resolved
Category: model
Size: low
Seen in: 20261212-141213

## What players met
The pit trap was drawn as a letter card `^`. Glyph 4036, 5 draws over two testers, first on depth 7 at turn 2.

## Evidence
- soko-keys `tally.json`: glyph 4036, `^`, "pit", count 4, firstDepth 7, firstTurn 2
- dlvl9-pad `tally.json`: glyph 4036, `^`, "pit", count 1, firstDepth 9, firstTurn 39 (the travel interrupted by "You fall into a pit!", turn 32)

## Fix proposal
A pit model (a hole in the floor Tile).

## Comments

2026-12-12: The Bridge sends pit and spiked pit Tiles as their own terrain (`NHB_T_PIT`, `TerrainKind.Pit`), so
the Level memory keeps the hole while a creature stands on it. LevelView draws the floor's flagstones cut round a
ragged opening (`pit_rim`, floor material) over earth walls (`pit`); a Hero or monster on the pit stands
`PitSink` 0.42 down in it. Picked from renders.
