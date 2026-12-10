# 02 — Delete members nothing references

Status: resolved
Category: dead
Risk: low (the compiler proves each deletion)
Audit: handoff list; hud-views-a #2, #6-9; hud-views-b §1; main-bridge-core 1a; world3d 1.3, 1.5, 1.7

Each was grepped on 2026-12-10 over `game dotnet gdext/src` (`*.cs *.gd *.tscn *.cpp`): the definition is the only hit.
Re-grep by name before deleting (`grep -rnw NAME game dotnet gdext/src`, without bin/obj/.godot), also as a `"NAME"` string.

## Sites
- S/EnvMesh.cs:750 `AddDisc`
- S/HudTheme.cs:101 `DimFull`, :22 `ManaBlue` (reword the comment at :39), :28 `BucUncursed`, :30 `BucUnknown`, :81 `GlyphSlot`
- S/HudText.cs:27, :49 `TextRole.Count` (enum member and its `Size` arm)
- S/HudButton.cs:738-750 `SetPadding` (reword the comment at :164)
- S/MenuOverlay.cs:37 `PICKED`
- S/Main.cs:117-120 `CurrentRawSnapshot`, `HasHover`, `SetHoverForTest`, `HasPendingThen`
- S/LevelView.cs:1042 `LevelKey`
- S/HubView.cs:223 `MenuButton`; S/MainMenuView.cs:135 `AnswerButton`; S/FavouritesView.cs:148 `EmptyText`; S/SettingsView.cs:109 `PressForget`
- S/KeyCursor.cs:58 `Shown`
- S/CombatFx.cs:265, 316, 616, 624 `_blood` (field and its three statements; the tween keeps `d.QueueFree`)
- S/ItemText.cs:116-135 both `TipPanel` overloads, then `ToInventoryItem` (:89), `GetString/GetInt/GetLong` (:137-144) once T/HudLayoutTest.cs:55 takes its item from `snap.Invent`; C/ItemVerbs.cs:77 `Tip` and its two asserts in CT/ItemVerbsAndPromptsTests.cs:43,46
- C/ItemQuestion.cs:33 `Letters`
- C/TileCommands.cs:14-15 `CommandEntry.Item`, `CommandEntry.Spell` (and `Spell = sp` at C/SpellQuestion.cs:50)
- C/ItemsList.cs:72 `RowOf` with CT/ItemsListTests.cs:71-72, unless ticket 20 uses it for ItemsView's letter lookup: then keep
- CT/LockedDoorsTests.cs:8 `W`
- docs/design-system.md: the lines naming `DimFull` (:77), `GlyphSlot` (:34), the `Count` role, `ItemText.TipPanel` (:81)

## Leave alone
- `NetHackBridgeClient.RequestSave` (ticket 52, product decision).
- `TileCommands.Esc`: ticket 27 starts using it.
- `ItemTile.Fill`'s return value (S/MenuOverlay.cs:400 uses it).

## Proof
Core tests 154 → 152 or so (the removed asserts), game build 0 errors, fast suites, `-- layout`.

## Comments
- Also deleted, made dead by the list: `Main._rawSnap` (its one reader was `CurrentRawSnapshot`), `ItemText.GetString/GetInt/GetLong`.
- HudLayoutTest builds its long pack from `snap.Invent` (`with { Letter }`); the old `Remove("worn")` dropped a key nothing reads.
- Core 154 → 152 (`ItemVerbs_TipFormatting`, `A_letter_finds_its_row…`). Layout 61 checks.
- README's HUD phase-3 row still says "item tips on hover": left as history.
