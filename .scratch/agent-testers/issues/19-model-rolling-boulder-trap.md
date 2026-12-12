# 19 — Model: rolling boulder trap

Status: resolved
Category: model
Size: low
Seen in: 20261212-141213

## What players met
A rolling boulder trap was drawn as a letter card `^`. Glyph 4032, once, on depth 7 at turn 2 (Sokoban).

## Evidence
- soko-keys `tally.json`: glyph 4032, `^`, "rolling boulder trap", count 1, firstDepth 7, firstTurn 2

## Fix proposal
A rolling boulder trap model (a pressure plate on the floor Tile).

## Comments

2026-12-12: A rolling boulder trap (Bridge `trap_type`) draws a raised stone pressure plate in a dark groove, iron
studs and a round iron boss (`trap_plate`), and no Card. Other trap kinds keep their Card until they get a model
(`LevelView.TrapBlocks`).
