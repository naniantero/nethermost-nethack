# 19 — Duplicates inside single HUD files

Status: resolved
Category: dup
Risk: low each; one commit per file is fine if the ticket grows (name them 19a, 19b… in the message)
Audit: hud-views-a #27, #28, #35, #36, #40; hud-views-b §2

## Sites and change
- S/HudButton.cs: the six box-state names as a fresh array at :247, :707, :740 (variants :168, :308, :350) → `static readonly string[] BoxStates`; the "duplicate each box, change margins" loop at :245-259, :707-718 → `EachBox(Button, Action<StyleBoxFlat>)`. Repeated literals `"hud_toggle_on"` (:122, :280), `"Keycap"` (:599, 613, 645, 683), `"keycap_inset"` (:443, :725) → consts like the other meta keys.
- S/HudTheme.cs:255-266 vs :336-349 (size, stylebox, material, Resized → size_px), again at S/HudButton.cs:215-219, :385-390 → `BindSize(Control, ShaderMaterial, string param, Vector2 fallback)`. :163-164 vs :170-171 frame numbers → shared private. :359-376 the two hover lambdas → one local. :410 vs :426 icon path.
- Compass material: S/HudButton.cs:372-378 = S/HubView.cs:92-98, shader loaded twice (S/HudButton.cs:361, S/HubView.cs:36) → `HudTheme.MakeCompassMaterial()` with a lazy shader like S/HudTheme.cs:197-204.
- S/RadialMenu.cs: pick centre :314-318 = :353-357; back-or-dismiss :267-270 = :362-365; release-pick :295-301 = :341-344; `(INNER + OUTER) / 2` at :223, :379, :451; label lookup :178, :184, :457 → `PickCenter()`, `BackOrDismiss()`, `ReleasePick()`, `MidRadius`, `LabelOf(k)`.
- S/TextPrompt.cs:142-144 = :199-201 Tab completion → `_Input` calls `Complete()`.
- S/HudText.cs:154 = :161 spacer.
- S/Vitals.cs: HP and Pw are the same code on twin fields (:341-375, :500-522) → a small private `Bar` class (material, label, lag, hold, flash; `Set(frac)`, `Tick(dt)`).
- S/ItemsView.cs:261-267 = :296-302 → `int RowOf(string letter)` (or `ItemsList.RowOf`, see ticket 02); `_classTabs.ToList().IndexOf(_class)` at :327, :353, :401 → `ClassIndex()`; "the selected item" at :318, :694, :779 → `SelectedItem`. Star state set twice per refresh (:704 and :779-780; S/SpellsView.cs:519 and :527-528): `ShowStar` split into text and key.
- S/SpellsView.cs:104 = :367 header end width → `Room()`.
- S/MainMenuView.cs:127, 148, 177 → `IndexOf(Choice)`.
- S/LevelInfo.cs:127-134 `AfterColon` = C/CharacterSheet.cs:118-122 `Value` → make the Core one public, use it.
- Page scroll factors S/MenuOverlay.cs:477-482 (0.8) vs S/MessageHistoryWindow.cs:135-138 (0.9, line step 40): name both as consts; unifying the values changes feel, leave them different.

## Proof
`-- menu`, `-- ring`, `-- hub`, `-- spells`, `-- settings`, `-- text`, `-- smoke`, `-- layout`, `-- door`. Vitals `Bar`: watch one HP drop and heal in the running game (lag, flash) or screenshot before/after with `HUD_SHOTS`.

## Added from audit/hud-cross.md 1.1, 1.3, 1.10, 1.13, 2.9, 2.10
- "A click beside closes" as its own lambda ×5: S/FavouritesView.cs:54-58, S/CharacterSheetView.cs:120-124, S/SettingsView.cs:35-39, S/MainMenuView.cs:66-70, S/HubView.cs:74-78; "is this a click or tap" in four spellings (S/MenuOverlay.cs:716-719, S/RadialMenu.cs:280, 306, the five above) → `HudButton.IsTap(InputEvent)` and `HudTheme.OnClickBeside(Control backdrop, Action back)`. The Left-button fix for Favourites and the sheet is ticket 29's; this helper carries it.
- Scroll-into-view: deferred and guarded at S/ItemsView.cs:652-657, S/SpellsView.cs:496-501; immediate at S/MenuOverlay.cs:567-568 → `HudTheme.ScrollTo(ScrollContainer, Control)`.
- Key → meaning written per view: accept = `Enter or KpEnter or Space` (S/KeyCursor.cs:105, S/FavouritesView.cs:214, S/MainMenuView.cs:229, S/HubView.cs:336, S/CharacterSheetView.cs:221, S/HintView.cs:178, S/Main.cs:806, 810, 884); arrow key → (dx, dy) (S/CharacterSheetView.cs:218-219, S/Main.cs:816-817, S/HubView.cs:332-335, S/ItemsView.cs:434-437, S/MenuOverlay.cs:471-476); D-pad button → direction (S/HubView.cs:348-351, S/Main.cs:1754-1757, S/SettingsView.cs:129-130, S/MainMenuView.cs:242-243) → `PadInput.IsAccept(InputEventKey)`, `PadInput.Dir(Key)`, `PadInput.Dir(JoyButton)`. Items and Spells take Enter without Space today (decision 9 in ticket 52): keep that.
- Cancelling the text prompt twice: S/Main.cs:1764-1766 and S/TextPrompt.cs:137-139 → public `TextPrompt.Cancel()`.
- "Ⓐ presses the focused line": S/Main.cs:1189-1190 presses whatever Button has GUI focus → `Here.PressFocused()` (the panel checks the focus owner is one of its own rows).

