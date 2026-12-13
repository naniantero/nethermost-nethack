# 93 — Tester text screen: after an LT/RT jump, nothing says which Tile the Map cursor is on

Status: done
Category: bug
Size: low
Seen in: 20261213-140731

## What players met
The Deck newcomer used the new Map jumps (issue 81: LT/RT to the next stairs, door or creature) and called cycling
the doors "a guessing game, because the screen text doesn't say which door is selected". On the Deck the cursor's gold
box shows on the door. A tip with the Tile's name ("Doorway · Step · Kick") follows only after the cursor has rested
`MapScreen.TipDelay` (0.5 s). The agent port reads the screen once it settles (`AgentPort.WaitStable`: 0.2 s after
the input), before that tip comes. So the text after a jump has no tip, and the `[map]` section never says where the
cursor is. Of the newcomer's seven Map screenshots, the four with the cursor on a far door show the box and no tip.
The three with a tip have the cursor on or beside the Hero. This is the tester tool. A player sees the box.

The veteran's and the phone player's view lines also listed many doors ("a door 4 W 3 S" six times in Minetown), with
nothing to tell them apart. That is the 3D view as it is (doors look alike), read as text.

## Evidence
- dlvl1-pad (turn 199, depth 3, good): "Clunky: ... cycling doors with RT on the map is a guessing game."
- dlvl1-pad final report: "Cycling doors with RT on the map is a guessing game, because the screen text doesn't say which door is selected."
- screenshots `20261213-140731/dlvl1-pad/screens/007.png`, `008.png`, `009.png`, `011.png` (the cursor box on a far door, no tip) against `006.png` (the cursor rested: "DOORWAY Step · Kick")
- dlvl5-keys final report: "The view line sometimes lists many doors, which is confusing."
- minetown-phone (turn 48, depth 5, clunky): "The view list says \"a door 4 W 3 S\" but never says which is a shop."

## Fix proposal
`game/Testers/HudWalker.cs`: when it visits an open `MapScreen` with a `PadCursor`, add one item to the `[map]`
section: "cursor 3 W 2 N", offset from the Hero, worded as `ViewSummary` words its entries. If the cursor is on the
Hero, it reads "cursor here". Add the Tile's tip text there too (`TileCommands.TipText`, as `MapScreen.TileTipText`
does), so the text doesn't depend on the tip's delay. A case in `game/Tests/AgentViewTest.cs`: Map open, RT, and the
text names the door's offset.

## Comments

2026-12-13: done. With the Map open and a pad cursor, the `[map]` section starts with "cursor 3 W 2 N: <the Tile's tip>" (`HudWalker`, from `MapScreen.CursorTip` and the new `ViewSummary.Offset`), read at once, not after the tip's 0.5 s rest. Cases `ViewSummaryTests.Offset_WordsAPlaceFromTheHero`, `AgentViewTest` ("the Map's pad cursor reads with its place and tip").
