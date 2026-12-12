# 08 — No overview on screen, and the full map is drawn at whole-Level scale

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-141213

## What players met
No tester had a minimap on screen (Deck 1280, desktop 1600, phone 852). The full map (Hub → Map) always draws the
whole 80×21 Level, so early in a Level the explored part is a small patch at its real place: on the Deck it sat in
the bottom-right corner of a mostly empty panel. Players lost the layout of the Level.

## Evidence
- dlvl1-pad (turn 41, depth 2): "Map screen is tiny, squeezed in the bottom-right corner of a mostly empty big panel; hard to read."; screenshot `20261212-141213/dlvl1-pad/screens/006.png`
- dlvl5-keys (turn 638, depth 6): "with no terminal-style overview map on screen, so I rely on the Map tab."; screenshot `20261212-141213/dlvl5-keys/screens/015.png`
- minetown-phone (turn 74, depth 5): "the map screen shows no stairs symbol yet, and nothing hints where to go." Final report: "I couldn't work out the town layout."

## Fix proposal
- `game/Scripts/Minimap.cs`: `FITS = 2 * (Edge + WIDTH + PanelGap + Vitals.LeftReach)` = 2 × (12 + 342 + 16 + 504)
  = 1748 px, so the minimap ADR 0008 keeps (bottom left) never shows on the target screens. Size it to the room left
  of the vitals' icon row instead of a fixed 342 px (at 1600 that leaves about 270 px), or move it to the top right
  under the message log on narrow screens.
- `game/Scripts/MapScreen.cs` `Layout` / `MinimapView` (`game/Scripts/Minimap.cs`): frame the explored tiles'
  bounding box plus a margin, scaled up to a cap on the cell size, instead of the whole 80×21; the whole Level once
  explored. Travel and the pad cursor keep working through `PointOf` / `TileAt` with the new frame.

## Decision (developer, 2026-12-12)
Remove the minimap from the HUD; the Map tab is the overview. Amend ADR 0008 (it keeps the minimap bottom left) in the
same change. The Map tab's framing fix above (explored bounding box, capped cell size) is now required, not optional.

## Comments

2026-12-12: the HUD minimap is gone (Main, the `Minimap` panel, its test suite and layout checks, `Vitals.LeftReach`,
`MinimapModel.TileAt`); ADR 0008 amended, design-system and PRODUCT updated. The Map view frames what is explored:
Core `MapFrame.Fit` (explored Tiles and the Hero, a 2-Tile margin, square cells up to 40 px, widened to fill the
room); `MinimapView` draws, points and hit-tests through its `Frame`; the pad cursor stays in the frame. Cases in
`MapFrameTests` and `GetposTest` (a first room frames at 40 px, the Hero in it).
