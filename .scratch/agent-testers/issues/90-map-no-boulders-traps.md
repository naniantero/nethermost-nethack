# 90 — The Map view draws no boulders and no traps

Status: done
Category: bug
Size: high
Seen in: 20261213-140731

## What players met
In Sokoban the keyboard veteran opened the Map (Ctrl-M) to plan the puzzle. It drew floor, walls, the stairs and a
monster dot. It drew none of the boulders or holes that the 3D view shows and the Core knows: at the same moment the
testers' `[view]` line listed 2 boulders and 11 traps. The terminal shows the whole puzzle as `0` and `^`. The tilted
3D camera also cropped the room (issue 07), so the veteran had no view of the layout and gave up at turn 7.

`dotnet/NetHack3D.Core/MinimapModel.cs` `Build` takes cells only from `Terrain`. It makes markers only for stairs,
altars, fountains, other features, seen monsters and the Hero. Objects never reach the Map (a boulder is an Object
Glyph with `MapConstants.BoulderChar`), and neither do traps (`TerrainShapes.IsTrap`, which the testers' `ViewSummary`
already uses). The legend in `game/Scripts/MapScreen.cs` has no entry for them either. So the Map hides what the Core
said.

## Evidence
- soko-keys (turn 1, depth 7, clunky): "The Map view shows only floor and walls, with no boulders and no holes/traps. For Sokoban that makes it useless. The terminal shows the whole puzzle with 0 and ^. The 3D view is tilted and I can't zoom out from the keyboard, so I can't see the whole puzzle."; expected: "Boulders and traps drawn on the map, or a keyboard key for camera zoom or a top-down view." Text screen at that note: `[view] your pet 1 N · a boulder 1 E · a boulder 1 E 1 S · stairs down 3 W 2 S · a trap 1 W 4 S · ...` (11 traps); screenshot `20261213-140731/soko-keys/screens/003.png` (the Map: no boulder, no hole)
- soko-keys (turn 7, depth 7, clunky): "The [view] line gives boulder and trap offsets, but they shift every step and are hard to turn into a mental map."; screenshot `20261213-140731/soko-keys/screens/006.png` (the 3D view draws the boulders and the holes)
- soko-keys final report: "The Map tab shows only floor and walls, with no boulders and no holes." Diary (turn 7): "I gave up on the puzzle after 7 turns because I couldn't see the layout".

## Fix proposal
- `dotnet/NetHack3D.Core/MinimapModel.cs`: two new `MinimapMarkerKind`s. `Boulder` is GClass Object with
  `Chars[i] == MapConstants.BoulderChar`. `Trap` is `TerrainShapes.IsTrap(cls, Chars[i])`, plus `TerrainKind.Pit`.
  Both count when remembered too, as stairs do, and draw under a monster and the Hero.
- `game/Scripts/MinimapView.cs`: draw them as `0` and `^` in the stairs' marker style.
- `game/Scripts/MapScreen.cs`: add "0 Boulder" and "^ Trap" to the legend. Update `docs/design-system.md` (Map view).
- Cases in `MinimapModelTests`: a boulder and a hole on a Snapshot give their markers.

## Comments

2026-12-13: done. `MinimapModel` marks boulders (an Object Glyph with `MapConstants.BoulderChar`) and traps (a trap Glyph or a seen pit), remembered ones too; `MinimapView` draws them as `0` (stone grey) and `^` (trap magenta), and the Map's key names Boulder and Trap. The pad's LT/RT jumps skip them (`MapJumps`), so Sokoban's dozens don't bury the stairs and doors. Cases `MinimapModelTests.Boulders_and_traps_get_markers_remembered_ones_too`, `MapJumpsTests.Points_LeaveOutBouldersAndTraps`; design-system.md (Map view's key) follows.
