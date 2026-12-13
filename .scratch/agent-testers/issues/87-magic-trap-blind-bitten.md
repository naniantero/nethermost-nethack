# 87 — A magic trap blinded and deafened the newcomer, and unseen biters took her to 3 HP

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-231038, 20261213-175338

## What players met
On Dlvl 2 the pad newcomer stepped on a trap that flashed and roared: Blind and Deaf icons, then "It bites!" from things
she couldn't see, 18 → 3 HP in two moves. A prayer saved her. The flash, the roar and the summoned monsters are a magic
trap's (trap.c `domagictrap`); the tally has a magic trap on that Level from turn 144. "It bites!" for an unseen
attacker is NetHack's wording.

## Evidence
- dlvl1-pad (turn 138, depth 2, good): "I got from 18 to 3 HP in two moves while blind from a flash trap with unseen biters: no warning, and I did not know what was hitting me (\"It bites!\")." Text screen: Blind and Deaf icons, "You feel something move nearby." ×3.
- `dlvl1-pad/tally.json`: magic trap, firstDepth 2, firstTurn 144.
- screenshots `20261212-231038/dlvl1-pad/screens/011.png` (turn 135, HP 3/18), `013.png` (turn 149, "It bites!" "You can see again.")

## Fix proposal
None for the rules (ADR 0003). The HUD's parts: the unseen attacker's marker (issue 80), Pray from the low-HP card
(issue 82), the magic trap's model (issue 59).

## Comments

2026-12-13, run 20261213-175338: the Dlvl 9 newcomer, blind on Dlvl 11, again read "It bites!" as no hint of what hit
her. No magic trap this time (a raven blinds with its bite). NetHack's wording; the HUD's "something unseen" markers
showed where (her text screen: "something unseen 1 N · something unseen 1 W"). The death is filed under issue 86.
- dlvl9-pad (turn 321, depth 11, clunky): "\"It bites!\" with blindness gave no hint what was hitting me."
