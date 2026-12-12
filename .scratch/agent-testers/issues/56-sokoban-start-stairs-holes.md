# 56 — Sokoban's first Level shows stairs up and down and holes at the start

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558

## What players met
The veteran found the Sokoban start odd: stairs up and down both in view, and a row of holes right away.

## Evidence
- soko-keys (turn 2, depth 7, odd): "Sokoban start has stairs down and up both visible, and holes right at the start." Text screen `[view]`: stairs down 4 W 2 S, stairs up 4 W 4 S, a trap ×10.
- soko-keys final report: "The first level showed stairs up and down plus traps at the start, which looked odd for Sokoban."
- screenshot `20261212-193558/soko-keys/screens/001.png`

## Fix proposal
None: that is Sokoban's first Level by design (the stairs down back to the Dungeons, the stairs up past the puzzle,
the holes to fill with boulders). The testers' `[view]` line calls the holes "a trap"; the 3D view draws them.
