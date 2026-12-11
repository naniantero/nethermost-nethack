# 28 — ViewTabs listens instead of polling

Status: resolved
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

## Comments
- Not a `Show` call at each open/close site: the views also close themselves (ItemsView/SpellsView `Back()`,
  the sheet's verb pick), which Main never sees. Main joins `VisibilityChanged` of the five layers that feed the bar
  (Items, Spells, Sheet, MapScreen, Getpos) to `ShowTabs()` → `Tabs.Show(Getpos.IsOpen() ? null : OpenViewTab())`.
  Paths checked (all change one of those `Visible`s): `OpenView`, `CloseViews`, `ToggleMap`/`CloseMap`, `OpenSheet`
  (Core's Ctrl-X answer), `Getpos.Open/Close` in ShowQuestions, `Items/Spells.Ask` (ShowQuestions closes a browsing
  view first) and `EndAsk`; each view sets `_ask` before `Visible`. Godot emits the signal synchronously, so the bar
  follows in the same call, not on the next frame.
- `_shown` stays: `Selected()` reads it (same as `Visible ? _shown : null`, since only `Show` sets `Visible`).
- Keycaps in `ShowKeys()` on `PadKeysChanged`, also run once in `_EnterTree`.
- Proof: build 0 errors, fast suites green, hub 69, spells 20, sheet 28, getpos 17, pad 23 (`Tabs.Selected()` checks in
  hub and spells). No test opens getpos over a Hub view; the getpos rule is the same expression as before.
