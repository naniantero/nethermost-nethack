# 44 — Digging on the phone takes about five taps a Tile

Status: done
Category: clunky
Size: medium
Seen in: 20261212-193558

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
