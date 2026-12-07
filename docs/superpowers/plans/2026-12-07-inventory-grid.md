# Inventory Grid Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Item Menus show as a grid of item tiles in the Command ring's look; other Menus stay a list.

**Architecture:** The Bridge decodes each Menu line's glyphinfo and passes `glyph_ch`, `glyph_color`,
`is_object`. `MenuOverlay` keeps its interface and chooses list or grid in `apply()`. Answers still go
back as Menu picks.

**Tech Stack:** Godot 4 GDScript, GDExtension C++ (`gdext/`), NetHack window-port shim.

**Spec:** `docs/superpowers/specs/2026-12-07-inventory-grid-design.md`

## Global Constraints
- Rules unchanged (ADR 0003): picks go back via `chosen(picks: PackedInt32Array)` / `cancelled` only.
- Look: fill `Color(0.04, 0.04, 0.06, 0.82)`, hover `Color(0.35, 0.28, 0.1, 0.92)`, text `Color(0.92, 0.92, 0.88)`,
  picked `Color(1, 0.85, 0.4)`, heading `Color(0.6, 0.75, 1.0)` (RadialMenu / MenuOverlay constants).
- Glyph colours: `LevelView.PALETTE[color & 15]`.
- Smoke test: `godot --headless --path /Users/janimatkala/dev/nethack/game -s res://tests/smoke_test.gd` all ✅.
- Native rebuild: `/Users/janimatkala/dev/nethack/gdext/build.sh`.

## Review Focus
- A selectable line without an object glyph inside an item Menu (e.g. `D`'s "A - auto-select every item",
  pick-up "all") must still show as a tile (no icon) and be pickable.
- Inventory longer than the screen (50+ items): grid scrolls; the gamepad cursor scrolls into view.
- PICK_ANY item Menus (`D`, `,` on a pile): marking toggles gold, `.`/`-`/Enter work as in the list.
- Long item names ("an uncursed +0 pair of hard shoes (being worn)"): wrap to two lines, full name in tooltip.
- Narrow viewport (phone portrait): columns from viewport width, at least 1.

---

### Task 1: Bridge passes each Menu line's glyph

**Files:**
- Modify: `gdext/src/nethack_bridge.cpp` (MenuLine ~53, on_add_menu ~198, shim_add_menu ~272, snapshot dict ~580)
- Test: `game/tests/smoke_test.gd` (Menu section ~186)

**Interfaces:**
- Produces: every `snap.menu.items[i]` has `glyph_ch: String` ("" if none), `glyph_color: int` (0..15),
  `is_object: bool` (gclass == NHB_G_OBJECT).

- [ ] **Step 1: failing test** — after `i` opens, add:
  `check("item lines carry object glyphs", items.any(func(it): return it.is_object and it.glyph_ch != "") and items.filter(func(it): return not it.selectable).all(func(it): return not it.is_object), str(items))`
  where `items := snap.menu.items`.
- [ ] **Step 2:** run smoke test; expect ❌ (key missing → error/false).
- [ ] **Step 3:** add `int glyph_ch = 0, glyph_color = 0; bool is_object = false;` to MenuLine; in shim_add_menu
  keep the glyphinfo pointer and pass it to `on_add_menu`, which calls `nhb_decode_glyph` when non-null.
  putstr lines stay defaults. Emit the three keys in the dict.
- [ ] **Step 4:** `gdext/build.sh`, run smoke test; expect all ✅.
- [ ] **Step 5:** commit "Bridge: Menu lines carry their Glyph".

### Task 2: MenuOverlay grid for item Menus

**Files:**
- Modify: `game/menu_overlay.gd`
- Test: `game/tests/smoke_test.gd`

**Interfaces:**
- Consumes: Task 1 item keys.
- Produces: `MenuOverlay.is_grid() -> bool`; `lines()` unchanged (item text per line, in order, headings included);
  `columns() -> int` (tiles per row; 1 in list mode).

- [ ] **Step 1: failing tests** — after `i`: `check("i shows the grid", main.menu.is_grid(), "")`; after the letter
  pick (actions menu): `check("a Menu without items stays a list", not main.menu.is_grid(), str(acts))`.
- [ ] **Step 2:** run; expect ❌ (no `is_grid`).
- [ ] **Step 3:** grid mode when any item `is_object`. Layout: a VBox in the existing ScrollContainer; per heading a
  title Label (HEADING colour) then an HFlowContainer of tiles; selectable lines before any heading go in a
  flow too. Tile = PanelContainer (StyleBoxFlat FILL, radius 6; HOVER when cursor, gold border when
  selected) min size ~168×64, holding: Glyph letter (size 28, PALETTE colour, outlined), item letter (14, TEXT),
  name Label (15, autowrap, max 2 lines, `clip_text`), `tooltip_text` = full text. Mouse/touch on a tile →
  same `_on_row_input`. Panel width = min(view.x*0.9, cols*tile+gaps), cols = max(1, floor((view.x*0.9)/tile)).
  Keep one per-line control array so `_show_row(i)` restyles either a Label (list) or a tile (grid).
- [ ] **Step 4:** run smoke test; all ✅. Visual check: `godot --path /Users/janimatkala/dev/nethack/game`, press `i`.
- [ ] **Step 5:** commit "Menu: item Menus as a grid of tiles".

### Task 3: Gamepad cursor in 2D

**Files:**
- Modify: `game/menu_overlay.gd` (`move_cursor`), `game/main.gd` (`_pad_step` ~150), `game/pad.gd` header comment
- Test: `game/tests/smoke_test.gd` (~296)

**Interfaces:**
- Changes: `MenuOverlay.move_cursor(dir: Vector2i) -> void` (was `step: int`). List: uses `dir.y` only.
  Grid: x ±1 tile in reading order (skips non-selectable); y moves to the tile one row up/down in the same
  group column, or into the next/previous group, clamped; first press with no cursor lands on the first tile.
- main.gd: `menu.move_cursor(Vector2i(signi(v.x), signi(v.y)))` when `v != Vector2.ZERO`.

- [ ] **Step 1: failing test** — after "d-pad moves the Menu cursor" (Inventory grid is open):
  record `c := main.menu._cursor`, press DPAD_RIGHT, `check("d-pad right moves the grid cursor", main.menu._cursor != c, ...)`
  (skip with a note if the Hero has a single item).
- [ ] **Step 2:** run; expect ❌ (right is ignored today).
- [ ] **Step 3:** implement as in Interfaces; `ensure_control_visible` on the new tile.
- [ ] **Step 4:** smoke test all ✅ (run 3× — known flaky "the d-pad walks", README Known problems).
- [ ] **Step 5:** README status row "inventory panel" → done (item Menus as grid; always-on panel not started);
  commit "Gamepad: 2D cursor in the item grid".
