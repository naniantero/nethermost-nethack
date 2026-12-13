# 05 — Shift+direction moved one step (likely the tester tool)

Status: needs-triage
Category: bug
Size: low
Seen in: 20261212-141213, 20261213-140731

## What players met
The veteran's Shift+direction moved one step instead of running, so they used counts (`20l`) instead.

## Evidence
- dlvl5-keys (turn 19, depth 5): "Also Shift+direction runs only one step, so I used counts (20l) instead."
- dlvl5-keys (turn 638, depth 6): "Shift+direction runs only one step. Counts like \"20l\" work."

## Fix proposal
Likely the tester tool, not the game. `dotnet/NetHack3D.Core/Testers/AgentKeys.cs` `Parse("shift+l")` keeps
`Char = 'l'` with `Shift = true`; `AgentPort.Key` sends that as the event's unicode, and
`dotnet/NetHack3D.Core/KeyMap.cs` `Command` returns the unicode `'l'` (one step). A real keyboard types `'L'`.
In `AgentKeys.Parse`, upper-case a letter when `shift` is set. If the tester typed `L` itself, the stop is NetHack's
run rule instead: rerun after the fix to tell which.

## Comments

2026-12-12: `AgentKeys.Parse` upper-cases a letter under Shift (not under Ctrl), so `shift+l` types `L` as a
keyboard does. The next dlvl5-keys run tells whether a remaining one-step stop is NetHack's own run rule.

2026-12-12: checked by test instead of a rerun (developer's choice 3b). `AgentViewTest` (seed 2): the port's
`press shift+h` runs the Hero six Tiles. On seed 1 the same rush stops after one Tile because a creature steps in
front (hack.c `lookaround`), and a direct `L` does the same: a one-step stop is NetHack's rule, not the key path.

2026-12-13, run 20261213-140731 (at `16531d1`, dirty): returned. The veteran again found Shift-runs stopping after one
step, now "in dark rooms and corridors". There's no diary note, only the final report, and no screenshot of it. Shift+
direction is NetHack's rush. In a corridor it stops where the corridor bends or forks. In a dark room, `lookaround`
stops it beside anything of interest (the pet Hachi followed her all run: "You swap places with Hachi"). So a one-step
stop may again be the rule.
- dlvl5-keys final report: "Shift-run stops after one step in dark rooms and corridors."

Next: extend `AgentViewTest` (seed 2) with the port's `press shift+l` in an unlit room with no creature in view, and in a
straight corridor. If both run on, close this as NetHack's rule. If either stops after one step, follow the key path
(`AgentKeys.Parse` → `AgentPort.Key` → `KeyMap.Command`) with the Snapshot's turn count.
