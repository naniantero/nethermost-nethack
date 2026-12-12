# 33 — Walking into a wall says nothing

Status: resolved
Category: nethack
Size: low
Seen in: 20261212-181310

## What players met
The pad newcomer noticed that bumping into a wall gives no message.

## Evidence
- dlvl9-pad final report: "Bumping into walls gives no message."

## Fix proposal
None: NetHack says nothing on a wall bump unless the `mention_walls` option is on, and it is off by default.
`game/nethackrc` doesn't set it. The terminal is silent too (ADR 0003). Turning the option on would be a product
choice about the Core's options, not a rule change.

## Comments

2026-12-12: developer's choice: say it once the Hero bumps the same wall a couple of times. `WallBumps` (Core): the
second bump in a row into the same Tile (same Tile and turn after a move aimed beside the Hero, no message) adds
NetHack's mention_walls words to the log ("It's a wall.", "It's solid stone.", "It's a tree.", "You cannot pass
through the bars."), once per run of bumps. `mention_walls` stays off (it would also add run-stop lines). Unexplored
Tiles say nothing. `WallBumpsTests`, and a `PadTest` case holding the stick into a wall.
