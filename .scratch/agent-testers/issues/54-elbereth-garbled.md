# 54 — A dust Elbereth came out garbled, with no warning

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558

## What players met
On Dlvl 10 the pad newcomer engraved Elbereth in the dust against a yeti. It read "elberjth", which they learned only
by reading the floor, and the yeti hurt them meanwhile. They re-engraved with a wand.

## Evidence
- dlvl9-pad (turn 417, depth 10, clunky): "My first dust engraving came out garbled (\"elberjth\") and I only found out by reading the floor afterwards, losing about 8 HP to a yeti. I had to redo the whole word with the wand."; expected: "a warning when the engraving didn't come out right." Text screen log: "Gravel flies up from the floor." "The yeti turns to flee." HP 16/42.

## Fix proposal
None: NetHack can jumble a dust engraving's letters and doesn't say so (engrave.c); that silence is the rule (ADR
0003). The slow typing behind the second try is ours: issue 43.
