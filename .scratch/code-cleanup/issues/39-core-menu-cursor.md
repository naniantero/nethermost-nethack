# 39 — Core: the Menu's cursor arithmetic and hint sentence

Status: ready-for-agent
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
