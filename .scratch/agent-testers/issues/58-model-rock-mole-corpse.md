# 58 — Model: rock mole corpse

Status: needs-triage
Category: model
Size: medium
Seen in: 20261212-193558

## What players met
A rock mole corpse was drawn as a letter card `%`. Glyph 2391, drawn 245 times, first on depth 9 at turn 85.

## Evidence
- dlvl9-pad `tally.json`: glyph 2391, `%`, "rock mole corpse", count 245, firstDepth 9, firstTurn 85; screenshot `20261212-193558/dlvl9-pad/screens/013.png` (turn 129, the large `%` card)

## Fix proposal
A corpse is drawn with its monster's model (`LevelView`, `CorpseSpecies`), so the rock mole model (issue 34) fixes
this one too.
