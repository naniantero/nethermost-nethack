# 03 — The dungeon level is shown nowhere on the main screen

Status: resolved
Category: bug
Size: medium
Seen in: 20261212-141213

## What players met
After going downstairs the veteran found no Dlvl on the HUD: only "You descend the stairs." and the diamond with 1
(which they guessed is XL). The level number shows only in the Hub's Map tab ("Dlvl 6"). Every tester's text screen
has `[level] TURN … GOLD … ARMOR …` and no depth.

## Evidence
- dlvl5-keys (turn 22, depth 6): "No dungeon level number visible on the main screen after descending; the terminal status line shows Dlvl. Only the message \"You descend the stairs.\" and a diamond with 1 (XL, I guess)."
- dlvl5-keys final report: "D has no Dlvl or HP text, only bars and a diamond with \"1\". The Map tab does show \"Dlvl 6\"."
- dlvl1-pad (turn 41, depth 2): the Map tab is the only place the text screen shows `"Dlvl 2"`; screenshot `20261212-141213/dlvl1-pad/screens/006.png`

## Fix proposal
`game/Scripts/LevelInfo.cs` reads `leveldesc` into `Values()["dlvl"]` but draws no tile for it, and its doc comment
says "The depth shows over the bottom HUD (Vitals), not here"; `game/Scripts/Vitals.cs` draws no depth either. The
design system (`docs/design-system.md`, TextBody row) lists Dlvl among the info rows. Either add a first "Dlvl" tile
to LevelInfo (`AddTile(row, "Dlvl", "Dungeon level", …)`, text from `leveldesc` so Mines/Sokoban read right) or draw
it over the Vitals as the comment says, and fix the comment to match. Principle 4: the Core's status line says it.

## Comments

2026-12-12: LevelInfo has a first tile, DLVL, its figure the status line's `leveldesc` without its prefix ("1";
"Home 1" stays whole). The doc comment says so. Case in `AgentViewTest`.
