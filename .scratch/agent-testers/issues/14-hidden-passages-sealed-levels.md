# 14 — Levels whose way on is hidden

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-141213

## What players met
Two testers stopped on a Level whose way on is behind hidden doors or corridors: the veteran searched about 500
times on Dlvl 6 and found one hidden door whose corridor dead-ended; the newcomer found only dead ends on Dlvl 9.

## Evidence
- dlvl5-keys (turn 638, depth 6): "On Dlvl 6 I found no way on after about 600 turns: the fountain room, its two dead-end corridors and the stairs room all look sealed. I searched roughly 500 times in total and found only one hidden door, whose corridor then dead-ends."
- dlvl9-pad (turn 59, depth 9): "Stuck on Dlvl 9: both corridors I found end in dead ends and the only way forward is surely Search"

## Fix proposal
None: NetHack's Level generation. How the HUD shows corridors and teaches Search is issues 07, 08 and 10. Seed 4201
gives these Levels to dlvl5-keys and dlvl9-pad every run; consider whether the scenarios should keep them.
