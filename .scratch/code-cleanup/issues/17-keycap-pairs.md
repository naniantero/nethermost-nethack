# 17 — Back and Confirm keycaps from one place

Status: ready-for-agent
Category: dup
Risk: low
Audit: hud-views-a #42; hud-views-b §2 (Back/Cancel keycap), §3 (pad thresholds)

## Sites
- `pad ? "Ⓑ" : "Esc"`: S/ItemsView.cs:778; S/SpellsView.cs:525; S/FavouritesView.cs:388; S/SettingsView.cs:79; S/ViewTabs.cs:120; S/GetposView.cs:75; S/MenuOverlay.cs:81-82; S/HerePanel.cs:285.
- `pad ? "Ⓐ" : "Enter"`: S/HintView.cs:161; S/SpellsView.cs:526. `"Ⓨ" : "*"`: S/ItemsView.cs:762.

## Canonical
docs/design-system.md: `HudButton.PadKeys` is the one source for keycaps and hint words.

## Change
`HudButton.BackKey()`, `ConfirmKey()`, `StarKey()` beside `PadKeys()` (S/HudButton.cs:553), each returning the string for the device last used; every site calls them.
Pad threshold literals `0.5f` at S/TextPrompt.cs:208, S/HudButton.cs:572, S/HudTip.cs:106, S/Main.cs:737 → `PadInput.TriggerHeldAt` (S/PadInput.cs:11).

## Proof
`-- hub`, `-- spells`, `-- favs`, `-- settings`, `-- pad`, `-- hints`, `-- getpos`, `-- menu` (several assert button texts by keycap prefix).

## Added from audit/hud-cross.md 1.6, 1.7
- The Hub views' hint tail is typed four times with drifting punctuation: `"{LB/RB}: view  ·  {Ⓑ} back to the game"` / `"{Tab}: next view  ·  {Esc}: back to the game"` at S/ItemsView.cs:790-791, S/SpellsView.cs:532-536, S/CharacterSheetView.cs:64-65, S/MapScreen.cs:59-60 → `ViewTabs.HintTail(bool pad)`; the separator `"  ·  "` → `HudText.JoinHints(params string[])`. Keep each view's words as they are today (`{Esc}: back` vs `{Esc} back` differ between views: aligning them is a wording change, note it under Comments for the developer).
- S/TextPrompt.cs:111, 164-166: the one hint that doesn't follow the device (no `PadKeysChanged` subscription) → subscribe in `_EnterTree`/`_ExitTree`, pick the wording by `KeyboardShown()` (:90).
