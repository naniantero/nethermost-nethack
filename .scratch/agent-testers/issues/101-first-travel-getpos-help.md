# 101 — The first travel of a game shows NetHack's getpos help before the cursor

Status: needs-triage
Category: clunky
Size: low
Seen in: (found while fixing issue 02, 2026-12-13), 20261213-175338

## What happens
The first travel (`_`) of a game opens NetHack's getpos help menu (the key list of `getpos_help`, getpos.c) before the
cursor shows. `HubTest` dismisses it by hand before its Map-over-getpos checks (issue 02 case). Later travels go straight
to the cursor. A newcomer's first travel would meet a wall of NetHack key text that our HUD doesn't use.

## Next
Find what opens it on the first travel only (an option such as `cmdassist`/`verbose`, or the port answering `?`), and
whether the HUD should skip it. Fix as a bug if the port triggers it; else a product call.

## Comments

2026-12-13: not only travel: wizard ^T's first getpos shows it too (`AgentViewTest`, issue 05 case), so it is the
game's first getpos of any kind.

2026-12-13, run 20261213-175338: the first tester to meet it. The keyboard veteran's first `_` opened it, and she
needed Esc to get to the cursor. No screenshot of the help itself; her end state shows the travel prompt's own lines
("Where do you want to travel to?", "(For instructions type a '?')").
- dlvl5-keys final report: "The first `_` travel press pops a farlook tip dialog that has to be dismissed with Esc."
- `20261213-175338/dlvl5-keys/end.json` lastMessages: "Where do you want to travel to?" "(For instructions type a '?')" "staircase down" "You descend the stairs."
