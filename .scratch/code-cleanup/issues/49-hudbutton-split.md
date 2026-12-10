# 49 — HudButton keeps buttons; fonts, device state and keycaps move out

Status: ready-for-agent
Category: split
Blocked by: 17, 19
Risk: medium: mechanical renames across ~20 files; one move per commit
Audit: hud-views-b §4 (mixed responsibilities, `Vitals.TextLabel`)

## Moves
a. Fonts `SerifFont`/`DisplayFont`/`KeyFont` (S/HudButton.cs:27-59, 419-424) → HudTheme (users: HudText, MessageLog, RadialMenu, Minimap, Vitals, LevelInfo, TextPrompt, ItemTile, ItemsView, SpellsView, FavouritesView).
b. Input device state `PadKeys`, `PadKeysChanged`, `PointerLast`, `PointerUsed`, `NoteDevice` (S/HudButton.cs:553-588) plus ticket 17's `BackKey()`/`ConfirmKey()` → a new `InputDevice` static (or PadInput). About 20 files.
c. Keycaps (S/HudButton.cs:411-548, 590-735, ~280 lines) → `HudKeycap`.
d. `Vitals.TextLabel` (S/Vitals.cs:398-407), the "text over the 3D view" label → `HudText.OverView(px, colour)`; S/MessageLog.cs:192-202 `Style` uses it only if the result is pixel-identical (it adds a shadow and its own outline colour: otherwise decision 4 in ticket 52).
e. docs/design-system.md, `.claude/agents/ux-reviewer.md` and `.claude/agents/conventions-reviewer.md` name these members: update the names in the same commit as each move.

## Proof
Game build after each; `-- all`; `grep -rn 'HudButton\.\(PadKeys\|SerifFont\|SetKey\)' game docs .claude` → none.
