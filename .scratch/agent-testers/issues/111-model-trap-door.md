# 111 — Model: trap door

Status: needs-triage
Category: model
Size: low
Seen in: 20261213-175338

## What players met
The trap door was drawn as a letter card (`^`) instead of a 3D model.

## Evidence
- `20261213-175338/dlvl1-pad/tally.json`: glyph 4039, letter `^`, "trap door", count 2, first seen depth 2, turn 31
- `dlvl1-pad/end.json` lastMessages: "Suddenly, the kitten falls through a trap door." "A trap door opens up under you!"

## Fix proposal
A trap door model (the `create-game-assets` pipeline), like the pit's (issue 17) and the rolling boulder trap's (issue 19).
