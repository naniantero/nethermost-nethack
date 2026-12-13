# 97 — On the phone the Map is drawn small

Status: needs-triage
Category: clunky
Size: low
Seen in: 20261213-140731, 20261213-175338

## What players met
In Minetown on the phone (852×393), the Map drew the explored town at about 8 px a Tile, in a strip in the middle of
the panel. Under it, the legend took two lines. The Map frames what is explored (`MapFrame.Fit`, issue 08), but on a
landscape phone the frame's height is the limit: the tab row, the title and the two-line legend leave the map about
170 px. The player also noted that the Map shows only what she has seen. That is NetHack's: the terminal shows only
what the Hero has seen too.

## Evidence
- minetown-phone (turn 12, depth 5, good): "Hub/map menus are easy, but the map is tiny and only shows what I've seen."
- minetown-phone final report: "The in-game map is small and only shows what I have already seen."
- screenshot `20261213-140731/minetown-phone/screens/002.png` (turn 5: the explored town about 280×150 px, the legend wrapped to two lines)

## Fix proposal
`game/Scripts/MapScreen.cs` `Layout`, on a short screen (`HudTheme.Compact`): put the legend in one row. Show the
swatches and signs with short words, or move the legend behind a "Key" toggle in the title row. Drop the title's line
into the tab row's height. That gives the map most of the 393 px. Judge it on a phone render (852×393) of this
Minetown before and after. Pinch already moves the 3D camera; a pinch on the Map is a separate choice.

## Comments

2026-12-13: Fixed: `MapScreen.Layout` on a Compact screen puts the Level's title in the tabs' row (left end, "…" short of
the tabs) and closes the key to one row ("In sight", `SlotLabel` words, `SpaceXs` swatch gap, `SpaceM` apart). On a
Minetown-sized town at 852×393 the map went from about 430×120 to 625×175 px; with iPhone insets it is width-bound.
Desktop unchanged. Check in `PhoneMenusTest`; design-system.md updated. Pinch on the Map stays a separate choice.

2026-12-13, run 20261213-175338: returned, smaller. The fix shows: the title sits in the tabs' row and the key is one
row. The phone player still called the Map tiny and mostly blank. At turn 5 the explored town drew about 420×175 px
(about 12 px a Tile), the frame's height the limit. "Mostly blank" is NetHack's (only what she has seen). She wanted a
tap on the Map to walk there; that exists, but nothing on the phone says so (issue 108), and she wanted landmarks
(temple, shops) listed, which the Core doesn't give until they are seen.
- minetown-phone (turn 33, depth 5, clunky): "The Map in the Hub is tiny and shows almost nothing, so I can't find the temple or shops."; expected: "Tap a far spot on the map to auto-walk there, and a clear list of landmarks like temple and shops."
- minetown-phone final report: "the Hub map is tiny and mostly blank"
- screenshot `20261213-175338/minetown-phone/screens/002.png` (the Map at 852×393: one-row key, the town about 420×175 px)

Next: pinch-zoom and drag on the Map on touch (the choice this issue left open), judged on an 852×393 render of this
Minetown: `game/Scripts/MapScreen.cs` / `MinimapView.cs`, a pinch scales the map inside its frame (`MapFrame.Fit` as
the floor), a drag pans; a tap still travels. Touch only, so no key or pad cost.
