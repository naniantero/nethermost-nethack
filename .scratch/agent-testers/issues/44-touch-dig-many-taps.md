# 44 — Digging on the phone takes about five taps a Tile

Status: done
Category: clunky
Size: medium
Seen in: 20261212-193558, 20261212-231038

## What players met
The phone player tunnelled through the Mines with a pick-axe. Each Tile took the Hub, Items, the pick-axe, Apply,
then a wedge of the direction ring. Nothing in a Tile's Command ring offers Dig, and NetHack's `autodig` option
(walking into rock with a wielded digging tool digs) is off by default and not set in `game/nethackrc`.

## Evidence
- minetown-phone (turn 103, depth 6, clunky): "tunneling costs about 4 taps per tile."
- minetown-phone final report: "4 taps per tile (Hub, Items, pick-axe, Apply, then the wedge)."

## Fix proposal
- `dotnet/NetHack3D.Core/TileCommands.cs` `ForTile`: on a wall or stone Tile beside the Hero, when the pack holds a
  digging tool (pick-axe, dwarvish mattock), add "Dig": `a` with `Pick` = the tool's letter and `Answers` = the
  direction for the dig prompt (as `LockedDoorRing`'s Unlock does). On the Hero's own Tile, "Dig down" (`>`). Touch and
  hold the rock, Dig: two touches. Cases in `TileCommandsTests`.
- Developer's choice: `OPTIONS=autodig` in `game/nethackrc`. It is NetHack's own option, not a rule change: with the
  pick-axe wielded, each tap or push into rock digs. A veteran who walks into a wall with a pick wielded digs too, as
  in a terminal with the option on.

2026-12-12: developer's choice 4a: `OPTIONS=autodig` in `game/nethackrc`: with a digging tool wielded, walking into rock digs.

## Comments

2026-12-12, run 20261212-231038 (at `87fd72c`): returned, for digging down. The phone player dug from Minetown to Dlvl 8
in 26 turns with the pick-axe, which she starred into Favourites. Each Level took two applies, because dig.c stops at the
pit ("You dig a pit in the floor.") and a second apply digs the hole: that stop is NetHack's. Each apply cost about three
taps (Favourites, the pick-axe, Down). The Hero's own ring already has "Dig down" (`TileCommands.ForTile`, two touches:
hold yourself, Dig down), but she didn't find it, and nothing points to it.
- minetown-phone (turn 26, depth 8, good): "Starring the pick-axe put it in Favourites, which was great for repeat
  digging. ... Digging down needs two applies (pit, then hole) with 3 taps each; wanted a one-tap repeat."
- minetown-phone `end.json` lastMessages: "You start digging downward." "You dig a pit in the floor." "You start digging
  downward." "You dig a hole through the floor." "You fall through..."

Next: `dotnet/NetHack3D.Core/HereActions.cs` `For`: while the Hero stands in a pit (`TerrainKind.Pit` on her Tile) and the
pack holds a digging tool, "Dig down" first (the `TileCommands.Dig` entry, made internal): the Here panel's Primary, one
tap on touch, Ⓧ on the pad, no key taken from anyone. Case in `HereActionsTests`.

2026-12-13: done for digging down. While the Hero is down in a pit (`TileFlags.InPit` on her Tile) with a digging tool,
`HereActions.For` puts "Dig down" (`TileCommands.DigDown`, the Hero's ring's entry) first: the Here panel's Primary, one
tap on touch, Ⓧ on the pad. Case `HereActionsTests.InAPit_WithAPickAxe_DigDownComesFirst`. The first apply still goes
through Favourites or the Hero's ring.
