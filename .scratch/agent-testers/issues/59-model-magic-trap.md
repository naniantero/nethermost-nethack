# 59 — Model: magic trap

Status: needs-triage
Category: model
Size: medium
Seen in: 20261212-193558, 20261212-231038

## What players met
A magic trap was drawn as a letter card `^`. Glyph 4045, drawn 231 times, first on depth 7 at turn 440.

## Evidence
- dlvl5-keys `tally.json`: glyph 4045, `^`, "magic trap", count 231, firstDepth 7, firstTurn 440

## Fix proposal
A magic trap model (a rune circle cut in the floor Tile, faintly glowing), drawn as `LevelView.TrapBlocks` draws the
rolling boulder trap's plate (issue 19).

## Comments

2026-12-12, run 20261212-231038: again. dlvl1-pad `tally.json`: glyph 4045, `^`, "magic trap", count 38, firstDepth 2,
firstTurn 144 (the trap that blinded the newcomer, issue 87). Screenshot `20261212-231038/dlvl1-pad/screens/013.png`
(turn 149, the blue `^` card south of the Hero).
