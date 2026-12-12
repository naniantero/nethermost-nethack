# 30 — Pad travel from the Map tab "did nothing useful"

Status: resolved
Category: clunky
Size: low
Seen in: 20261212-181310

## What players met
The pad newcomer tried the Map tab's travel (Ⓐ on the cursor) and wrote that it did nothing useful. There is no diary
note with details. In all four Map screenshots the cursor sits on the Hero with the "You" tip: the pad cursor opens
there, and only a stick push moves it (`MapScreen.Step`). Ⓐ at once travels to the Hero's own Tile
(`MapScreen.Travel` → `View.Click`), which does nothing. A second possible cause is NetHack's own travel stop next to
the Oracle's peaceful centaurs (issue 13). Unconfirmed which.

## Evidence
- dlvl9-pad final report: "Travel from the map (A on the cursor) did nothing useful."
- screenshots `20261212-181310/dlvl9-pad/screens/004.png`, `006.png`, `008.png`, `010.png` (Map tab, the cursor on the Hero; 004 shows the "You · Pick up · Search" tip)

## Fix proposal
First a pad case in `game/Tests/GetposTest.cs`: open the Map tab, push the stick to a far explored Tile, Ⓐ, and the
Hero travels. If it passes, `game/Scripts/MapScreen.cs` `Travel`: on the Hero's own Tile, return false and keep the map
open, and have the legend (`ShowLegend`) say "move the cursor with the stick, Ⓐ: travel there".

## Comments

2026-12-12: pad travel to a far Tile works (new `PadTest` case: D-pad the cursor 3+ Tiles out, Ⓐ, the Hero gets
there), so the likely cause was Ⓐ pressed at once on the Hero's own Tile, where the cursor opens: that closed the map
and travelled nowhere. `MapScreen.Travel` now does nothing there (the map stays open), and the pad legend starts with
"Stick: move the cursor".
