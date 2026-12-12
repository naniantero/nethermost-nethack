# 59 — Model: magic trap

Status: needs-triage
Category: model
Size: medium
Seen in: 20261212-193558

## What players met
A magic trap was drawn as a letter card `^`. Glyph 4045, drawn 231 times, first on depth 7 at turn 440.

## Evidence
- dlvl5-keys `tally.json`: glyph 4045, `^`, "magic trap", count 231, firstDepth 7, firstTurn 440

## Fix proposal
A magic trap model (a rune circle cut in the floor Tile, faintly glowing), drawn as `LevelView.TrapBlocks` draws the
rolling boulder trap's plate (issue 19).
