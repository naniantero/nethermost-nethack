# 55 — A long tap-travel walked onto a land mine

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558

## What players met
On Mines Dlvl 6 the phone player tapped far across unexplored cave. The travel went on and hit a land mine: HP 18 → 3.
The low-HP card came at once, and an unknown potion (healing) saved them. They said it wasn't really the game's fault.

## Evidence
- minetown-phone (turn 66, depth 6, odd): "One long tap-to-walk across a cave level dropped me from 18 to 3 HP via a land mine; the walk just went on with no warning. Not the game's fault really, but auto-travel across unexplored ground feels dangerous. The low-HP tip did pop up right away, which was helpful."; text screen HP 3/18.
- minetown-phone (turn 69, depth 6, good): "Quaffing the unknown cloudy potion healed me from 3 to full, lucky."

## Fix proposal
None: an unseen trap is NetHack's, and travel is the Core's own (`_`, ADR 0003). The low-HP card's timing worked
(issue 26's fix).
