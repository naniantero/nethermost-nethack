# 28 — ViewTabs listens instead of polling

Status: ready-for-agent
Category: pattern
Risk: medium: Main has several open/close paths; a missed one leaves the tabs showing or hidden wrongly
Audit: hud-views-a #48, #76

## Site
S/ViewTabs.cs:110-123: `_Process` reads `Current()` (a `Func` into Main, S/Main.cs:210) and `HudButton.PadKeys()` every frame.

## Canonical
Siblings subscribe `HudButton.PadKeysChanged` in `_EnterTree` and unsubscribe in `_ExitTree` with a method group: S/ItemsView.cs:151-161; S/SpellsView.cs:150-160; S/HubView.cs:119-121.

## Change
- `ViewTabs.Show(HubTab? tab)` sets visibility and the selected tab; Main calls it from every place the open view changes: list them first with `grep -n 'OpenView\|CloseViews\|Getpos\.\(Open\|Close\)' game/Scripts/Main.cs` and write the list under Comments.
- Keycaps (`LB`/`⇧Tab`, `RB`/`Tab`, Back) in a `ShowKeys()` run on `PadKeysChanged`.
- Delete `_Process`, `Current`, `_shown`, `_pad`.

## Proof
`-- hub`, `-- spells`, `-- sheet`, `-- getpos` (the tabs hide during getpos), `-- pad`; tests read `Tabs.Selected()`.
