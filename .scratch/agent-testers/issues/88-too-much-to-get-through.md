# 88 — "You are carrying too much to get through" on a diagonal squeeze

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-231038

## What players met
The veteran couldn't move diagonally between two corners: "You are carrying too much to get through." They dropped the
yumi and 37 ya to pass. NetHack forbids that squeeze when the pack weighs over 600 (hack.c `test_move`), whatever the
encumbrance; it isn't Burdened, so no status (terminal or ours) shows it.

## Evidence
- dlvl5-keys (turn 247, depth 5, odd): "\"You are carrying too much to get through\" on a tight diagonal. Same as the terminal game, but with no status line I get no hint about weight; had to drop the bow and arrows to continue." Log: "You drop a +0 yumi." "You drop 37 +0 ya."

## Fix proposal
None (ADR 0003). The terminal shows no weight either.
