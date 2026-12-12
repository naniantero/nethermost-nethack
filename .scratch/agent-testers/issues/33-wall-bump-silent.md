# 33 — Walking into a wall says nothing

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-181310

## What players met
The pad newcomer noticed that bumping into a wall gives no message.

## Evidence
- dlvl9-pad final report: "Bumping into walls gives no message."

## Fix proposal
None: NetHack says nothing on a wall bump unless the `mention_walls` option is on, and it is off by default.
`game/nethackrc` doesn't set it. The terminal is silent too (ADR 0003). Turning the option on would be a product
choice about the Core's options, not a rule change.
