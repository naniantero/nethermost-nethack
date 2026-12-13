# 94 — On the pad, the Hero's own commands fire an entry the player didn't mean

Status: done
Category: clunky
Size: medium
Seen in: 20261213-140731

## What players met
Both Deck newcomers fired an entry of their own Tile's commands that they didn't want:
- Dlvl 1: Ⓐ in the Here panel's list "closed the menu and tried a locked door instead". On the pad, Ⓐ opens Other…
  (`Main.OpenHereOther` → `HerePanel.OpenOther`), which gives the focus to its first row (`GrabFocus` on row 0), and
  a second Ⓐ presses it (`HerePanel.PressFocused`). The Hero's commands come from `TileCommands.ForTile`, which puts
  the doors' "Open"/"Close" (`DoorsBeside`) before Pick up. Beside a closed door, Ⓐ Ⓐ opens the door, and on a
  locked one NetHack says "This door is locked.". The Dlvl 9 Map tip shows the order: "You · Open · Pick up". Not on
  record: which entry was focused at her press (no screenshot, and it was early in the run).
- Dlvl 9: in the Ⓐ ring on her Tile "the selection moves oddly", and she picked Look here by accident. Her final report
  says she never picked anything up through the pick-up menu with the pad. No screenshot of either.

The Here panel itself works: its Ⓧ Primary is Pick up on a pile (`dlvl9-pad/screens/003.png`).

## Evidence
- dlvl1-pad (turn 67, depth 2, good): "Early on the A button in the item menu closed the menu and tried a locked door instead, which confused me."
- dlvl1-pad final report: "Pressing Ⓐ in the item/here menu closed it and tried a locked door, which confused me."
- dlvl9-pad (turn 72, depth 9, good): "the A ring menu on my tile is hard to read (selection moves oddly), I picked Look here by accident."
- dlvl9-pad final report: "The pick-up menu was unclear to operate with the pad, and I never picked anything up through it."
- screenshots `20261213-140731/dlvl9-pad/screens/005.png` (Map tip on the Hero: "Open · Pick up", Open first), `003.png` (Here panel: Ⓧ Pick up, Ⓐ Other…)

## Fix proposal
- `dotnet/NetHack3D.Core/TileCommands.cs` `ForTile`, the Hero's own Tile: when things lie on the Tile, put Pick up
  before the doors' Open/Close, and name a door entry by its side ("Open door W"), so a door entry is never read as the
  box or pile underfoot. Cases in `TileCommandsTests`.
- `game/Scripts/HerePanel.cs` `OpenOther`: keep the first row focused, as now (a veteran's Ⓐ Ⓐ still runs it), but
  check that the pad's focused row is drawn as clearly as the keys' cursor (`_cursor`). If it isn't, draw that cursor
  on it, so the pad shows what a second Ⓐ will do.
- The ring's aim and the pick-up menu on the pad: unconfirmed. Next run, the newcomer persona could take a screenshot
  with such a note. No code change until a screenshot shows it.

## Comments

2026-12-13: done. On the Hero's own Tile, Pick up comes before the doors when things lie there, and a door entry names its side ("Open door W", "Close door N"; several doors: "Open door", the Core's ring asks which). Cases in `TileCommandsTests`. `HerePanel.OpenOther`: the pad's focused row already draws the same gold `CursorFrame` as the keys' cursor (`HudButton.Make` sets it as the focus style), so no change. The ring's aim and the pick-up menu on the pad: no change until a screenshot shows them.
