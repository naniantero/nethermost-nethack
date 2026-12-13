# 109 — On the phone the status panel "folds away on its own"

Status: needs-triage
Category: clunky
Size: low
Seen in: 20261213-175338

## What players met
The phone player's Dlvl / Turn / Gold / Armor panel folded to the Dlvl tile somewhere between turns 20 and 24, and she
read it as folding by itself. The code folds it only on a tap: `LevelInfo._GuiInput` folds or unfolds on any press and
release inside the panel (developer's choice 2026-12-13), and `Main.ToggleLevelInfo` saves the choice. So one of her
taps most likely landed on the panel. Nothing told her that a tap there folds it: the chevron is small, the "Click:
fold or unfold" line is a tooltip (no hover on touch), and her text screen gave `[level] "DLVL" "5"` with no button
and no fold state, so she couldn't see what she had done either.

## Evidence
- minetown-phone (turn 33, depth 5, clunky): "Also the turn counter and stats bar fold away on their own"
- minetown-phone final report: "the turn counter and stats bar fold away on their own"
- screenshots `20261213-175338/minetown-phone/screens/003.png` (turn 20: all four tiles), `004.png` (turn 24: only "DLVL 5" and the right chevron), `005.png`, `006.png` (still folded)
- text screen at turn 33: `[level] "DLVL"  "5"` (no TURN, GOLD, ARMOR)

## Fix proposal
- `game/Testers/HudWalker.cs`: list the panel as a tappable item with its state ("#n Dlvl panel: tap to fold" /
  "folded: tap to unfold"), so a tester sees a fold she caused. Case in `AgentViewTest`.
- Developer's choice, touch only: fold only from the chevron's end of the panel (a finger-sized target), so a tap
  near the top-left corner can't fold it by mistake. Keys and pad unchanged.
