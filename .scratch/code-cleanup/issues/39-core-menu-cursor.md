# 39 — Core: the Menu's cursor arithmetic and hint sentence

Status: resolved
Category: core (test-first)
Blocked by: 33
Risk: medium: T/MenuKeysTest covers Tab order closely; the grid path (`GridStep`) has no test today, so write its Core tests from the code's behaviour before moving it
Audit: hud-views-b §3 (footer cursor vs KeyCursor), §4 (GridStep, MoveCursor, ShowHint)

## Sites
- S/MenuOverlay.cs:639-693 `GridStep`, :525-549 `MoveCursor`: pure arithmetic over selectable lines and columns.
- S/MenuOverlay.cs:89-118 `ShowHint`: builds the hint sentence from the menu's letters.
- S/MenuOverlay.cs:46, 572-625: own footer cursor (`_foot`, `Footer`, `FooterAt`, `FrameFooter`, `StepCursor`, `HideCursor`) beside `KeyCursor` (S/KeyCursor.cs: Step, Hide, Open, Press), which SettingsView and HerePanel use.

## Change
- Core `MenuCursor`: `Step(lines, cursor, dx, dy, columns)` and `Hint(MenuData, bool pad)` returning the words with `{key}` markup.
- The footer uses `KeyCursor`; the line cursor stays in the view (tiles are not Buttons).

## Proof
Core facts; `-- menu` 16; open a pick-up menu with more than one column in the running game (or via `main.Menu.Apply` in a screenshot script) and step through it with the pad.

## Comments
- Core `MenuCursor` (C/MenuCursor.cs): `ListStep(lines, cursor, dy)`, `GridStep(groups, cursor, dx, dy, cols)`, `Tab(lines, pickable, footers, at, d)` → `MenuStop?`, `Hint(how, lines, pad, keysShown)` with `{key}` markup. MenuOverlay's MoveCursor, StepCursor and ShowHint call them; its GridStep is gone. Core tests written from the old code; each guard broken once and seen red.
- The grid path had no live test: 4 checks added to `-- menu` (29 → 33), seen red with dx/dy swapped.
- Skipped: "the footer uses `KeyCursor`". KeyCursor always has a place (Hide puts it on the Primary, a Step while hidden only shows it) and wraps inside its own buttons; the Menu needs "no place" (`_foot = -1`), one Tab cycle over the pickable lines and then the footer (MenuKeysTest: "Tab from the last button wraps to the first line"), and Tab after the mouse starting at the first line. Keeping that would mean a KeyCursor design change, not a cleanup. The footer keeps `_foot`, `Footer`, `FooterAt`, `FrameFooter`.

