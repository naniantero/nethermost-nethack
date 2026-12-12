# 50 — The Map's legend doesn't explain its colours

Status: done
Category: clunky
Size: low
Seen in: 20261212-193558

## What players met
The Map tab draws walls, doors, corridors, lit floor and remembered floor in shades of brown and orange. Its legend
(`game/Scripts/MapScreen.cs`: "● You  > < Stairs  _ Altar  { Fountain  ● Monster") names only the symbols. The newcomer
couldn't tell what the floor shades mean. PRODUCT.md: state is never carried by colour alone.

## Evidence
- dlvl9-pad (turn 24, depth 9, good): "Map screen with travel-by-cursor (A) is nice on a controller. Items list also clear. Map legend lacks colours explanation for floor shades though."
- screenshots `20261212-193558/dlvl9-pad/screens/005.png`, `017.png` (the Map: two floor shades, orange doors, no legend for them)

## Fix proposal
`game/Scripts/MapScreen.cs` (the legend row at line 47): add swatches for Door, Corridor, and "seen now" against
"remembered" floor, drawn with `MinimapView`'s own colours, so the legend can't drift from the map. Update
`docs/design-system.md` (Map view).

## Comments

2026-12-12: Fixed: the Map's key has swatches in `MinimapView.CellColor`'s colours: Floor in sight, Remembered, Wall, Corridor, Door, then the signs; it wraps on a phone and the map's room counts its height.
