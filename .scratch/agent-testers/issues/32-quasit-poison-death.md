# 32 — Dlvl 10: missed swings and an instadeath from a quasit's poison

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-181310

## What players met
The pad newcomer (an XL 4 Valkyrie, set on Dlvl 9 by the scenario) fought a quasit on Dlvl 10. They missed it most of
the time, and a poisoned sting killed them at 17/38 HP: "The quasit's sting was poisoned! The poison was deadly...".
They found the start "brutal" and wanted warnings about dangerous monsters.

Not confirmed: `setup.log` shows the blessed amulet of life saving worn ("worn: a hexagonal amulet (amulet)"), yet the
death went through. HP rose from 13/38 (turn 266 note) to 27/38 (turn 268, screenshot 011), with max HP unchanged.
That fits the amulet having saved them in between, unnoticed. No note or message on record shows it.

## Evidence
- dlvl9-pad (turn 271, depth 10, clunky): "Died on level 10 to a quasit: poisoned sting was instakill (\"The poison was deadly\") at 17/38 HP. I never saw it coming ... Starting on level 9 as a level 1 character felt brutal"; expected: "Warning about dangerous monsters".
- dlvl9-pad final report: "I missed the quasit most of the time."
- `dlvl9-pad/end.json`: outcome died, depth 10, turn 271, cause "The poison was deadly...".
- screenshot `20261212-181310/dlvl9-pad/screens/011.png` (turn 268, HP 27/38, the quasit's hits)

## Fix proposal
None: to-hit, the quasit's poison and its 1-in-30 deadly roll are NetHack's rules (ADR 0003). The HUD's part is
issue 26 (the low-HP card came only at the death) and issue 28 (the held stick kept attacking). The one-time
`monster` hint fired early (`setup.log` 18:14:03). It names resting the cursor on a monster to see what it is.
Worth checking in a replay: whether "Your medallion begins to glow!" showed and was readable.
