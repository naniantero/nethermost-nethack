# 17 — Back and Confirm keycaps from one place

Status: resolved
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

## Comments
- `HudButton.BackKey()` (9 sites), `ConfirmKey()` (Spells, HintView's note), `StarKey()` (Items). Every site's old flag was
  `HudButton.PadKeys()`. Left as they are, not Back/Confirm pairs: GetposView's Confirm (`Ⓐ`/`.`), MenuOverlay's OK
  (`Start`/`Enter`), HintView's and HerePanel's pad-only keys (`Ⓐ`/"").
- The four 0.5 pad thresholds use `PadInput.TriggerHeldAt` (operators kept: `>` in HudButton, `>=` elsewhere); its summary now
  says it covers a stick too. Name kept as the ticket gave it.
- `ViewTabs.HintTail(pad, closeKey)` + `HudText.JoinHints` for the four Hub views' tails; all 10 strings checked
  character-identical. Other hand-typed `"  ·  "` separators remain (ItemsView/SpellsView prompt hints, Favourites, Hub,
  Main menu, TextPrompt): a follow-up, not this ticket.
- TextPrompt `PadKeysChanged`: not done. Picking the wording by `KeyboardShown()` is a no-op (the pad wording is set in
  `ShowKeyboard()` and the keyboard never hides while the prompt is open); picking it by `PadKeys()` would show the pad hint
  with the keyboard hidden, a visible change. Wontfix unless the developer wants the latter.
- For the developer (wording, left as is): the tail reads "{Ⓑ} back to the game" on the pad but "{Esc}: back to the game" on
  keys; the Hub says "{Esc} back to the game"; Favourites "{Esc}: back" where Items and Spells say "{Esc} cancels".
- design-system.md names the new helpers.
- Proof: core 154, build 0 errors, mesh 204, level 160, parser 26, menu 16, ring 8, hub 69, spells 20, favs 26, settings 55,
  pad 23, hints 16, getpos 17, sheet 28, text 33.
