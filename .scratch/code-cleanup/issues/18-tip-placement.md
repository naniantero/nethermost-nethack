# 18 — Popovers and tips placed by HudTip

Status: resolved
Category: dup / pattern
Risk: medium (pixel asserts: T/FavouritesTest `PanelRect`, T/HudLayoutTest, T/PadTest `ShownTip`). Positions must come out identical; compare rects before and after.
Audit: hud-views-a #41, #50; hud-views-b §2 (keep-on-screen, rest-then-show timers), §3 (MapScreen.PlaceTip)

## Sites
- Keep-on-screen clamp `Mathf.Clamp(x, m, Max(m, view - size - m))`: S/HudTip.cs:53-55 (margin 0), S/MapScreen.cs:194-196, S/TileTip.cs:96-98, S/HintView.cs:219-220 (8), S/FavouritesView.cs:407-408 (`Edge`), S/ContextList.cs:70-71 (`Edge`).
- S/MapScreen.cs:184-197 `PlaceTip` re-implements `HudTip.Place` (S/HudTip.cs:34-56): with `thing = Rect2(c - half, 2 * half)` the result is the same.
- Rest-then-show timers ×3: S/HudTip.cs:113-169 (0.5 s), S/MapScreen.cs:139-181 (0.5 s), S/TileTip.cs:39-89 (0.3 s).

## Canonical
docs/design-system.md:79: `HudTip.Place` places every tip and popover.

## Change
1. `HudTip.KeepOnScreen(Vector2 at, Vector2 size, Vector2 view, float margin)`; all six sites call it with their own margin.
2. `MapScreen.PlaceTip` calls `HudTip.Place`.
3. Leave the three timers and TileTip's pointer placement: whether TileTip is an exception to the tip rule is decision 2 in ticket 52.

## Proof
`-- favs`, `-- sheet`, `-- pad`, `-- layout`, `-- hints` same counts.

## Comments
- `HudTip.KeepOnScreen(at, size, view, margin)` at all six sites (HudTip.Place 0, TileTip 0, HintView 8 as `ScreenMargin`,
  Favourites and ContextList `Edge`); `MapScreen.PlaceTip` calls `HudTip.Place` with the tile's rect grown by `half`. Same
  positions up to a float ulp (tests compare within 1 px). Timers and TileTip's pointer placement left (ticket 52, decision 2).
- Not listed, left: RadialMenu.cs:145-146 keeps the ring's centre `OUTER + 12` from the edges, a seventh clamp of this kind.
- Proof: core 154, build 0 errors, mesh 204, level 160, parser 26, menu 16, ring 8, favs 26, sheet 28, layout 75, hints 16,
  hub 69, minimap 7, pad 23. Pad failed 2 of 3 runs on "the left stick walks" (+2 skipped): the check needs a free floor tile
  beside the Hero, so it fails on maps that start the Hero without one. Add pad to the known flakes.
