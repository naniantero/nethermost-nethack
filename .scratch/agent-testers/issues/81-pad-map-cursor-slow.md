# 81 — The pad's Map cursor is slow to cross a Level

Status: done
Category: clunky
Size: medium
Seen in: 20261212-231038

## What players met
Both pad newcomers liked Map travel (Ⓐ on the cursor) but found the cursor slow: it moves one Tile a step, the first
repeat after 0.36 s and then every 0.18 s (`Main.PadStep` → `MapScreen.Step`, `PadInput.RepeatSeconds`), about five
Tiles a second. A Level is 80 Tiles wide. The keyboard's getpos has jumps (`<` `>` stairs, `_` altars, `m` monsters,
`d` doors), which the veteran praised; the pad has none.

## Evidence
- dlvl1-pad (turn 175, depth 3, good): "Map screen with travel (Ⓐ) is great ... Clunky: moving the map cursor far takes many flicks".
- dlvl1-pad final report: "The map cursor needs many flicks to cross the level. A held stick moves about 5 cells per second."
- dlvl9-pad (turn 326, depth 10, good): "Cursor move on the map is slowish and had to be eyeballed."
- screenshots `20261212-231038/dlvl1-pad/screens/005.png`–`008.png` (turn ~105: the cursor walked across Dlvl 1 in steps), `dlvl9-pad/screens/009.png`–`011.png`, `016.png`, `017.png`
- dlvl5-keys final report: "`>` and `{` jump the cursor to stairs and fountains, `d` cycles doors".

## Fix proposal
`game/Scripts/MapScreen.cs` and `Main.PadStep`: while the stick stays held on the Map, grow the step (one Tile for the
first half second, then three); and give the pad getpos's jumps: the triggers (unused while the Map view is open) step the
cursor to the next or previous point of interest from the Snapshot (stairs, doors, altars and fountains, creatures),
nearest first, as the keys' `<`/`>`/`d`/`m` do. Name them in the Map legend's pad text ("LT/RT: next stairs, door,
creature"). Keys and touch unchanged. A `PadTest` case.

## Comments

2026-12-13: done. Held past 0.5 s the Map cursor steps 3 Tiles a step (`MapScreen.FastStep`); LT / RT jump to the
previous / next stairs, door, feature or creature the Hero knows of, nearest the Hero first (`MapJumps`, Core). The
legend's pad hint: "LT/RT: stairs, doors, creatures". Cases `MapJumpsTests`, `PadTest` (8 Tiles in a 0.8 s hold, 4 before).
