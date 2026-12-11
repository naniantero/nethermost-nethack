# 24 — Core: one direction table, one of each grid helper

Status: resolved
Category: dup / core (test-first)
Risk: low: every copy is pinned by a Core test today
Audit: main-bridge-core 2.2, 2.4, 2.13; world3d 2.11-2.13, 3.3, 3.8

## Sites and change
- hjklyubn ×4: S/Main.cs:28-34 `DirKeys`, C/TileCommands.cs:26-36 `Dirs` (reversed by linear search in `Step` :50-59), C/PromptAnswers.cs:15-19 `Compass`, C/PadDirection.cs:11 → one Core table `(dx, dy, key, label)` in TileCommands; the others index it.
- Positive modulo: C/PadKeyboard.cs:59 `Mod` = C/MapConstants.cs:107 `PosMod` → PosMod. In views pick `MapConstants.PosMod` (S/MenuOverlay.cs:542, 606; S/RadialMenu.cs:235) or `Mathf.PosMod` (S/KeyCursor.cs:74, S/TextPrompt.cs:297, S/MessageHistoryWindow.cs:122): use `Mathf.PosMod` in views, `MapConstants.PosMod` in Core.
- Bounds written out at C/MapConstants.cs:65, 76, 84; C/LightLayout.cs:71 → `TilePos.InBounds`.
- `new TilePos(i % Cols, i / Cols)` at C/MinimapModel.cs:59, C/NewcomerHints.cs:204 → `TilePos.FromIndex(i)`.
- `(flags[i] & (byte)TileFlags.CanSee) != 0`: C/MinimapModel.cs:55, 64; C/NewcomerHints.cs:202; C/FogMaskLogic.cs:22; S/LevelView.cs:1873, 1881, 1897, 2176; S/PoolMist.cs:25 → `MapConstants.CanSee(flags, i)`; "seen or in view" S/LevelView.cs:1786 = C/FogMaskLogic.cs:49 → `MapConstants.Known(flags, i)`.
- Door triad at C/MapConstants.cs:87, C/MinimapModel.cs:111, C/LightLayout.cs:86 → `MapConstants.IsDoor(TerrainKind)`. Door axis S/LevelView.cs:1771 = C/FogMaskLogic.cs:58 → `MapConstants.DoorInRow(terrain, x, y)`.
- Cols/Rows re-exported: S/LevelView.cs:18-19, S/FogMask.cs:15-16, C/FogMaskLogic.cs:11-12 → `MapConstants.Cols/Rows` directly.
- Stairs decided two ways: C/TileCommands.cs:100-103 (terrain enum) vs C/HereActions.cs:18-21 (`HereFeature.Contains("staircase down"…)`) → the enum, `s.Terrain[s.Hero.Index]`; CT/HereActionsTests fixtures get the terrain.
- Feature symbol → kind in three places: S/LevelView.cs:1700-1707, C/MinimapModel.cs:96-101, C/NewcomerHints.cs:187-190; altar test repeated S/LevelView.cs:1601, 1613, 2191 → Core `enum FeatureKind` + `FeatureKinds.Of(int ch)`; views map the enum.
- S/ItemMesh.cs:22-39 `ItemChars` keyed by bare ASCII codes; S/LevelView.cs:1860 `chars[i] == 94` → char literals; a Core/game test that `ItemChars.Keys` equals `MapConstants.InventoryOrder`.
- Save scaffolding C/Favourites.cs:120-133 = C/NewcomerHints.cs:105-112 → one private-ish `CoreFiles.WriteAll(path, text)`.

## Proof
Core tests green (new facts for the table, `FromIndex`, `IsDoor`, `FeatureKinds.Of`); `-- level`, `-- mesh`, `-- minimap`, `-- hints`, `-- door`.

## Comments
- 24a: `TileCommands.MoveKeys` `(TilePos Step, char Key, string Label)` clockwise from north (not "Compass": that is
  the Hub button's rose); `Step`, the ring's direction keys, PromptAnswers' compass and `PadDirection.DirKey`
  (`MoveKeys[(k + 2) % 8]`) read it. Main's `DirKeys` stays: it binds Godot keys (arrows, keypad) to letters, ticket
  27's ground. PadKeyboard's `Mod` → `MapConstants.PosMod`; views (MenuOverlay ×2, RadialMenu) → `Mathf.PosMod`.
  `TilePos.InBounds` in MapConstants ×3 and LightLayout; `TilePos.FromIndex` (MinimapModel, NewcomerHints, LevelView's
  candles, Smoke, TravelAnim); `MapConstants.CanSee`/`Known`, `IsDoor`, `DoorInRow` at every listed site plus the two
  tests; the Cols/Rows re-exports gone (FogMaskLogic uses `TileCount`). FogMaskLogic `Dilate`'s per-axis early
  `continue`s left as they are.
- Proof 24a: core 168 → 190 (18 new facts here, 4 from another session's commit), build 0 errors, mesh 204, level 160,
  parser 26, menu 16, ring 8, minimap 7, hints 16, door 10, pad 21 + 2 skipped, travel 13, smoke 26.
- 24b: Core `enum FeatureKind` + `FeatureKinds.Of(int ch)` (MapConstants.cs, beside TerrainKind); MinimapModel's
  markers and LevelView (`FeatureAt(i)`: an unknown symbol still counts as an altar; `FeatureBlock(FeatureKind)`, the
  fountain/sink/altar branches, the altar candles) map the enum. `ItemMesh.ItemChars` keyed by char literals, same
  order; the mesh suite checks its keys against `MapConstants.InventoryOrder` (+1 check). `chars[i] == '^'`.
  `CoreFiles.WriteAll` (internal) for Favourites and NewcomerHints saves.
- Skipped: stairs in HereActions. Look-here text (`HereFeature`) and map terrain are different sources (a blind Hero,
  remembered vs current terrain): not provably the same, so a rule change, not a cleanup. NewcomerHints'
  fountain/sink test reads glyph names, not symbols: left. Bare ASCII codes in game/Tests item fixtures
  (MeshAndFogTests ~16 tuples) are inputs, outside the list: left.
- Proof 24b: core 196 (6 new facts), build 0 errors, mesh 205, level 160, parser 26, menu 16, ring 8, minimap 7,
  hints 16, door 10 (pet "in the way" flaked once, green on rerun).

