# 18 — Popovers and tips placed by HudTip

Status: ready-for-agent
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
