# 112 — Model: hole

Status: needs-triage
Category: model
Size: low
Seen in: 20261213-175338

## What players met
A hole was drawn as a letter card (`^`) instead of a 3D model, on Sokoban's second Level (Dlvl 6), whose traps are holes.

## Evidence
- `20261213-175338/soko-keys/tally.json`: glyph 4038, letter `^`, "hole", count 1, first seen depth 6, turn 78

## Fix proposal
A hole model (the `create-game-assets` pipeline); it may share the trap door's (issue 111) or the pit's (issue 17) shape.
