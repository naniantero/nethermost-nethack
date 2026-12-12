# 46 — On the phone, the open Here panel covers the Hero

Status: done
Category: clunky
Size: low
Seen in: 20261212-193558

## What players met
On the phone (852×393) the open Here panel on the stairs ("Staircase up to level 5", Go up / Other…) sat over the
middle of the screen, where the Hero stands. It stayed until the player tapped its title row again, and a phone has no
Esc. `game/Scripts/HerePanel.cs` folds it on each new Tile on a phone (`Folds`), and a tap on the title row (its
small chevron) folds it again; the player didn't find that.

## Evidence
- minetown-phone final report: "Dialogs such as the stairs menu stay up until I tap elsewhere, and Esc is not available on the phone."
- screenshot `20261212-193558/minetown-phone/screens/008.png` (turn 39, the panel from y≈180 to 285 over the Hero's place)

## Fix proposal
`game/Scripts/HerePanel.cs`, while `Folds`: a tap on the map outside the open panel folds it, and the tap goes on to
the game. On a short screen (`HudTheme.Compact`) put the open panel's title and its buttons on one row, so it stays
under the Hero (who stands near half height). Principle 1. Update `docs/design-system.md` (Here panel, phone).

## Comments

2026-12-12: Fixed: while `Folds`, a press outside the open Here panel folds it and goes on to the game. The one-row compact layout is not done: the tester ran a desktop window at phone size, so `WindowFit.Mobile` was false and the panel never folded (nor did the camera use the phone's 0.42 distance). `WindowFit.MobileForTests` now makes the phone tester play as a phone; judge the layout again on the next run.
