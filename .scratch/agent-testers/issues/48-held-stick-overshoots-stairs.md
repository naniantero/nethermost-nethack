# 48 — A held stick walks past the stairs

Status: needs-triage
Category: clunky
Size: low
Seen in: 20261212-193558

## What players met
The Dlvl 1 newcomer held the stick toward the stairs and walked past them. A held stick repeats a step every 0.18 s
(`Main.PadStep`), and nothing stops it on a stairs Tile. The agent can't let go mid-hold (its `press` tool returns
after the hold), so a human would overshoot less. Still, at five steps a second, a stop is easy to miss.

## Evidence
- dlvl1-pad final report: "A held stick overshoots, so I couldn't stop on the stairs."
- dlvl1-pad (turn 60, depth 3, good): "held stick overshoots"

## Fix proposal
`game/Scripts/Main.cs` `ApplySnapshot`: while the stick is held (`_padNext != 0`), a Snapshot that puts the Hero on
a new Tile with stairs (the Here panel's Go down / Go up) sets `_ranUntilCentre`, as a hurt does (issue 28), so the
stick must come back to the centre before it steps on. The first push always acts. A case in `PadTest` (a held stick
toward stairs stops on them).
