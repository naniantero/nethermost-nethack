# 88 — "You are carrying too much to get through" on a diagonal squeeze

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-231038, 20261213-140731

## What players met
The veteran couldn't move diagonally between two corners: "You are carrying too much to get through." They dropped the
yumi and 37 ya to pass. NetHack forbids that squeeze when the pack weighs over 600 (hack.c `test_move`), whatever the
encumbrance; it isn't Burdened, so no status (terminal or ours) shows it.

## Evidence
- dlvl5-keys (turn 247, depth 5, odd): "\"You are carrying too much to get through\" on a tight diagonal. Same as the terminal game, but with no status line I get no hint about weight; had to drop the bow and arrows to continue." Log: "You drop a +0 yumi." "You drop 37 +0 ya."

## Fix proposal
None (ADR 0003). The terminal shows no weight either.

## Comments

2026-12-13, run 20261213-140731: again, the same scenario. The veteran dropped the wakizashi to pass.
- dlvl5-keys final report: "\"You are carrying too much to get through\" appeared when squeezing diagonally. I had to drop the wakizashi to continue."
