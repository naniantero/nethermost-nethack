# 50 — The older HUD nodes take the newer ones' shape

Status: ready-for-agent
Category: split / naming
Blocked by: 04, 33, 44
Risk: medium: `[Signal]`s are connected in S/Main.cs:279-285 and tests
Audit: hud-views-a #69; hud-views-b §4 (two generations; state kept twice; god methods); main-bridge-core 4.10 (last bullet)

## Sites
Older `[GlobalClass]` nodes (MenuOverlay, RadialMenu, MessageLog, TileTip, HeroHpBar, Vitals, LevelInfo, TextPrompt, MessageHistoryWindow): SCREAMING constants, Godot `[Signal]`s in lower case (S/MenuOverlay.cs:23-27, S/RadialMenu.cs:25-29, S/CharacterSheetView.cs:15-16, S/ContextList.cs:14-15). Newer (HerePanel, HintView, MapScreen, GetposView, Minimap): PascalCase constants, C# `event Action<…>` with past-tense names, typed Snapshot.

## Change (one node per commit)
- `[Signal] chosen/cancelled` → `event Action<…> Chosen/Cancelled`; subscribers in Main and tests updated.
- SCREAMING constants → PascalCase. `[GlobalClass]` dropped where the node is made with `new` (TextPrompt, MessageHistoryWindow: S/Main.cs:161, 163).
- Test accessors as methods whose summary ends "for tests" (`StarButton()` vs property `StarButton`: pick the method form used by `IsOpen()`, `RowLetters()`); `ShowKeys` as the one name for "refresh device-dependent words" (`Keys` in SettingsView, `ShowHint` in Hub/MainMenu/CharacterSheet).
- State kept twice: S/MessageLog.cs:25 `_entries` beside the `_lines` children; S/LevelInfo.cs:14, 22 `_values` beside `_labels`; S/HerePanel.cs:31, 34 Other…'s entries as Dictionary (gone with ticket 42e). `MessageHistory` is owned by the fading log view (S/MessageLog.cs:28-30) → Main owns it.
- Long methods split at their banners: S/Vitals.cs:233-334 constructor (`BuildIcons`, `BuildDiamond`, `BuildEnhanceMark`, `BuildXpBar`); S/RadialMenu.cs:238-328 `_Input` (`HandleKey`, `HandlePointer`); S/SpellsView.cs:66-148, S/ItemsView.cs:78-149, S/CharacterSheetView.cs:67-140 constructors; S/ItemsView.cs:480-538 `Build`; S/CharacterSheetView.cs:267-314 `Apply`.
- S/HerePanel.cs:266 `Name(InventoryItem)` hides `Node.Name` (CS0108) → rename.

## Proof
Game build with 0 warnings; `-- all`.
