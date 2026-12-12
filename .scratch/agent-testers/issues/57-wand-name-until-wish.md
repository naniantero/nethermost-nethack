# 57 — An unknown wand kept its looks name when zapped, until the wish

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558

## What players met
The pad newcomer zapped an unknown wand; it gave a wish prompt and was named only by its looks until then.

## Evidence
- dlvl9-pad (turn 339, depth 9, good): "Also the zap didn't say what the wand was, it's just \"iron wand\"." Text screen log: "l - a tin wand."
- dlvl9-pad final report: "The unknown wand was named \"iron wand\" even after zapping it, until the wish prompt."
- screenshot `20261212-193558/dlvl9-pad/screens/024.png` ("For what do you wish?")

## Fix proposal
None: NetHack identifies a wand of wishing after its wish is made (zap.c `zapnodir`, `known` then `makeknown`), and the
Items view shows the Core's name (principle 4). The notes name the wand "tin" and "iron" in turn; the log says tin.