## Comments
- 19a (HudButton, HudTheme, compass): `BoxStates` + `EachBox`, `ToggleMeta`/`KeycapName`/`KeycapInsetMeta` consts,
  `ApplyLargeFrame` (dialog and view frames), `BindSize` at HudTheme's two sites, one `Hover` local, `IconPath`,
  `HudTheme.MakeCompassMaterial` (lazy `CompassShader`) for the Hub and the Hub button. Left: HudButton's mark and compass
  resize handlers (:215, :385) aren't the same code as `BindSize` (no >1 guard; the compass sets `size` and `rose_r`); the
  four-state arrays (:174, :362) are other lists. Proof: core 154, build 0 errors, mesh 204, level 160, parser 26, menu 16,
  ring 8, hub 69, settings 55, layout 75, text 33, spells 20.
- 19b (single-file duplicates): RadialMenu `PickCenter`, `BackOrDismiss`, `ReleasePick`, `MidRadius`, `LabelOf`; TextPrompt's
  Esc and Tab call `Cancel()`/`Complete()`, Main's pad B calls `TextInput.Cancel()`; HudText `HintGap`; Vitals' HP and Pw
  are two `Bar`s (proved by a throwaway probe: the bars' shader params through a drop, heal, Pw drop/heal and low-HP pulse,
  30 frames each, identical before and after); ItemsView `RowOf`, `ClassIndex`, `SelectedItem`; MainMenuView `IndexOf`;
  LevelInfo uses the Core's `CharacterSheet.FieldValue` (public, Core test; the bridge trims status fields and NetHack writes
  one colon, so `AfterColon`'s second-colon case never came up); MenuOverlay and history page/line steps named (values kept).
- Skipped in 19b: ShowStar's text/key split (ShowKeys also refreshes the text when called alone; SetKey returns early on an
  unchanged key); SpellsView `Room()` at the header rebuild (that site leaves out the scrollbar width, so calling Room()
  would change it while the bar shows).
- 19b proof: core 155 (+1), build 0 errors, mesh 204, level 160, parser 26, menu 16, ring 8, hub 69, spells 20, settings 55,
  text 33, smoke 24, layout 75, door 10.
- 19c (hud-cross additions): `HudTheme.OnClickBeside` (left press) at Settings, Main menu, Hub; `HudTheme.ScrollToLater` at
  Items and Spells; `PadInput.IsAccept(Key)`, `Dir(Key)`, `Dir(JoyButton)` at the sheet, Favourites, Hub, Main menu, KeyCursor,
  HintView, Items, MenuOverlay and Main's map, Here and text-prompt keys; `HerePanel.PressFocused()` takes Main's
  focus-owner press as it was (no own-row check: that would change what Ⓐ does when focus is elsewhere).
- Left in 19c: Favourites' and the sheet's click-beside react to any button or touch today; ticket 29 makes them left-only
  with `OnClickBeside` (noted there). `HudButton.IsTap`: only MenuOverlay's row input has that shape (RadialMenu's two
  differ), so no helper. MenuOverlay scrolls at once, Items/Spells deferred: kept apart. The sheet's own press-focused
  (CharacterSheetView ~:240) is ticket 29's `ContextList.PressFocused()`.
- 19c proof: core 155, build 0 errors, mesh 204, level 160, parser 26, menu 16, ring 8, hub 69, settings 55, sheet 28,
  favs 26, hints 16, pad 23, text 33, spells 20, smoke 24 (flaked once on ", picks up", green on rerun).
