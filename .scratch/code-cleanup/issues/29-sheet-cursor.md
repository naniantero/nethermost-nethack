# 29 — Character sheet: the shared cursor rule, ContextList owns its buttons

Status: ready-for-agent
Category: pattern
Risk: low-medium. One visible effect: the sheet's cursor frame hides after a click or touch, as on every other surface (design-system.md:102). That is the documented rule, so it counts as a fix; say so in the commit.
Audit: hud-views-a #49, #51, #67, #70

## Sites
- S/CharacterSheetView.cs:50-54, 125-132, 186-205, 231-234: own cursor state `_glow` + `_padUsed` + `_row/_col`; `_padUsed` is set by arrows and Enter too (:216-222) and cleared only on Open (:151).
- :246-251: digs through `_verbs`' children for Buttons to focus; :241-242 presses whatever has GUI focus.
- :212-228: Enter/Space call `PadButton(JoyButton.A)` (:222).
- :122 and S/FavouritesView.cs:56: "a click beside closes" matches any pressed mouse button, so a wheel notch closes.

## Canonical
`HudButton.PointerLast()` + `PointerUsed` (S/ItemsView.cs:154 subscribes it to `ShowRows`); `KeyCursor` (S/KeyCursor.cs). Left-button check: S/HubView.cs:76, S/MainMenuView.cs:68, S/SettingsView.cs:37.

## Change
- Keep the 2-D walk; the frame shows when `!HudButton.PointerLast()`; subscribe `PointerUsed` → `_glow.QueueRedraw` in `_EnterTree`, unsubscribe in `_ExitTree`; `_padUsed` goes.
- `ContextList.FocusFirst()` and `ContextList.PressFocused()` (ContextList keeps a `List<Button>`); the sheet calls them.
- `Accept()` called by both Enter/Space and pad A.
- `ButtonIndex: MouseButton.Left` on both backdrop handlers: `HudTheme.OnClickBeside(backdrop, back)` (ticket 19c) is that handler.

## Proof
`-- sheet`, `-- favs`; add to T/CharacterSheetTest: after a mouse click the frame is hidden, after an arrow key it shows.

## Added from audit/hud-cross.md 1.11
S/FavouritesView.cs:94-98, 375-383: the same gap. Its cursor never hides after a click or touch (no `PointerUsed` subscription; `ShowCursor` doesn't read `PointerLast()`) → subscribe `PointerUsed += ShowCursor`, gate the frame on `!PointerLast()`. Test in T/FavouritesTest.
