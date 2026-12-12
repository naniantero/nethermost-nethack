# 14 — Levels whose way on is hidden

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-141213, 20261212-172124, 20261212-193558

## What players met
Two testers stopped on a Level whose way on is behind hidden doors or corridors: the veteran searched about 500
times on Dlvl 6 and found one hidden door whose corridor dead-ended; the newcomer found only dead ends on Dlvl 9.

## Evidence
- dlvl5-keys (turn 638, depth 6): "On Dlvl 6 I found no way on after about 600 turns: the fountain room, its two dead-end corridors and the stairs room all look sealed. I searched roughly 500 times in total and found only one hidden door, whose corridor then dead-ends."
- dlvl9-pad (turn 59, depth 9): "Stuck on Dlvl 9: both corridors I found end in dead ends and the only way forward is surely Search"

## Fix proposal
None: NetHack's Level generation. How the HUD shows corridors and teaches Search is issues 07, 08 and 10. Seed 4201
gives these Levels to dlvl5-keys and dlvl9-pad every run; consider whether the scenarios should keep them.

## Comments

2026-12-12, run 20261212-172124: same Level, same stop. dlvl9-pad stopped at turn 49 on Dlvl 9.
- dlvl9-pad (turn 49, depth 9, clunky): "Stuck at turn 49 on DL9: start room only leads to two dead-end corridors, about 12 searches found nothing. No way to see where the stairs down are."; screenshot `20261212-172124/dlvl9-pad/screens/007.png` (Map tab: the start room and its two dead-end corridors).
Two runs in a row ended here in under 60 turns, so the scenario tests this one Level's hidden way on, not the pad HUD
at depth. A seed with an open way down would test more of the HUD (a scenario change: its own reviewed commit, per
`testers/README.md`).

2026-12-12, run 20261212-193558: met again, but not a stop. The veteran got through Dlvl 6 and 7 (the Oracle's Level)
and reached Dlvl 8 at turn 583; the slow part was hidden ways on.
- dlvl5-keys final report: "Dlvl 6 and 7 were slow to explore: doors everywhere, hidden passages, and Dlvl 7 (a
  room-and-corridor Oracle level) had a hidden corridor."
- Map screenshots `20261212-193558/dlvl5-keys/screens/010.png` (Dlvl 6), `025.png`, `029.png` (Dlvl 7).
NetHack's Level generation (ADR 0003). The dlvl9-pad scenario (seed 4205) didn't meet it this run.
