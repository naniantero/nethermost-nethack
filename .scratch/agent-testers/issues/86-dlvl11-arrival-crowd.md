# 86 — A crowd of hostiles at the Dlvl 11 stairs

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-231038, 20261213-140731, 20261213-175338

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

## Comments

2026-12-13, run 20261213-140731: Dlvl 11 again a crowd, this time a swarm. A trap door dropped the newcomer into a
room of about fourteen creatures (the Map's red dots), small winged ones the screenshot shows round the Hero. She went
blind ("It stings!", "Its sting was poisoned!"), got to 5 HP, and escaped by zapping an unknown wand. It was a wand of
wishing: she wished for a wand of digging and dug down to Dlvl 12, which met the goal. She wanted a clearer warning
that she was in a swarm. Level generation, the trap door and the stings are NetHack's.
- dlvl9-pad (turn 259, depth 12, good): "Blind plus a bee swarm was scary ... I wanted a clearer 'you are in a swarm' warning"
- screenshots `20261213-140731/dlvl9-pad/screens/019.png` (turn 247, "A trap door opens up under you!", the creatures in the room), `020.png` (the Map of Dlvl 11: 14 red dots), `021.png` (turn 257, the Blind icon, HP 27/54, the wish keyboard)
- `dlvl9-pad/end.json` lastMessages: "Its sting was poisoned!" "It stings!" "It bites!" … "You dig a hole through the floor." "You fall through..."

2026-12-13, run 20261213-175338: the third run where seed 4205's Dlvl 11 ends the newcomer's game, and the first death.
She came down the stairs at turn 297 (XL 3, HP 42) into the lava room of about 14 creatures; the Map cursor named a
floating eye, a mountain nymph, a bugbear, an orc mummy and a yellow light. At turn 321, blind, beside the up stairs,
a giant spider and a raven took her from 6/50 to death ("It bites!"; a raven's bite blinds). She had no potion left,
and Pray was out of her reach: the Here panel's More… did nothing (issue 102). The crowd, the blinding and "It bites!"
for an unseen attacker are NetHack's (issue 87 has the wording); the HUD drew the attackers as "something unseen"
(issue 80's fix).
- dlvl9-pad (turn 297, depth 11, good): "Dlvl 11 arrival: the map screen shows a huge lava room with ~14 red monster dots, and cursor names (floating eye, mountain nymph, bugbear, orc mummy, yellow light) let me judge risk before walking in."
- dlvl9-pad (turn 321, depth 11, clunky): "Died on Dlvl 11 to a giant spider and raven while blind, turn 321. I saw it coming in the HP bar but could not recover: no potions left, no findable pray. \"It bites!\" with blindness gave no hint what was hitting me."
- `dlvl9-pad/end.json`: outcome died, depth 11, turn 321; lastMessages "It bites!" ×4, "You drop 14 gold pieces.", "You die..."
- screenshots `20261213-175338/dlvl9-pad/screens/014.png` (turn 297, the arrival), `015.png` (the Map: the lava room and its red dots), `016.png` (turn 320, HP 6/50, the Blind icon)

Three runs in a row, seed 4205's Dlvl 11 has met the Dlvl 9 newcomer with a crowd: she stopped there once, escaped once
only by a lucky wand of wishing, and died there now. Whether the scenario's goal (descend 3) should keep it is a
scenario choice (`testers/scenarios.json`).
