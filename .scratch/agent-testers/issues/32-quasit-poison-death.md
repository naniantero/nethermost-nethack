# 32 — Dlvl 10: missed swings and an instadeath from a quasit's poison

Status: done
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

## Comments

2026-12-12: life saving almost surely fired at turn 266–267, during the held stick (issue 28). NetHack's `savelife`
(end.c) sets HP to max (38) and makes the Hero helpless for the turn, so the quasit's free hits to 27/38 by turn 268 fit,
with max HP unchanged. Its lines ("But wait... Your medallion begins to glow! You feel much better! The medallion
crumbles to dust!") went to the log, which keeps six lines; at three quasit lines a turn they were gone before the turn-268
screenshot. Nothing in our code drops them, and `HeroDie` only comes from `really_done`, after life saving. The second,
real death (the poison's deadly roll) is NetHack's. Since issue 28's fix the stick stops at the first hurt, so the lines
come at a still moment. Whether life saving gets a moment of its own on the HUD is the developer's call; left open.

2026-12-12: developer's choice 2b: life saving's lines (Core `ImportantLines`, end.c `savelife`) are gold in the log, held 20 s, never faded as earlier, and the last to leave a full log. `HudLayoutTest` checks them through six fight Snapshots.
