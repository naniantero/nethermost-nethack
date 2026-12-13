# 110 — The turn counter sometimes doesn't move after a step

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261213-175338

## What players met
The keyboard veteran (a Samurai) found that the Turn tile sometimes didn't advance after a move, so she couldn't tell
whether an action had used time.

A Samurai starts with intrinsic speed (Fast), and NetHack's turn counter (`moves`, the status line's T:) counts game
turns, not actions: a Fast hero gets extra moves in some turns, and those moves leave the counter where it was. The
Turn tile shows the Core's `time` status field as it comes (`game/Scripts/LevelInfo.cs` `Apply`). No screenshot or note
pins a case where the counter lagged behind a turn that had passed.

## Evidence
- dlvl5-keys final report: "The turn counter sometimes lags or does not advance after moves, so it is hard to tell whether an action used time."
- `testers/scenarios.json`: dlvl5-keys is `role:Samurai`

## Fix proposal
None for the rule (ADR 0003). If a later note shows the tile behind the terminal's T: after a turn has passed, check
that a Snapshot after each move carries the `time` field (`StatusLine.Field(s, "time")`).
