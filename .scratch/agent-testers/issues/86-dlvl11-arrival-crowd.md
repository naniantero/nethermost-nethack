# 86 — A crowd of hostiles at the Dlvl 11 stairs

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-231038

## What players met
The pad newcomer (XL 5 by then) went down to Dlvl 11 into a dark room with about a dozen hostiles: Grey-elves with bows,
a human mummy, a wraith. Arrows and a dagger hit at once, about 20 HP each arrival. Going back up was safe each time;
they stopped rather than die, one Level short of the goal. Level and monster generation are NetHack's.

## Evidence
- dlvl9-pad (turn 555, depth 10, odd): "Arrived on Dlvl 11 at the stairs into a dark room with about a dozen hostile things (Grey-elves with bows, a human mummy, a wraith). I lose 20 HP the instant I arrive and the screen gave no warning of the crowd. ... Felt like a wall, not a challenge."; expected: "Some warning, or a way to see what each creature is from afar; also a hint that going up is a safe retreat."
- dlvl9-pad verdict (turn 556): "the Dlvl 11 arrival crowd felt unfair. I stopped at Dlvl 11 alive rather than die to the elf pack".
- screenshots `20261212-231038/dlvl9-pad/screens/020.png` (turn 348, arrival), `021.png` (turn 352: "You are almost hit by the 1st elven arrow." … "You are hit by an elven dagger!")

## Fix proposal
None for the rule (ADR 0003). The HUD's part, telling the creatures apart from afar, is issue 84. A card saying the
stairs are a safe retreat would be wrong: an adjacent monster follows the Hero up. Seed 4205's Dlvl 11 may block every
run's dlvl9-pad the same way; whether the scenario keeps it is a scenario change (`testers/README.md`).
