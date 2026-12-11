# 29 — Character sheet: the shared cursor rule, ContextList owns its buttons

Status: resolved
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

## Comments
- Sheet: `_padUsed` gone; the frame draws while `!HudButton.PointerLast()`, redrawn on `PointerUsed` and on any key or
  pad button the sheet sees. `Accept()` serves Ⓐ and Enter/Space (Enter/Space only with no list open, as before: with
  one open Godot's ui_accept presses the focused line). `ContextList.FocusFirst()/PressFocused()` keep their own
  `List<Button>`; PressFocused presses only the list's own lines (the sheet has no other focusable Button).
  Backdrop: `HudTheme.OnClickBeside(_root, CloseVerbs)`.
- Favourites: cursor hidden while `PointerLast()`, `PointerUsed += ShowCursor`; backdrop left button only, its
  ScreenTouch arm kept (so not OnClickBeside, which has none; a touch arm there would double-fire MainMenu's Back
  under touch-to-mouse emulation).
- Visible, all the documented rule (design-system.md "The keys' cursor"): the sheet's frame and Favourites' cursor
  hide after a click, touch or wheel notch; the sheet's frame now shows on opening when keys or pad were used last
  (before: only after the pad moved or acted), as Items and Spells; Favourites opened by clicking ★ starts with no
  cursor; right/middle click and the wheel on either backdrop no longer close.
- Skipped: HerePanel's own "press the focused Button" (returns bool, any Button) stays beside ContextList's; stick
  motion with a slot's list open doesn't redraw the frame (it shows at the next button or key).
- Proof: build 0 errors, fast suites green, sheet 31 (3 new: frame on the weapon slot when opened by a key, hidden
  after a click, back and moved by ↑; read from what `_glow` drew: dropping the PointerUsed redraw turns it red),
  favs 29 (3 new), hub 69.
