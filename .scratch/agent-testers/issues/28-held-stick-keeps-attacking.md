# 28 — A held stick keeps attacking while the Hero is being hurt

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-181310

## What players met
On Dlvl 10 the pad newcomer held the stick toward a quasit. The held stick repeats the step (`Main.PadStep`: one
`DirKey` every `PadInput.RepeatSeconds`, about 0.18 s, after the first 0.36 s). A step into a monster is an attack, so
the hold kept attacking turn after turn while the quasit hit back. HP went from 34 to 13 in one push. Nothing stopped
the repeat. Five turns later a poisoned sting killed them (issue 32).

The agent can't let go mid-hold (its `press` tool returns after the hold), so a human would likely have stopped
sooner. Still, at about five turns a second, a human's reaction to the HP bar costs several turns.

## Evidence
- dlvl9-pad (turn 266, depth 10, clunky): "Holding the stick toward a monster keeps attacking for many turns; I dropped from 34 to 13 HP in one push before I could react. No warning about low HP or interruption."; expected: "Hold-to-move should stop when I get hurt or a monster is next to me." The message log holds six quasit attack lines.
- dlvl9-pad final report: "holding the stick toward a monster keeps attacking and cost about 20 HP with no interruption."
- screenshot `20261212-181310/dlvl9-pad/screens/011.png` (turn 268, Dlvl 10: the quasit beside the Hero, "The quasit hits! / hits again! / bites! / hits!")

## Fix proposal
`game/Scripts/Main.cs` `PadStep`: keep the Hero's HP from the Snapshot of each held step. When a newer Snapshot shows
lower HP while the stick is still held, set `_ranUntilCentre = true` (the flag the RT run already uses), so the stick
must come back to the centre before it steps or attacks again. The first push always acts, and the keys are unchanged.
Trade-off: a pad player who wants to keep swinging pushes again after each hit taken. A milder version stops the hold
only under half HP. Developer's choice. Case in `PadTest`: a held stick into a hostile that hits stops after that
Snapshot.

## Comments

2026-12-12: developer's choice 2a (any HP loss). `Main.ApplySnapshot`: a Snapshot with lower HP while the stick is held
sets `_ranUntilCentre` (the RT run's flag), so the stick must come back to the centre before it steps or attacks again.
`PadTest` (`HeldIntoAFight`, wizard-mode ^G orc-captain) checks no turn passes after the hurt Snapshot during a 3 s hold.
