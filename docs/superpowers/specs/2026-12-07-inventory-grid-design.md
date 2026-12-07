# Inventory grid for item Menus

Plan step 5 (README). The Core's item Menus (`i`, drop, wield, eat, quaff…) show as a grid of item
tiles in the Command ring's look instead of a text list. Other Menus (options, help text) stay a list.

## Why
The text list works but reads like a terminal; item picking is the most frequent Menu and should be
quick with mouse, touch and gamepad.

## Goals / non-goals
- Goal: grid grouped by the Core's item kind headings; mouse, touch, keys, gamepad.
- Non-goal: an always-on inventory panel (option 1b, maybe later); 3D item icons.
- Anti-goal: any rule change. Picks go back as Menu picks (ADR 0003).

## Approaches
- 1a (picked): the grid replaces the Menu list for item Menus. No native state reading needed.
- 1b: separate always-on panel; needs the Bridge to read `invent` or perm_invent. Later, if at all.
- Detection: by the line's glyph (object class) — picked; by heading text — fragile, rejected.

## Design
- Bridge: `shim_add_menu`'s glyphinfo is decoded per line; Menu items carry `glyph_ch`,
  `glyph_color`, `is_object` (gclass == NHB_G_OBJECT).
- `MenuOverlay` keeps its interface (`apply`, `lines`, `handle_key`, `move_cursor`, `press_cursor`,
  `confirm`, `cancel`, `chosen`, `cancelled`). When any line `is_object`, it lays out a grid:
  headings become group titles, items become tiles (Glyph letter in its colour, item letter,
  name wrapped to two lines, full name as tooltip), wrapping into rows. Picked tiles gold.
  Ring look: dark rounded fill, gold hover/picked.
- Input: letters, `.`/`-`, Enter, Esc as before; click/tap picks; gamepad cursor 2D (left/right
  one tile, up/down one row).
- Tests: smoke test checks `i` opens the grid, a non-item Menu stays a list, pad moves sideways.

## Left to the builder
Tile size, column count from viewport width, colour mapping of NetHack colour indexes.
