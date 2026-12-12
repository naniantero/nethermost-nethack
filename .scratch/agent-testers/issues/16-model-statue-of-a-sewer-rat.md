# 16 — Model: statue of a sewer rat

Status: resolved
Category: model
Size: medium
Seen in: 20261212-141213

## What players met
A statue of a sewer rat was drawn as a large letter card `r` in a lit room, where a newcomer can take it for a live
rat. Glyph 7314, letter `r`, drawn 190 times, first on depth 2 at turn 32.

## Evidence
- dlvl1-pad `tally.json`: glyph 7314, `r`, "statue of a sewer rat", count 190, firstDepth 2, firstTurn 32; screenshot `20261212-141213/dlvl1-pad/screens/004.png` (turn 41, the `r` card beside the fountain)

## Fix proposal
A statue model for statue glyphs (the monster's model in stone, or one generic statue), so no statue falls back to a
letter card.

## Comments

2026-12-12: A statue Glyph (Bridge `statue_species`) draws the monster's model in grey stone on a low plinth,
frozen in its idle pose (picked 1a from renders: grey stone + plinth, pale marble + plinth, no plinth). A statue of
a monster without a model still shows its letter card.
