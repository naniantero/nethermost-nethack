# 37 — The direction ring has no Up or Down

Status: needs-triage
Category: bug
Size: high
Seen in: 20261212-193558

## What players met
Two testers needed to aim down and couldn't. On the phone in the Mines the player applied the pick-axe to dig down;
the Core asked "In what direction do you want to dig? [hb>]", but the ring offered only the eight compass points and
Self. Tapping their own Tile picked Self and the Hero hit herself (HP 18 → 15, twice). On the Deck the newcomer zapped
an unknown wand and wanted to zap it down (a wand of digging): again only eight points and Self, and LB/RB/LT/RT and
the D-pad did nothing in the ring. The keyboard can type `<` and `>`; pad and touch can't, against principle 3 (one
input model).

`dotnet/NetHack3D.Core/PromptAnswers.cs` builds the direction ring from `TileCommands.MoveKeys` (8 entries) and a
`Self` centre (`.`), nothing else. It also ignores the dig prompt's own list (`[hb>]`), so it offers directions the
Core says dig nothing.

## Evidence
- minetown-phone (turn 4, depth 5, broken): "Applied the pick-axe: prompt says dig direction [hb>] but the ring only has 8 compass directions, no Down. Tapping my own tile made me hit myself (lost 3 HP). I can't dig down, which is the obvious way to go deeper."; expected: "A Down button in the direction ring, and no self-hit when tapping myself." Screenshot `20261212-193558/minetown-phone/screens/002.png` (turn 4, "You hit yourself with your pick-axe.", HP 15/18)
- minetown-phone (turn 103, depth 6, clunky): "no Down option for the pick-axe"
- dlvl9-pad (turn 340, depth 9, broken): "Zapped the tin wand and the direction wheel only offers N, NE, E, SE, S, SW, W, NW and Self. No Up or Down. ... LB/RB/LT/RT and the D-pad did nothing useful in the wheel."; expected: "Up and Down choices in the direction wheel, e.g. on the bumpers or as two extra slices." Text screen: `[ring "Self"] "N" "NE" "E" "SE" "S" "SW" "W" (selected) "NW"`. Screenshots `20261212-193558/dlvl9-pad/screens/026.png` (the ring), `minetown-phone/screens/005.png` (the phone's ring)
- dlvl9-pad verdict (turn 592): "Pain points: no Up/Down in the direction wheel"

## Fix proposal
- `dotnet/NetHack3D.Core/PromptAnswers.cs`, direction branch: add `Up` (`<`) and `Down` (`>`) to the `PromptRing`
  (a new `Extras` list beside `Center`), since the Core's `getdir` takes both. When the prompt ends in a bracketed list
  of direction keys (dig.c `use_pick_axe`: "[hb>]"), mark the entries not in it as not offered, as the Items view dims
  rows the Core didn't offer (principle 4).
- `game/Scripts/RadialMenu.cs`: draw the extras as two small buttons in the middle column, Up over Self and Down under
  it, tappable and clickable; on the pad LB picks Up and RB picks Down while a direction ring is open (the tester tried
  exactly those); keys keep `<` and `>`.
- Tests: `ItemVerbsAndPromptsTests` (the dig prompt's ring has Down and marks `h`/`b` offered); a `RingKeysTest` pad
  case (RB on a direction ring sends `>`).
