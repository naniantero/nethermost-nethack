# 53 — Long fights full of misses on Dlvl 9, and no word about weapon skill

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558

## What players met
The pad newcomer (a Valkyrie set on Dlvl 9 at XL 1) took 10+ swings to kill a rock mole, a gecko or an imp, with many
"You miss". They read in the Character view that they were unskilled with the long sword and wanted a hint.

To-hit at low XL against Dlvl 9 monsters is NetHack's. The "unskilled" reading is unconfirmed: a Valkyrie starts at
Basic in long sword (u_init.c, from her starting kit), and the Character view shows the Core's Ctrl-X line ("You have
basic skill with long sword" / "You are unskilled in …", insight.c). No screenshot of the Character view.

## Evidence
- dlvl9-pad (turn 191, depth 9, odd): "Fights feel very long: killing a rock mole, a gecko and an imp took 10+ swings each, lots of \"You miss\". ... Character screen said I was unskilled with the long sword I started wielding, and nothing told me to switch weapons."; expected: "A hint when I wield something I'm unskilled with". Text screen log: "You miss the gecko." ×2, "You kill the gecko!"
- dlvl9-pad final report: "I only found out I was unskilled with the starting long sword by reading the Character screen, and nothing hinted at it. Fights were long and full of misses."
- screenshot `20261212-193558/dlvl9-pad/screens/014.png` (turn 143: "You miss the golden naga hatchling." ×2)

## Fix proposal
None for the rules (ADR 0003). If a replay shows the Ctrl-X line really says unskilled, check the scenario setup
(`AgentRunner.Setup`'s wished +3 long sword). A newcomer card about weapon skill (`NewcomerHints`, from the Core's
Ctrl-X line) would be a product choice; the `enhance` card already covers raising a skill.
