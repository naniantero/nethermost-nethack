# 38 — Tester text screen: ring entries can't be tapped, dimmed rows read as offered, corridors are missing

Status: needs-triage
Category: bug
Size: medium
Seen in: 20261212-193558

## What players met
The agent testers read the HUD as text (`HudWalker`) and act by `#id`. Three gaps misled them this run. This is the
tester tool, not the game, but it shaped the phone tester's verdict.
- Ring entries have no `#id`: `HudWalker.Visit` adds each `RadialMenu` entry with `id: null`. The touch tester could
  only answer the direction ring with `tap_tile`, and a tap on the Tile beside the Hero lands in the ring's middle,
  Self. They hit themselves with the pick-axe twice and opened a door toward their own Tile ("nothing to loot"). A
  human sees the wedges and taps one; the tester couldn't. They called this "the worst part".
- Rows the Core didn't offer read as plain rows: `Shown` keeps anything over alpha 0.05, and the Items view draws a
  row the Core didn't offer at `HudTheme.FadedAlpha` (0.4, `docs/design-system.md`, Items view prompt mode). The
  veteran wrote that the zap and read menus "list every item, not just wands or scrolls". On screen those rows are
  faded; the text doesn't say so.
- The `[view]` line has no corridors (`dotnet/NetHack3D.Core/Testers/ViewSummary.cs` lists creatures, items, stairs,
  doors, features, water, traps).
- Unconfirmed: `ctrl+m` and `type` returned a tool error while a pick-up menu was showing; a retry worked. No line
  in `godot.log` or `setup.log`.

## Evidence
- minetown-phone (turn 33, depth 5, broken): "Direction wheel is a big circle but I can only pick a wedge by tapping tiles; tapping the tile right next to me lands in the middle \"Self\" button. That's why I hit myself twice with the pick-axe (HP 18 to 15 again) and why the door \"loot\" thing happened. Wedges need to be tappable directly."; screenshot `20261212-193558/minetown-phone/screens/005.png` (the ring over the Hero), `006.png` (turn 32, "You don't find anything here to loot.")
- minetown-phone verdict (turn 103): "The direction wheel needing far-away tile taps is the worst part. I'd keep playing if the wheel was directly tappable."
- dlvl5-keys final report: "The zap and read item menus list every item, not just wands or scrolls." / "`ctrl+m` and `type` sometimes returned a tool error while a pickup popup was showing; a retry worked." / "Corridor squares are not in the view line."
- dlvl9-pad (turn 340): the ring's text `[ring "Self"] "N" "NE" ...` has no `#` ids.

## Fix proposal
- `game/Testers/HudWalker.cs`: give each ring entry (and the centre) an id that taps the entry's own point:
  `RadialMenu.Drawn()` also returns each entry's screen centre, and the port's `tap` (`game/Testers/AgentPort.cs`) taps
  that point for such an id. Add `(dimmed)` (`ItemState.Disabled`) to a button whose `Alpha` is under 0.5.
- `dotnet/NetHack3D.Core/Testers/ViewSummary.cs`: list corridor Tiles seen within `NearTiles` that lead out of view
  ("a corridor 3 E"), the way doors are listed.
- The tool error: try `type`/`press` with a `MenuOverlay` open in an `AgentViewTest` case; log the port's exception
  into `godot.log` so the next run shows it.
- Cases in `AgentViewTest`: a direction ring's entries carry ids and a tap on E sends `l`; a faded Items row reads
  `(dimmed)`.
