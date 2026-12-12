# 15 — A counted search is interrupted by "You are in full health."

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-141213

## What players met
The veteran's `20s` searches stopped early with "You are in full health."

## Evidence
- dlvl5-keys (turn 638, depth 6): "Search is interrupted by \"You are in full health.\" messages."

## Fix proposal
None: the Core's own interruption when HP refills during a counted search/rest (ADR 0003).
