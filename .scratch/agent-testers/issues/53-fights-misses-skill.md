# 53 — Long fights full of misses on Dlvl 9, and no word about weapon skill

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558, 20261212-231038, 20261213-140731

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

## Comments

2026-12-12, run 20261212-231038 (seed 4205, the kit worn: `setup.log` "worn: a long sword (weapon)"): the newcomer missed a
rock mole about 15 times at XL 1 and lost half her HP. NetHack's to-hit. Her belief that she fought bare-handed is issue 79.
- dlvl9-pad (turn 27, depth 9, confused): "Missed the rock mole about 15 times in a row with my spear. No hint why (weapon
  skill? bad luck?). Felt unfair and I lost half my HP."; expected: "Some hint about to-hit, or what weapon I'm holding."
- screenshot `20261212-231038/dlvl9-pad/screens/004.png` (turn 19: "You miss the rock mole." ×5, "Miss", HP 12/16)

2026-12-13, run 20261213-140731: the second run (after 20261212-193558) where the Dlvl 9 newcomer reads "unskilled" for
the long sword.
This time she knew she wielded it (issue 79's WIELDED word). The HUD adds no skill words of its own (no "unskilled" in
`game/` or `dotnet/`), so the word came from the Core, through the Character view or Enhance. Worth the check above:
replay seed 4205 and read `#enhance` after `AgentRunner.Setup`. A Valkyrie should start at Basic in long sword.
- dlvl9-pad final report: "The long sword shows as unskilled and I missed a lot." Verdict (turn 259): "the long sword unskilled was a surprise."
- dlvl9-pad (turn 72, depth 9, good): "Imp fight took many presses with no feedback on how hurt it is." (NetHack shows no monster health; issue 95 has the naming part.)
