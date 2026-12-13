# 99 — The veteran felt the hint cards and the stairs' Here panel interrupt

Status: needs-triage
Category: bug (unconfirmed; taste until 2026-12-13)
Size: low
Seen in: 20261213-140731, 20261213-175338

## What players met
The keyboard veteran wrote that hint cards "pop up and block input until dismissed" and that a stairs popup comes on
every staircase. The cards don't take game keys: only the "Hints are off" note does (`HintView._Input`). Space closes a
card (issue 31), and "No more hints" turns them off. `setup.log` shows three cards, each gone 4–8 s after it came
("start", "monster", "stairs"). The stairs "popup" is the Here panel ("Staircase up to level 7", Go up [<], Other…),
which shows on any Tile with something on it and takes no key from the game
(`dlvl5-keys/screens/003.png`, `012.png`). Which input a card blocked isn't on record.

## Evidence
- dlvl5-keys verdict (turn 326, good): "Gripes: ... hints popups interrupt, stair popup appears on every staircase. Would keep playing."
- dlvl5-keys final report: "Tutorial tips pop up and block input until dismissed. A stairs popup appears on every staircase."
- `dlvl5-keys/setup.log`: "hint: start" 14:08:07, gone 14:08:15; "hint: monster" 14:08:44, gone 14:08:48; "hint: stairs" 14:14:09, gone 14:14:13
- screenshots `20261213-140731/dlvl5-keys/screens/003.png`, `012.png` (the Here panel on the stairs)

## Fix proposal
None proposed. The cards and the Here panel cost a veteran no keypress as built (principle 2). Whether the Here panel
should start folded on stairs for keys (the phone already folds it) is a look-and-feel choice. If a card turns out to
swallow a click on the map (its panel stops the mouse), that would be a bug: check with a click on the ground under a
card in `HintsTest`.

## Decision (2026-12-13)
Developer: change it. The Here panel starts folded on stairs for keys too, as on the phone. Also add the `HintsTest`
check that a click on the ground under a card reaches the map; if it doesn't, fix that as a bug.

## Comments

2026-12-13: Done. `HerePanel.Apply`: on a desktop the panel starts folded on stairs and ladders (`HereActions.OnStairs`),
the pointing hand and the up chevron on it; a click or Tab opens it; a pad still opens it on every Tile. design-system.md
names it. `HintsTest`: a click on the ground beside a hint card walks the Hero (it does: no bug). Checks in
`HudLayoutTest`, `HereActionsTests`.

2026-12-13, run 20261213-175338: returned, and sharper: two testers, on two devices, wrote that a card swallowed an
input. If true, that is a bug (an input that does nothing), not taste. The code doesn't show how: `Main.MapTakesPad`
keeps the stick on the map while a card is up (only the Off note takes it), and the only inputs a card takes are Ⓐ /
Ⓧ on a pad (`Main.PadButton`: Got it, the Action or No more hints) and Space on keys while the Core asks nothing
(`Main` line ~962). No screenshot or text screen shows the card at that moment.
- dlvl1-pad (turn 32, depth 3, clunky): "Also the first hint blocked stick moves until dismissed." `setup.log`: "hint: start" 17:54:11 (never logged gone), "hint: door" 17:54:25, gone 17:54:35.
- soko-keys (turn 78, depth 6, odd): "Also several tip popups swallowed a keypress without spending a turn." Final report: "Tip popups swallow a keypress without spending a turn (clunky)." `setup.log`: "boulder" 17:56:58–17:57:20, "monster" 17:59:29–17:59:30.

Next: two `HintsTest` cases with a card up: a stick push (pad) and `l` (keys) each move the Hero and spend a turn. If
both pass, this stays taste (the testers' Ⓐ / Space went to Got it, as designed) and the tester text screen should say
what Ⓐ / Space do while a card is up (`game/Testers/HudWalker.cs`: the card's buttons with their keys). If one fails,
fix it in `Main.cs` as a bug.
