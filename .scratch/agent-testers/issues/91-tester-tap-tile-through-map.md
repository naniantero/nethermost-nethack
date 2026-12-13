# 91 — Tester tool: tap_tile with the Map open travels to whatever map Tile lies under the point

Status: done
Category: bug
Size: medium
Seen in: 20261213-140731

## What players met
The keyboard veteran used `tap_tile` (a click on the ground dx, dy from the Hero) while the Map view was open. The
Hero walked about 50 squares back across Dlvl 5 to the start, which cost about 45 turns.

`game/Testers/AgentPort.cs` `tap_tile` projects the Tile beside the Hero through the 3D camera
(`Main.Cam.UnprojectPosition`) and clicks that screen point. It doesn't check what covers the 3D view. With the Map
open, the click lands on the Map, and a click there travels to the map Tile under it (`MinimapView` → travel). A human
clicks what they see, so this is the tester tool, not the game. It still cost a scenario 45 turns.

## Evidence
- dlvl5-keys (turn 185, depth 5, confused): "With the map overlay open I used a tile tap meant as relative to my position; the game instead walked me about 50 squares back across the level to the start. Map overlay and tile-tap coordinates mix badly; cost me ~45 turns." The text screen at that note has `[map]` and `[view tabs] ... "Map" (selected)`.
- screenshots `20261213-140731/dlvl5-keys/screens/009.png` (the Map, the Hero at the far east room) and `010.png` (the Map again, the Hero back west by the stairs up)
- dlvl5-keys final report: "tap_tile used while the map overlay was open walked me about 50 squares back across the level. It cost roughly 45 turns."

## Fix proposal
`game/Testers/AgentPort.cs`, the `tap_tile` case: refuse while anything covers the 3D view: the Map
(`game.Main.MapScreen.IsOpen()`), the Hub, or a Hub view or the Main menu. Answer "The map (or menu) covers the
ground: close it first (Esc), or tap what's on it." Say the same in the tool's description in
`dotnet/NetHack3D.Testers/TesterTools.cs`. Add a case in `game/Tests/AgentViewTest.cs`: Map open, `tap_tile` 1 0 →
refused, the Hero unmoved.

## Comments

2026-12-13: done. `AgentPort` refuses `tap_tile` while the Map, the Hub, a Hub view or the Main menu covers the 3D view ("The Map covers the ground: close it first."); `tap_tile`'s description says so. Case in `AgentViewTest` ("port tap_tile is refused while the Map covers the view").
