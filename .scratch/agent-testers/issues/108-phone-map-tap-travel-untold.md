# 108 — On the phone, nothing says a tap on the Map walks there

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261213-175338

## What players met
In Minetown the phone player could only tap Tiles on screen, so crossing the town took many short taps, and she asked
for the very thing the Map already does: "Tap a far spot on the map to auto-walk there". The Map travels on a tap (a
touch is a click), but the phone never says so. On the desktop and the pad the Map's footer names it ("Click or Arrows
and Enter: travel there", "Ⓐ: travel there"); on touch `HudText.SetKeyHint` hides every key hint
(`l.Visible = HudButton.KeysShown`, "keys' help is no help on a touch screen"), so `MapScreen.ShowLegend` leaves the
phone's Map with no line at all. The `start` card's touch text says "Tap a tile to walk there" and nothing about the
Map.

## Evidence
- minetown-phone (turn 33, depth 5, clunky): "Tapping a tile only works if it is on screen, and the camera is tight, so crossing the town takes many short taps. ... The Map in the Hub is tiny and shows almost nothing, so I can't find the temple or shops."; expected: "Tap a far spot on the map to auto-walk there, and a clear list of landmarks like temple and shops."
- minetown-phone final report: "Main problems: tap-to-walk only reaches tiles that are on screen, and zoom out didn't help ... I kept ending up in dead-end alleys."
- screenshot `20261213-175338/minetown-phone/screens/002.png` (the phone's Map: tabs, the town, the one-row key, no footer line) against `soko-keys/screens/002.png` (desktop: "Click or Arrows and Enter: travel there")

## Fix proposal
- `game/Scripts/MapScreen.cs` `ShowLegend`: on touch, a one-line hint the phone does show, "Tap a spot: walk there"
  (a Hint label outside `SetKeyHint`'s keys-only rule, or a touch variant of it in `game/Scripts/HudText.cs`), in the
  Compact layout under the key or in the tabs' row. Judge it on an 852×393 render.
- `dotnet/NetHack3D.Core/NewcomerHints.cs`, the `start` card's touch text: "Tap a tile to walk there, or open the Map
  (the compass) and tap a far spot." Case in `NewcomerHintsTests`.
Touch only: no key or pad cost (principle 2). Landmarks the Hero hasn't seen stay hidden (NetHack's).
