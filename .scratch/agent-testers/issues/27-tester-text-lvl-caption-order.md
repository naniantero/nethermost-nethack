# 27 — Tester text screen: the diamond's "Lvl" reads after its number

Status: resolved
Category: bug
Size: low
Seen in: 20261212-181310

## What players met
The keyboard veteran read the vitals as text and wrote that "Lvl" has no number next to it. On screen the diamond
reads "Lvl" over "1" (issue 11's labels shipped). The text view lists `"diamond 1"  "Lvl"`, with the number first and
the caption after it as a label of its own, so the caption looks like an empty field. This is the tester tool, not
the game, but it misleads every tester who reads the vitals.

## Evidence
- soko-keys (turn 2, depth 7, odd): "the vitals show no HP/Pw numbers on one line, and \"Lvl\" has no number next to it, only a bar and a diamond."; expected: "Status line like the terminal one (HP, Pw, Lvl, AC)". The text screen: `[vitals] "red bar HP 11 / 11"  "blue bar Pw 8 / 8"  "diamond 1"  "Lvl"`.
- soko-keys final report: "Complaints: the Lvl field shows no number".
- On screen it reads right: screenshot `20261212-181310/dlvl9-pad/screens/001.png` (the diamond: "Lvl" over "1").

## Fix proposal
`game/Testers/HudWalker.cs` `Seen` turns `Vitals.LevelTextName` into `"diamond " + text`, and the caption Label comes
after it in tree order. Read the diamond as one item in the order seen, `"diamond Lvl 1"`, and skip the caption's own
Label. Or move the caption before the number in `game/Scripts/Vitals.cs`'s tree. Update the `AgentViewTest` case.
The veteran's wish for a terminal-style status row was declined in issue 11 (developer, 2026-12-12).

## Comments

2026-12-12: `HudWalker` reads the diamond as `"diamond Lvl 1"` and skips the caption's own label (named
`Vitals.LevelCaptionName`). `AgentViewTest` checks it.
