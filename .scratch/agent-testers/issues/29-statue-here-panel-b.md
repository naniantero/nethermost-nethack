# 29 — On the pad the Here panel shows on every statue, and Ⓑ doesn't put it away

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-181310

## What players met
Dlvl 9 was the Oracle's Level, full of centaur statues. Each time the pad newcomer stood on one, the Here panel came
up at the bottom centre ("Statue of a plains centaur", Ⓧ Pick up, Ⓐ Other…). They pressed Ⓑ to close it, and it
stayed. On a pad the panel never folds (`HerePanel`: "While a pad is connected it doesn't fold"). Ⓑ on the map sends
Esc to the Core (`Main.PadButton`, `case JoyButton.B: SendKey(KeyCodes.Esc)`), and Esc does nothing at the command
prompt, so the press looked dead. The tester wrote that statues can't be picked up. NetHack lets the Hero try and says
whether she can lift it, so Pick up stays: that answer is the Core's (principle 4).

## Evidence
- dlvl9-pad (turn 98, depth 9, clunky): "Standing on a statue pops up a \"Pick up / Other\" box every time and covers the bottom of the screen. Pressing B did not close it. Statues can't be picked up, so the box is useless."; expected: "No popup for things I can't pick up, or B closes it."
- dlvl9-pad final report: "a \"Pick up / Other\" popup appears on every statue and B does not close it."
- screenshot `20261212-181310/dlvl9-pad/screens/007.png` (turn 98: the panel over the bottom centre, above the vitals)

## Fix proposal
`game/Scripts/Main.cs` `PadButton`: on the map, when the Core asks nothing (`_snap.Prompt` empty) and the Here panel
is open, Ⓑ folds it to its title row instead of sending an Esc that does nothing. Use the phone's fold:
`HerePanel.SetFolded(true)`, made public as `Fold()`. `game/Scripts/HerePanel.cs`: keep a pad-folded panel folded
until the Hero stands on a new Tile (`Apply`'s `_tile` check; `PadChanged` unfolds today). Ⓐ still opens it (`OpenOther`
unfolds), and Ⓧ still runs the first action. Show the fold as Ⓑ on the title row's chevron. Update the class comment
and `docs/design-system.md`'s pad map. Principle 1: the panel hides the Level no longer than the player wants. This
costs nobody a press: Ⓑ on the map does nothing today.

## Comments

2026-12-12: pad Ⓑ on the map, the Core asking nothing, folds an open Here panel to its title row (`HerePanel.PadFold`)
until the next Tile; a new Tile opens it again on a pad. The folded row shows its up chevron; Ⓐ opens Other…, Ⓧ still
acts. No Ⓑ keycap on the title row (left out to keep the row plain; add one if testers miss the fold). `PadTest`
checks fold, stay, and reopen on a new Tile; `docs/design-system.md` has the pad rule.
