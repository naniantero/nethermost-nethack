# 52 — Runs and travel stop at closed doors ("That door is closed."), items and statues

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-193558, 20261212-231038

## What players met
The veteran missed the terminal's autoopen: running or travelling into a closed door said "That door is closed." and
they pressed `o` + direction, on many doors of Dlvl 6. The pad newcomer met the same with the RT run, and their runs
stopped at every item or statue. Both are NetHack's run rules. hack.c `test_move` auto-opens a door only when
`!context.run` (a plain step); a run, rush or travel says "That door is closed.". `lookaround` and stepping onto
objects stop a run. A plain step into a closed door does auto-open (`autoopen` is on by default; `game/nethackrc`
doesn't change it). It may also say "The door resists!" (lock.c, a `rnl` roll).

## Evidence
- dlvl5-keys (turn 307, depth 6, clunky): "Walking/running into a closed door says \"That door is closed.\" and I have to press o + direction. The terminal game opens it automatically (autoopen). Costs 2 extra keys on every door on this level, which has many."; expected: "Moving into a closed door opens it." Text screen log: "That door is closed." "The door opens."
- dlvl5-keys verdict (turn 583): "Drawbacks: no autoopen"
- dlvl9-pad final report: "Runs stop at every item or statue." Verdict (turn 592): "runs stopping at every item or statue"
- dlvl9-pad screenshot `20261212-193558/dlvl9-pad/screens/032.png` ("The door resists!" then "The door opens.")

## Fix proposal
None: NetHack's rules (ADR 0003). The HUD's part: the pad has no Open and its door card doesn't say a run stops (issue
42); a tap on a door beside the Hero asks a direction (issue 39). Worth a check: a keys case that `l` into a closed door
gives "The door opens." or "The door resists!", never "That door is closed.", to confirm the veteran's walks were runs.

## Comments

2026-12-12, run 20261212-231038: the pad newcomer's RT runs stopped beside the pet. hack.c `lookaround` stops a run when a
visible monster stands in the way it runs (`infront && !context.travel`), a pet too. NetHack's rule.
- dlvl1-pad (turn 175, depth 3, good): "Clunky: ... runs stop for the pet constantly."
- dlvl1-pad final report: "Runs keep stopping next to the pet."
