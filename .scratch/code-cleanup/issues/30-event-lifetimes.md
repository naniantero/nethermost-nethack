# 30 — Events: every subscription has its unsubscribe, callbacks guard freed nodes

Status: resolved
Category: pattern
Risk: low
Audit: hud-views-a #63; hud-views-b §4 (Godot pitfalls, DiamondFrame, ScrollToEnd); world3d 4.9, 4.10; hud-cross §3

## Canonical
Static events: subscribe in `_EnterTree`, unsubscribe in `_ExitTree`, method group (S/ItemsView.cs:151-161). Viewport resize: `_root.Resized += Layout` (S/HubView.cs:115: the root dies with the view) or a named method with `-=` (S/HerePanel.cs:203, 210).

## Sites and change
- `GetViewport().SizeChanged += () => …` lambdas in `_Ready`: S/ItemsView.cs:163; S/SpellsView.cs:162; S/FavouritesView.cs:96; S/CharacterSheetView.cs:324 → named method, `-=` in `_ExitTree`. S/Minimap.cs:191 `SizeChanged += Fit` → pair it.
- S/RadialMenu.cs:126 subscribes `PadKeysChanged` in `_Ready`, unsubscribes in `_ExitTree` (:132) → `_EnterTree`.
- S/Vitals.cs:229-231 `DiamondFrame` calls `HudTheme.ApplyPanelShader` (S/HudTheme.cs:246, 262-266) on every `SetCanEnhance`: a new material and another `Resized` lambda each time → keep the first material, set `frame_mid`/`frame_bright` only.
- S/MessageHistoryWindow.cs:175-182 `async void ScrollToEnd` → `IsInstanceValid(this) && Visible` after each await.
- S/LevelView.cs:1380 `m.TreeExiting += () => ForgetDying(…)`; S/CombatFx.cs:298, 449 timer lambdas: `Fire` guards `IsInstanceValid(view)` (:323) but not itself → bump `_gen` in `_ExitTree` (S/CombatFx.cs:273-280) or guard `IsInstanceValid(this)`.
- S/CombatFx.cs:153 `_rimmedCache` never cleared → clear in `Clear()`.
- S/MapScreen.cs:199-203 uses `NotificationWMSizeChanged`; siblings use `SizeChanged`: align.

## Proof
`-- restart` (frees and rebuilds Main), `-- skill` (toggles the diamond), `-- level`, `-- ring`, `-- text`, `-- minimap`, then `-- all`.

## Added from audit/hud-cross.md 3.1
S/Minimap.cs:189-193 verified: no `_ExitTree`. Not a leak (a method group on the node itself; Main never removes the Minimap), so this is for the pattern only.

## Comments
- Viewport resize: ItemsView, SpellsView, CharacterSheetView, MapScreen → `Relayout`, FavouritesView → `PlaceLater`
  (also where Place was deferred inline), subscribed in `_EnterTree`, `-=` in `_ExitTree`. Minimap the same; `Fit()`
  stays in `_Ready` (its children's sizes). Handler order unchanged (the views are added in Main._Ready, so enter and
  ready run back to back).
- MapScreen: a fix, not only alignment. `NotificationWMSizeChanged` reaches only the resized Window, never a
  CanvasLayer, so an open full map kept its old layout after a resize; now it lays out again as its siblings do.
- RadialMenu: `PadKeysChanged` from `_Ready` to `_EnterTree` (Ring is a scene node: enter and ready both run at load).
- Vitals: the diamond's panel material is made once; `DiamondFrame` sets the frame colours through the new
  `HudTheme.SetPanelFrame` (ApplyPanelShader uses it too). Each toggle used to add a material and a Resized lambda.
- MessageHistoryWindow.ScrollToEnd: `IsInstanceValid(this) && Visible` after each await.
- CombatFx: `_gen++` in `_ExitTree` (Play's timers find nothing; `Fire` already guarded the view, Fx's parent).
- Skipped, premise wrong: `_rimmedCache` is bounded (one entry per model-file material × Hero; LevelView keeps the
  scenes for the run and pools models across Levels), so clearing it would only duplicate materials. Its summary says so.
- Skipped: LevelView's `m.TreeExiting += () => ForgetDying(…)`: a dying model is LevelView's own child, leaves the tree
  while LevelView is alive, and the lambda touches only a managed Dictionary.
- Not in the ticket, noted: Main's `SizeChanged += PlaceCorners / LayoutBottom` have no `-=` (method groups on Main,
  dropped with it on restart).
- Proof: build 0 errors, fast suites green, restart 5, skill 9, text 33, minimap 7, sheet 31, favs 29, hub 69,
  layout 77, `-- all` 875 passed.
