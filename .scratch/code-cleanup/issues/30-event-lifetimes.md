# 30 — Events: every subscription has its unsubscribe, callbacks guard freed nodes

Status: ready-for-agent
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
