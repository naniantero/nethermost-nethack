# 12 — After "No more hints", the "Hints are off" note costs an extra Esc

Status: resolved
Category: clunky
Size: low
Seen in: 20261212-141213

## What players met
Both veterans turned the hints off at turn 1. A second box, "Hints are off", came up; the Items view then needed
two Esc presses to close (the first one closed the note, which stayed up over the view).

## Evidence
- dlvl5-keys (turn 1, depth 5): "After dismissing the hints popup, the first Esc did nothing to the open inventory screen; it took a second Esc to get back to the map."
- soko-keys (turn 1, depth 7): "After dismissing the hint with \"No more hints\", a second \"Hints are off\" box appeared and then Esc needed two presses to close the inventory."; expected: "One press to dismiss"; screenshot `20261212-141213/soko-keys/screens/001.png`

## Fix proposal
`game/Scripts/HintView.cs` `_Input`: the Off note closes only on Enter, Space or Esc and takes the event; other keys
(`i`) act on the game behind it, so the Items view opens under the note and the next Esc goes to the note. Close the
note on any key press and let that key go on (handle only Enter/Space/Esc as now). The note itself is the GLOSSARY's
"small modal", so it stays; the extra press goes (principle 2).

## Comments

2026-12-12: `HintView._Input`: any key press closes the Off note; Enter, Space and Esc are taken, any other key goes
on to the game. Case in `HintsTest` (i closes the note and opens Items, one Esc closes Items).
