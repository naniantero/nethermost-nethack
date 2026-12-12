# 39 — A tap on a closed door beside the Hero asks "In what direction?"

Status: needs-triage
Category: bug
Size: medium
Seen in: 20261212-193558

## What players met
On the phone in Minetown the player tapped a closed door next to the Hero. The newcomer card had said walking into a
door opens it. Instead the direction ring came up ("In what direction?"), and their answer ended in "You don't find
anything here to loot." The door opened only on a later try.

The tap goes to the Core as a click (`Main.ClickTile` → `Bridge.SendClick`). NetHack's `mouse1:mouseaction`
(`game/nethackrc`) turns a click on an adjacent closed door into `doopen` (cmd.c `domouseaction`: "slight
assistance to player: choose kick/open for them"), and `doopen` asks for a direction. The tap already named the Tile,
so the HUD owes that answer. The "That door is closed." before it fits a tap-travel that stopped at the door (a
travel doesn't auto-open; issue 52).

## Evidence
- minetown-phone (turn 32, depth 5, confused): "Tapping a closed door next to me says \"That door is closed\" and then pops a direction wheel (\"In what direction?\") that ends in \"nothing to loot\". Hint said walking into a door opens it. Couldn't open the door."; expected: "Tap door = it opens." Text screen: `[view] a door 1 E`, log "You don't find anything here to loot."
- screenshots `20261212-193558/minetown-phone/screens/005.png` (the direction ring after the tap), `006.png` (turn 32, "You don't find anything here to loot."), `007.png` (turn 34, "The door opens.")

## Fix proposal
`dotnet/NetHack3D.Core/PendingReplies.cs` `Clicked(t)`: when `t` is beside the Hero, queue
`Answer(CoreText.DirectionAsk, <the step's move key>)`, as a ring entry's `Answers` do (`Main.ClickTile` passes the
Hero's Tile). The `doopen` or `dokick` that `domouseaction` queues for that click gets the tapped direction, and any
other question ends the answers (`AnswerNext`). Keys and pad are unchanged. Cases: a Core test in
`PendingRepliesTests` (a click beside the Hero answers the next direction prompt with its key); a touch case in
`game/Tests` (tap a closed door beside the Hero: "The door opens." or "The door resists!", no ring).
