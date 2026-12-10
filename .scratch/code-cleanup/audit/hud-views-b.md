# Audit: HUD views B (read-only)

Scope read whole: HudButton, HudTheme, HudText, HudTip, MenuOverlay, RadialMenu, TextPrompt, HerePanel, HintView, Minimap, MapScreen, MessageLog, MessageHistoryWindow, GetposView, KeyCursor, PadInput, Vitals, TileTip, LevelInfo, WindowFit, HeroHpBar (`game/Scripts/`), and `game/Shaders/hud_*.gdshader` (all 8). Paths below are relative to `game/Scripts/` unless they start with `game/` or `dotnet/`.

Verification: repo-wide grep over `game` + `dotnet` (`*.cs`, `*.tscn`, `*.gd`, `*.gdshader`, excluding `bin/obj/.godot`). "No users" means no match outside the definition. Nothing was built or run.

Item format: `[kind] file:line — what — evidence — fix — risk / test`.

## 1. Dead code

- [dead] HudTheme.cs:101 `DimFull` — no users — only its definition matches (design doc also says unused) — delete, and its mention in docs/design-system.md:77 — low / no test.
- [dead] HudTheme.cs:22 `ManaBlue` — no users — only the definition and the comment at :39 match — delete (fix the comment at :39) — low / no test.
- [dead] HudTheme.cs:28,30 `BucUncursed`, `BucUnknown` — no users — definition only (`BucBlessed`/`BucCursed` are used by ItemText.cs) — delete or wire into `ItemText.BucTextColor` — low / no test.
- [dead] HudTheme.cs:81 `GlyphSlot` — no users — definition only; doc line 34 still describes it — delete, or use it where the doc says — low / no test.
- [dead] HudText.cs:27,49 `TextRole.Count` — no users — only the enum member and its `Size` arm match — delete both (doc table row too) — low / no test.
- [dead] HudButton.cs:738-750 `SetPadding` — no callers — only the definition and the comment at :164 match — delete; `CopyMargins` stays (still keeps key-room margins) — low / no test.
- [dead] MenuOverlay.cs:37 `PICKED` — no users — definition only — delete — low.
- [dead] MenuOverlay.cs:33-35 `pick_none/pick_one/pick_any`; :239 `apply`; :414 `is_open`; :417-418 `IsGrid`/`is_grid`; :421-422 `Columns`/`columns`; :433 `lines`; :519 `handle_key`; :551 `move_cursor`; :706 `press_cursor`; :709 `confirm`; :712 `cancel` — no callers — grep for `.name(` and `"name"` finds none; `game/Tests/_restyle_shot.gd` calls PascalCase `Apply`/`MoveCursor` and reads `_rows` — delete the snake_case wrappers and `IsGrid`/`Columns` — low / MenuKeysTest, SmokeTest use the PascalCase API.
- [dead] MenuOverlay.cs:41-42 public `_how`, `_items` — never read outside the class — make private fields. `_selected` (:43) and `_cursor` (:45) are read only by MenuKeysTest; `_rows` (:44) only by `_restyle_shot.gd` — low.
- [dead] RadialMenu.cs:137 `is_open`; :160-161 `open` (also drops the `numbers` argument); :171 `close`; :182 `labels`; :184-185 `Hovered`/`hovered`; :225 `entry_point` — no callers — delete — low / RingKeysTest, DoorTest, SmokeTest use `Labels()`/`EntryPoint()`.
- [dead] RadialMenu.cs:71 public `_center`; :31-35 public `INNER/OUTER/GAP/DWELL/STILL`; :42 public `CommandIcons` — no users outside RadialMenu.cs — make private — low.
- [dead] MessageLog.cs:20 `max_lines`; :122 `apply`; :138 `lines`; :141 `prompt_text` — no callers — delete. `HOLD`/`FADE` (:17-18) public, used only inside — low.
- [dead] TileTip.cs:60 `hover`; :70 `hide_tip`; :76 `shown` — no callers — delete. `DELAY`, `OFFSET`, public `_panel` (:13-16) have no outside users — make private — low.
- [dead] HeroHpBar.cs:20 `fill`; :52 `width`; :53 `hp_color`; :62 `set_hp`; :72 `place` — no callers — delete. `Fill`, `GREEN/YELLOW/RED`, `WIDTH/HEIGHT/GAP`, `HpColor` have no outside users — make private — low.
- [dead] LevelInfo.cs:113 `apply`; :119 `values` — no callers — delete — low.
- [dead] Vitals.cs:388-392 `frame_color`, `text_color`, `kind_color`, `icon_kind`; :381-386 `KindColorsDict` (only feeds `kind_color`); :409 `text_label`; :485 `apply`; :602 `hp_fraction`; :605 `hp_text`; :611 `pw_fraction`; :614 `pw_text`; :616-617 `Level`/`level`; :619-620 `XpFraction`/`xp_fraction`; :625,636 `Icons`/`icons` — no callers — delete (`HpText` is used by SmokeTest, keep) — low.
- [dead] Vitals.cs:35-57 `Glyphs` — every key also has an `IconNames` entry (:132-158) and every `cond_*.svg` exists in `game/Assets/Icons`, so the glyph branch at :579 only ever takes the two-letter fallback — delete `Glyphs`, keep the fallback — low / HudLayoutTest hovers an icon.
- [dead] Vitals.cs:175,632 `!c.IsQueuedForDeletion()` — children are `RemoveChild`'d before `QueueFree` (:540), so none can be queued — drop the checks — low.
- [dead] HudTip.cs:34,47-48 `Place(..., Rect2 under)` and HoverTip.cs(HudTip.cs):70 `Rule`'s `Under` — the only `Rule` (Main.cs:229) always returns `new Rect2()`, and `Place` has one caller (:179) — drop the parameter and the tuple's second half; comment at :31-32 is stale — low / HudLayoutTest.
- [dead] GetposView.cs:71-72 — null check on get-only properties set in the constructor, which always runs before `_EnterTree` — remove — low.
- [dead] HintView.cs:82 — `_dim.SetAnchorsPreset(FullRect)`; `HudTheme.Dim` already sets anchors and offsets (HudTheme.cs:114) — remove — low.
- [dead] HerePanel.cs:260 — `MouseFilter = Ignore` on a label `HudText.Make` already made Ignore (HudText.cs:65) — remove — low.
- [dead] MessageHistoryWindow.cs:42 — `Position = Vector2.Zero` then overridden by the anchors preset — remove — low.
- [dead] KeyCursor.cs:58 `Shown` — no users. `Set` (:22) is only called by the constructor — delete `Shown`, make `Set` private — low.
- [dead] PadInput.cs:8 `DeadZone` — no outside users. `Device`, `Dpad` only used inside — make private — low.
- [dead] Minimap.cs:16-26 MinimapView palette statics, :63 `TileAtLocal` — public, used only in Minimap.cs — make private — low.
- [dead] MessageHistoryWindow.cs:16 `WIDTH`, :32 `KindColor` — public, used only inside (but see the MessageLog item in section 3, which should start using `KindColor`).
- [dead] HudButton.cs:287 `CursorFrame` — public, used only in HudButton.cs; design doc line 101 says MenuOverlay uses `HudButton.CursorFrame(x, y)`, which no longer exists — make private, fix the doc — low.
- [dead, tests only] HudButton.cs:239 `MarkLineShown`, :243 `Marked` (HubTest, SettingsTest); HintView.cs:94 `NoteOpen` (HintsTest); LevelInfo.cs:14-20,101-107 the `"dlvl"` value (only SmokeTest.cs:90 reads it; no label shows it); MessageHistoryWindow.cs:109 `Texts` (TextInputTest); MapScreen.cs:70 `ShownTip` (PadTest).
- [dead] game/Shaders/hud_bar.gdshader — now only the XP bar uses it (`MakeBarMaterial` has one caller, Vitals.cs:318). For that caller `mirror_x`, `pulse_strength`, `heal_flash` are always 0 and `lag_ratio` always equals `fill_ratio` (Vitals.cs:324-325,535-536), and `lag_color` is never set: lines 9,12,14,15,18 (mirror),32-37,64-74 never take effect. Header comment "(HP / Pw / XP)" and HudTheme.cs:270 are stale — strip to a plain fill, or keep and fix the comments — low / no test.
- [dead] game/Shaders/hud_glass_bar.gdshader:24,106-108 `gloss` — only ever set to 0.0 (HudTheme.cs:313). Uniforms never set from code: `glass_tint` (:16), `glass_alpha` (:20), `shadow_strength` (:27), `lag_color` (:17) — remove `gloss` and its spot; the others are defaults-as-tunables — low.
- [dead] Uniforms never set from code, defaults only: hud_panel `grain_strength`; hud_tab `glow_alpha`, `pip_px`; hud_compass `lab_glow`, `rule_dy`, `rule_w`; hud_blur `lod`, `dim`, `desaturate`, `warm`; hud_slot `bg_top`, `bg_bottom`, `hover_gold`; hud_radial all eight colours — not removable as such; see section 3 for the colour ones.
- [dead] MinimapMarkerKind.Feature — Minimap.cs:133-134 draws nothing for it; the Core produces it (dotnet/NetHack3D.Core/MinimapModel.cs:23,100, "no marker of its own") — intended, but the model builds markers the only view discards — low.

Stale comments:
- HudTheme.cs:57,63,80,88,93; HudText.cs:20; HudTip.cs:69; HudButton.cs:331; MenuOverlay.cs:38,409; Minimap.cs:170 — refer to the removed pack column / pack tiles (GLOSSARY.md:89 lists "pack column" under Avoid).
- HudTheme.cs:67 "game menu" and LevelInfo.cs:7 "beside the Menu button" — there is no Main menu button on the HUD (design doc line 123).
- HudTheme.cs:100 — "menus, settings, text prompt": Settings blurs now.
- HudTheme.cs:103 — trailing comment "full-screen views: the Hub and its views" sits on `OverViewOutlineColor`, belongs nowhere.
- HudButton.cs:776-777 — two stacked `<summary>` tags on `RowInset`; the first ("A box padded for `kind`…") belongs to `Box` at :780.
- HintView.cs:173 — "Notes the device last used… Never takes the event": it does neither (HudButton.NoteDevice notes it; :181 takes the event).
- GetposView.cs:8,147 — "a bronze frame": it draws `CursorGold` (:172).
- MapScreen.cs:8 — "over the dimmed world": it blurs (:30).
- Vitals.cs:12 — "bronze frames, gradient fills": the bars are glass tubes.
- HudText.cs:8,24 — Title "dialog or popover title" (popovers use Subtitle); Caption "a key… an F-key" (keys are keycaps).

## 2. Duplicate code

- [dup] Article stripping, three regexes: MenuOverlay.cs:410-411 `NoArticle` (also called from HerePanel.cs:266); ItemText.cs:15 `ArticleRegex`; dotnet/NetHack3D.Core/ItemsList.cs:33 `Article` — canonical: the Core's (expose `ItemsList.NoArticle`, forward from `ItemText` beside `Capitalise`, ItemText.cs:87) — low / ItemsList tests, MenuKeysTest.
- [dup] Tile tip text: MapScreen.cs:146-155 `TileTipText` vs Main.cs:1000-1007 (same IsPlain + Describe + Hint join; Main adds a "🖱 right: " prefix and `_skills.Ready`) — canonical: one Core function on `TileCommands` with an optional prefix — low / PadTest, TileCommandsTests.
- [dup] Rest-then-show tip timers: HudTip.cs:113-169 (HoverTip, `Delay` 0.5), MapScreen.cs:139-181 (`TipDelay` 0.5, `_rest`, `HideTip`), TileTip.cs:39-89 (`DELAY` 0.3, `_wait`) — canonical: HoverTip's; MapScreen could hand its cursor rect to a shared helper — med / PadTest, HudLayoutTest.
- [dup] Keep-on-screen clamp: HudTip.cs:53-55, MapScreen.cs:194-196, TileTip.cs:96-98, HintView.cs:219-220 (8 px margin), FavouritesView.cs:408 — canonical: a `HudTip.KeepOnScreen(size, at, view, margin)` — low.
- [dup] Clear a container's children (`foreach GetChildren → RemoveChild → QueueFree`): HudText.cs:131-135; TextPrompt.cs:239-243,328-332; HerePanel.cs:84-88,239-243,278-282; MessageHistoryWindow.cs:145-149; Vitals.cs:538-542; outside: FavouritesView.cs:257, ContextList.cs:39, ItemsView.cs:487,511,686, SpellsView.cs:393, CharacterSheetView.cs:429. MenuOverlay.cs:207-208 is the odd one (QueueFree without RemoveChild, see section 4) — canonical: one helper, e.g. `HudTheme.Clear(Node)` — low.
- [dup] Back/Cancel keycap `pad ? "Ⓑ" : "Esc"`: GetposView.cs:75, MenuOverlay.cs:81,82, HerePanel.cs:285; outside: SpellsView.cs:525, FavouritesView.cs:388, ItemsView.cs:778, SettingsView.cs:79, ViewTabs.cs:120. Confirm `pad ? "Ⓐ" : "Enter"`: HintView.cs:161, SpellsView.cs:526 — canonical: `HudButton.BackKey()` / `ConfirmKey()` beside `PadKeys()` — low.
- [dup] HudButton.cs — the six box-state names as a fresh array: :247, :707, :740 (and :308, :168, :350 variants); the "duplicate each box and change margins" loop three times: :245-259 `CopyMargins`, :707-718 `KeyRoom`, :740-749 `SetPadding` — canonical: one `static readonly string[] BoxStates` and one `EachBox(Button, Action<StyleBoxFlat>)` — low / HubTest, SettingsTest.
- [dup] HudTheme.cs:255-266 vs :336-349 — "initial size, stylebox, material, Resized → size_px" in `ApplyPanelShader` and `ApplySlotShader`; hand-rolled again at HudButton.cs:215-219 (mark) and :385-390 (compass) — canonical: one `BindSize(Control, ShaderMaterial, string param, Vector2 fallback)` — low.
- [dup] HudTheme.cs:163-164 vs :170-171 — `ApplyDialogFrame` and `ApplyViewFrame` repeat the same four numbers — have the view frame call a shared private with the fill — low.
- [dup] HudTheme.cs:359-367 vs :368-376 — the two hover lambdas in `AttachSlotJuice` differ only in target and time — one local `Hover(float to, double secs)` — low.
- [dup] HudTheme.cs:410 vs :426 — icon path built twice in the two `LoadIcon` overloads — low.
- [dup] Compass material palette: HudButton.cs:372-378 vs HubView.cs:92-98 (same six parameters), and the shader loaded twice (HudButton.cs:361, HubView.cs:36) — canonical: `HudTheme.MakeCompassMaterial()` — low / HubTest.
- [dup] Vitals.cs:341-350 vs :352-361 (lag), :363-368 vs :370-375 (flash), :500-510 vs :512-522 (DrawValues) — HP and Pw are the same code on twin fields (`_hpLag/_pwLag`, `_hpLagHold/_pwLagHold`, `_hpHealFlash/_pwHealFlash`, `_hpMat/_pwMat`) — a small `Bar` class (material, label, lag, hold, flash; `Set(frac)`, `Tick(dt)`) — med / SmokeTest, HudLayoutTest.
- [dup] Vitals.cs:650-651 vs LevelInfo.cs:121-122 — identical `GetString(Dictionary, key)` — goes away with the typed Snapshot (section 3).
- [dup] LevelInfo.cs:127-134 `AfterColon` vs dotnet/NetHack3D.Core/CharacterSheet.cs:118-122 `Value` — same "field after its colon" — canonical: the Core's, made public — low.
- [dup] RadialMenu.cs:314-318 vs :353-357 (pick the centre entry); :267-270 vs :362-365 (back or dismiss); :295-301 vs :341-344 (release picks the aimed entry); `(INNER + OUTER) / 2` at :223,:379,:451; `_entries[k].AsGodotDictionary()["label"].AsString()` at :178,:184,:457 — private helpers `PickCenter()`, `BackOrDismiss()`, `ReleasePick()`, `MidRadius`, `LabelOf(k)` — low / RingKeysTest, DoorTest.
- [dup] TextPrompt.cs:142-144 vs :199-201 — Tab completion written twice; `_Input` should call `Complete()` — low / TextInputTest.
- [dup] HudText.cs:154 vs :161 — the same spacer `Control` built twice in `SetKeycapHint` — low.
- [dup] MenuOverlay.cs — `_items[i].AsGodotDictionary()["selectable"].AsBool()` at :102,:255,:262,:301,:329,:439,:498,:510,:543,:546,:598,:724,:795 — goes away with typed `MenuLine` (section 3), else a `Selectable(i)` helper — low.
- [dup] Page scroll: MenuOverlay.cs:477-482 (0.8 of the view) vs MessageHistoryWindow.cs:137-138 (0.9 of the page), line step 40 at :135-136 — one shared constant/helper — low.
- [dup] Four identical `_MakeCustomTooltip` one-liners HudTip.cs:186,192,198,204 plus Minimap.cs:14 — inherent to C#; leave.
- [dup, GLSL] `hash21`: hud_panel.gdshader:14-18 = hud_radial.gdshader:22-26. `sd_rounded_box`: hud_panel.gdshader:20-23 = hud_slot.gdshader:17-20. Bronze bevel three-stop mix: hud_panel.gdshader:55-56 = hud_radial.gdshader:52-53. Liquid (two-wave shimmer, meniscus, heartbeat, heal flash): hud_bar.gdshader:42-74 ≈ hud_glass_bar.gdshader:69-83 — canonical: a `hud_common.gdshaderinc` (none exists in `game/Shaders` yet) — low; visual check only.

## 3. A pattern already exists elsewhere

- [existing-pattern] Typed Snapshot bypassed. `SnapshotParser` (Bridge/SnapshotParser.cs:31-46) already gives `Snapshot.Hp/HpMax/Status/StatusInfo/Conditions/Messages/Prompt/Menu` (dotnet/NetHack3D.Core/Snapshot.cs:63-81, `MenuData`/`MenuLine` :31-40), and HerePanel, Minimap, MapScreen take it. Still on the raw Godot `Dictionary`: Vitals.cs:436-483 (regex `ParseInt` :644 on "hp"/"hpmax" although `Snapshot.Hp/HpMax` exist), LevelInfo.cs:92-111, MessageLog.cs:110-120, MenuOverlay.cs:178-237 (and every `_items[i].AsGodotDictionary()` after). Main passes both (Main.cs:478,480,505,633) — fix: `Apply(Snapshot)` on each, one at a time — med / SmokeTest, MenuKeysTest (builds raw dictionaries), `_restyle_shot.gd` (calls `Menu.Apply` with a raw dict).
- [existing-pattern] MessageLog.cs:147-151 — tints a line by `text.Contains("hit"/"miss"/"kill"/"bite")` and `StartsWith("You see here")`, while `MessageHistory.KindOf` (dotnet/NetHack3D.Core/MessageHistory.cs:37-44, word-bounded regexes, tested in MessageHistoryTests.cs:39) classifies the same line one statement earlier (:145), and `MessageHistoryWindow.KindColor` (MessageHistoryWindow.cs:32) has the colours. The substring test also tints "white", "dismiss", "skill" as combat, and the log's two colours (:148,:150) differ from the history's (:18-19) — fix: `KindColor(MessageHistory.KindOf(text))` — low / MessageHistoryTests covers the Core side; no view test on colour.
- [existing-pattern] MessageLog.cs:192-202 `Style` — hand-rolled over-the-view label (outline 4, its own outline colour, a shadow) where the design doc (line 56) names `Vitals.TextLabel` (Vitals.cs:398-407) with `HudTheme.OverViewOutline`/`OverViewOutlineColor`. `TextLabel` has no caller outside Vitals.cs — fix: use it, or decide the log's shadow is the look and add it to the helper — low; visible change.
- [existing-pattern] RadialMenu.cs:452,476,492 — outline `4` and `new Color(0.02f, 0.015f, 0.01f, 0.92f)` instead of `HudTheme.OverViewOutline` / `OverViewOutlineColor` (HudTheme.cs:102-103) — low.
- [existing-pattern] MapScreen.cs:184-197 `PlaceTip` — re-implements `HudTip.Place` (HudTip.cs:34-56); with `thing = Rect2(c - half, 2 * half)` the result is the same — call it — low / PadTest.
- [existing-pattern] TileTip.cs:23-33,91-99 — builds its own popover with one `Body` label and sits at the pointer + (16,16), where the doc (line 79-81) says tips are `HudTip.Panel` (first line `Subtitle`) placed by `HudTip.Place`, never on the thing — unverified whether the pointer tip is a deliberate exception — med; product decision.
- [existing-pattern] MenuOverlay.cs:46,572-625 — own footer cursor (`_foot`, `Footer`, `FooterAt`, `FrameFooter`, `StepCursor`, `HideCursor`, PointerLast at :234) duplicating `KeyCursor` (KeyCursor.cs: Step, Hide, Open, Press), which only SettingsView and HerePanel use — fix: KeyCursor for the footer, the line cursor stays (tiles are not Buttons) — med / MenuKeysTest covers Tab order closely.
- [existing-pattern] GetposView.cs:137 — `char.ToUpperInvariant(text[0]) + text[1..]` instead of `ItemText.Capitalise` (ItemText.cs:87) — low / GetposTest reads `InfoText()`.
- [existing-pattern] GetposView.cs:171 `new Color(1f, 0.82f, 0.4f, 0.18f)` is `new Color(HudTheme.CursorGold, 0.18f)`; :172 takes the colour from `MinimapView.CursorColor` (Minimap.cs:27, an alias of `HudTheme.CursorGold`) — use the token directly, delete the alias — low.
- [existing-pattern] MenuOverlay.cs:401 — literal `1.5f` for the tile's border where `HudTheme.SlotBorder` is used six lines up (:395) — low.
- [existing-pattern] MenuOverlay.cs:295 — `- 32.0f` is `2 * HudTheme.DialogPad` — low.
- [existing-pattern] Pad thresholds as literals: TextPrompt.cs:208 (`const float at = 0.5f`), HudButton.cs:572, HudTip.cs:106, where `PadInput.TriggerHeldAt` (PadInput.cs:11) exists (Main.cs:1736 uses it) — low.
- [existing-pattern] `MapConstants.PosMod` (MenuOverlay.cs:542,606; RadialMenu.cs:235) vs `Mathf.PosMod` (KeyCursor.cs:74, TextPrompt.cs:297, MessageHistoryWindow.cs:122) — pick one in views — low.
- [existing-pattern] Main.cs:615,626 — `Menu.Apply(new Dictionary())` to close the menu, because `MenuOverlay.Close` (MenuOverlay.cs:772) is private — make `Close()` public — low / MenuKeysTest.
- [existing-pattern] TextPrompt.cs:256-289 — on-screen keys with a hand-built StyleBox and raw colours (:263,:271); the hot key is a third cursor look beside `HudButton.CursorFrame` (HudButton.cs:287) — reuse the cursor frame for the hot key — low; visible change.
- [existing-pattern] Shader colours not fed from HudTheme: hud_radial.gdshader:13-20 (`bronze_bright` 0.88/0.72/0.44 and `gold_accent` 1.0/0.86/0.48 differ from `BronzeBright`/`GoldAccent`), hud_slot.gdshader:9 (`hover_gold` 0.95/0.80/0.44 matches no token); never set from RadialMenu.cs:105-109 or HudTheme.cs:327-334. The compass shows the pattern (HudButton.cs:373-378) — set them from HudTheme — low; slight colour shift.
- [existing-pattern] Shader loading, three styles: lazy properties HudTheme.cs:197-204, eager statics HudTheme.cs:118 / HudButton.cs:151,361 / HubView.cs:36, per instance RadialMenu.cs:104 — canonical: HudTheme — low.
- [existing-pattern] Raw `new Color(...)` in HUD code without a token (doc line 83): Vitals.cs:27-29,252-255,320-322,424,557,592; MessageLog.cs:148,150,197,199; MessageHistoryWindow.cs:18-19; Minimap.cs:16-26,146; HeroHpBar.cs:15-17,28; TextPrompt.cs:263,271; RadialMenu.cs:452; LevelInfo.cs:47; GetposView.cs:171 — add tokens (bar fills, message kinds, map palette) — low each, many sites.

## 4. Bad patterns

- [bad] Vitals.cs:229-231 with HudTheme.cs:246,262-266 — `DiamondFrame` calls `ApplyPanelShader` on the same `_diamond` on every `SetCanEnhance` change (:211); each call makes a new material and adds another `Resized` lambda that is never removed, so handlers and dead materials pile up — fix: keep the material from the first call and only set `frame_mid`/`frame_bright` — low / SkillTest toggles it.
- [bad] Vitals.cs:538-544 — `DrawValues` frees and rebuilds every status icon tile on every Snapshot, changed or not: a new TipPanel, ShaderMaterial and Resized closure per icon per turn, and the deadly pulse tween (:587-597) restarts each turn — fix: rebuild only when the list of names changes — low / HudLayoutTest.
- [bad] MenuOverlay.cs:207-208 with :321 — old rows are `QueueFree`'d without `RemoveChild`, so they are still children while the new menu is built; `Section()` then sees `_list.GetChildCount() > 1` for the first section and adds a `GroupGap` that isn't there (grid menus opened while a previous menu's rows are pending). HerePanel.cs:241 notes the same trap and removes first — fix: RemoveChild before QueueFree — low / MenuKeysTest does not check the height.
- [bad] MessageHistoryWindow.cs:175-182 — `async void ScrollToEnd` awaits two frames and then touches `_list`/`_scroll`; nothing guards the window being closed or freed in between, and an exception in `async void` is unobserved — fix: `IsInstanceValid(this) && Visible` after each await, or a one-shot deferred call — low / TextInputTest opens the history.
- [bad] Logic that belongs in the Core:
  - Vitals.cs:63-105 `IconDefs` (what each condition means, how urgent), :132-158 `IconNames`, :25-30 `KindColors`, :472 `"Not Hungry"` — three tables keyed by the Core's status words, in a view, untested — move kind + tip to a Core `Conditions` table with a typed record; the view keeps icon and colour — med.
  - Vitals.cs:441-459,644-648 and LevelInfo.cs:97-100,127-134 — parsing "HP:9", "(16)", "AC:-3" — Core.
  - Vitals.cs:527 — low-HP threshold 0.30 — Core or a named constant.
  - MenuOverlay.cs:639-693 `GridStep` and :525-549 `MoveCursor` — pure cursor arithmetic (as `GetposCursor`, `HubNav` are in the Core) — Core `MenuCursor`, unit-testable — med / MenuKeysTest.
  - MenuOverlay.cs:89-118 `ShowHint` — builds the hint sentence from the menu's letters — Core.
  - RadialMenu.cs:42-69 `CommandIcons`/`ExtraIcons` — icon per command by its English label; :420-421 strips "…" off a label — an icon key on the entry (`TileCommands`/`CommandEntry`) instead of label matching — med.
  - TextPrompt.cs:108,134,164,197,284,307,320 — `Kind == "ext_cmd"` seven times; the Core has it only as a string (Snapshot.cs:43-46) — an `IsExtCommand` on `TextInputRequest` — low / TextInputTest.
  - MessageLog.cs:28-30 — the game's `MessageHistory` is owned by the fading log view (`ClearHistory`, Main.cs reads `Messages.History`) — Main or a model should own it — low.
- [bad] Mixed responsibilities in HudButton.cs:
  - Fonts `SerifFont`/`DisplayFont`/`KeyFont` (:27-59,:419-424) — used by HudText, MessageLog, RadialMenu, Minimap, Vitals, LevelInfo, TextPrompt, ItemTile, ItemsView, SpellsView, FavouritesView — belong in HudTheme (or a `HudFonts`).
  - Input device state `PadKeys`, `PadKeysChanged`, `PointerLast`, `PointerUsed`, `NoteDevice` (:553-588) — about 20 files use it — belongs in PadInput (or an `InputDevice` class).
  - Keycaps (:411-548,:590-735, about 280 lines) — a `HudKeycap` class.
  Each is a mechanical rename across many files — med; do one per commit.
- [bad] Vitals.cs:398-407 `TextLabel` — the HUD's "text over the 3D view" label lives in Vitals (HudTheme.cs:71 and HudText.cs:34 point at it) — move to `HudText` (e.g. `HudText.OverView(px, colour)`), update design doc line 56 — low.
- [bad] MenuOverlay.NoArticle (MenuOverlay.cs:410) used by HerePanel.cs:266 — a view's static used as a text helper by another view — see section 2.
- [bad] God methods: Vitals.cs:233-334 constructor (about 100 lines → `BuildIcons`, `BuildDiamond`, `BuildEnhanceMark`, `BuildXpBar`); RadialMenu.cs:238-328 `_Input` (90 lines → `HandleKey`, `HandlePointer` beside the existing `HandlePad`); MenuOverlay.cs:293-367 `BuildGrid` (75) and :446-517 `HandleKey` (72) are near the line.
- [bad] State kept twice: MessageLog.cs:25 `_entries` beside the `_lines` children (:157-163 keeps them in step by hand); Vitals.cs:122 `_icons` as `Array<Dictionary>` {name, kind, tip} only to be read back as strings in `IconTile` (:553-555); HerePanel.cs:31,34 actions as `CommandEntry` but Other…'s entries as Godot `Dictionary`; LevelInfo.cs:14,22 `_values` beside `_labels`.
- [bad] Per-frame work:
  - HintView.cs:186-190 — `Place()` every frame while a card shows: sets min size and size, measures, allocates the arrow's `Vector2[]` (:223); `_Process` is never switched off — place on Show, on resize and when the target tile moves, and `SetProcess(false)` when closed.
  - GetposView.cs:159-173 — `QueueRedraw` every frame and two arrays plus a closure per draw; `Visible` (:161) is the frame's own flag, so it also runs while the layer is hidden — `SetProcess` from Open/Close, reuse the arrays.
  - HudTip.cs:113-136 — hovered-control walk and `GetTooltip` every frame; acceptable, noted.
  - PadInput.cs:13-17 — `Input.GetConnectedJoypads()` allocates on every `Stick`/`Dpad` call (Main.cs:1265-1284 polls each frame) — cache on `Input.JoyConnectionChanged`.
- [bad] Magic numbers outside tokens:
  - CanvasLayer layers scattered: HintView.cs:63 (1), TileTip.cs:25 (1), MenuOverlay.cs:122 (2), RadialMenu.cs:91 (3), MapScreen.cs:25 (6), GetposView.cs:38 (7), MessageHistoryWindow.cs:41 (20), TextPrompt.cs:40 (21), HudTip.cs:80 (30); outside: FavouritesView 5, the Hub views 6 — one `HudLayers` table.
  - Vitals.cs:20 `250.0f` and :23,:188 `20.0f`/`10.0f` repeat `BAR` (:17); :262,281,303,308-329 (8, 25.5, 9, 29, 31, 110); :348,359 (1.15), :366,373 (2.8), :502,514 (0.24), :508,520 (0.75 / 0.65).
  - RadialMenu.cs:147-148 (`12.0f` = `HudTheme.Edge`), :463 (104), :471-475 (18, 17, 15, 5), :212 (0.86).
  - MenuOverlay.cs:288-289,366 (320, 0.9, 0.7), :385 (colour 7), :478,481 (0.8).
  - HintView.cs:16-19 (440, 380, 60), :219-223 (8, 20, 10, 2, 14).
  - TextPrompt.cs:47 (600), :251 (105 / 50), :279 (40).
  - LevelInfo.cs:59-62,65 (10, 10, 7, 6, 1), :44,47 (14).
  - MapScreen.cs:189 (4), :215,217 (60, 40).
  - MessageLog.cs:78 (152), :176 (0.14). MessageHistoryWindow.cs:135-138 (40, 0.9).
  - HudButton.cs:346 (22, the doc's command icon size, no token).
- [bad] Godot pitfalls:
  - RadialMenu.cs:126,132 — subscribes to the static `PadKeysChanged` in `_Ready` but unsubscribes in `_ExitTree`; every sibling pairs `_EnterTree`/`_ExitTree`. Re-entering the tree leaves it unsubscribed — move to `_EnterTree`.
  - Minimap.cs:191 — `SizeChanged += Fit` never removed; HerePanel.cs:203,210 pairs it. Unverified as a leak (a method-group handler on an engine signal should drop with the node); inconsistent either way.
  - MapScreen.cs:199-203 uses `NotificationWMSizeChanged` where the others use `GetViewport().SizeChanged`.
  - GetposView.cs:132-145 — the box is placed only in `Changed()`; unverified whether a window resize during getpos re-places it.
  - HudButton.cs:122,280 `"hud_toggle_on"`; :599,613,645,683 `"Keycap"`; :443,725 `"keycap_inset"` — repeated string literals where the other meta keys are constants.
  - HudButton.cs:370-371 — `Compass` calls `Icon("cmd_hub", …)` and then sets `Icon = null`: loads a texture to drop it.
  - HudButton.cs:162-182 — `SetSelected(false)` calls `Style`, which already runs `ShowMark(false)` and `KeyRoom`; both run again at :178,:181.
  - HudText.cs:141 — `IndexOf('}')` unchecked; an unbalanced `{` throws.
  - WindowFit.cs:41 — `GD.Print` on every scale change in the shipped game.
- [bad] Naming and shape against siblings:
  - Two generations side by side. Older `[GlobalClass]` nodes (MenuOverlay, RadialMenu, MessageLog, TileTip, HeroHpBar, Vitals, LevelInfo, TextPrompt, MessageHistoryWindow): SCREAMING constants, public `_underscore` properties, Godot `[Signal]`s (MenuOverlay.cs:23-27, RadialMenu.cs:25-29), Godot `Dictionary` input, snake_case wrappers. Newer ones (HerePanel, HintView, MapScreen, GetposView, Minimap): PascalCase constants, C# events, typed Snapshot. TextPrompt and MessageHistoryWindow carry `[GlobalClass]` but are made with `new` (Main.cs:161,163), not from main.tscn.
  - Vitals.cs:550 static `IconTile(Dictionary)` and :628 instance `IconTile(int)` — one name, two meanings.
  - HerePanel.cs:112 `System.Action` in a file with `using System` (:39,:42 use `Action`).
  - PadInput.cs:6 — the only class in the area with no summary.
- [bad] Error swallowing — none found in the area (no `catch`).

## Conventions observed

- A token, not a number: spacing, type sizes and colours come from HudTheme — HerePanel.cs:53.
- Text through a role: `HudText.Make(TextRole.X)`; a colour only for state — MessageHistoryWindow.cs:165.
- Buttons through `HudButton.Make/Style`; never a StyleBox of one's own — MenuOverlay.cs:164-165.
- Primary first, then Secondaries, with a comment saying so — GetposView.cs:56.
- Surfaces through their frame helper (`ApplyDockedFrame`, `ApplyPopoverFrame`, `ApplyDialogFrame`, `ApplyViewFrame`), never `ApplyPanelShader` directly — Minimap.cs:182.
- A modal dims with `HudTheme.Dim(token)`; a Hub view blurs with `HudTheme.Blur()` — TextPrompt.cs:41, MapScreen.cs:30.
- Dividers are `HudTheme.Divider()` — HerePanel.cs:70.
- Device keys: subscribe to `HudButton.PadKeysChanged` (and `PointerUsed`) in `_EnterTree`, unsubscribe in `_ExitTree`, with a method group — HintView.cs:151-153.
- A button's key is a keycap set with `HudButton.SetKey`, set again on `PadKeysChanged`; never in the label — GetposView.cs:69-76.
- `FocusMode.None` on buttons the pad reaches another way — HintView.cs:77.
- Views draw; rules live in `NetHack3D.Core` (`HereActions`, `MinimapModel`, `GetposCursor`, `PadKeyboard`, `ExtCommandMatcher`) — HerePanel.cs:229-238.
- A view reports with C# events (`Chosen`, `Confirmed`, `Cancelled`) and Main decides — GetposView.cs:32-34.
- `IsOpen()` on every surface; `Open(...)`/`Close()` pair — MapScreen.cs:62,73,82.
- Test-only accessors are public methods whose summary ends "for tests" — MessageLog.cs:80-84.
- `_Process` is switched off when idle (`SetProcess(false)`) — MessageLog.cs:104,189; TileTip.cs:32.
- Rebuilt children are removed before `QueueFree`, so layout does not measure them — HerePanel.cs:239-243.
- Non-interactive nodes get `MouseFilter = Ignore`; a surface that must block the 3D view gets `Stop` — Minimap.cs:181, MenuOverlay.cs:123.
- Every class has a `<summary>` that says what the player sees; choices carry "developer's choice <date>" — KeyCursor.cs:5-11.
- CanvasLayer `Layer` is set in the constructor/`_Ready` with a comment naming what it is over or under — GetposView.cs:38.
- A long name ends in "…" rather than widening a panel (`ClipText` before size) — HerePanel.cs:269-274.
- Shader uniforms that are palette colours are set from HudTheme in code — HudButton.cs:373-378.

## Not yet audited

Stopped early on the coordinator's instruction. Every file in scope was read whole; what is unfinished is cross-file verification:

- Duplicate hunt against files outside the area was only done by grep for specific shapes (clear-children, Back/Esc keycaps, tip placement, compass setup, PageUp/PageDown, SizeChanged). Not compared in full: dialog open/close flows, key-hint footers, cursor movement and scroll-into-view in ItemsView, SpellsView, FavouritesView, CharacterSheetView, HubView, SettingsView, MainMenuView, ViewTabs, ContextList, ItemTile.
- Pad handling: how Main routes pad buttons to MenuOverlay, HintView, TextPrompt, MapScreen and RadialMenu was not traced, so duplicated pad logic between Main and these views is unchecked.
- Parameters never used: not checked method by method (only `Place(under)` and `open(numbers)` were found in passing).
- Per-item test coverage: tests are named from grep hits, not from reading the tests.
- The "unverified" items above: Minimap `SizeChanged` leak, GetposView box on resize, whether TileTip's pointer placement is a deliberate exception.
- `game/Tests/_restyle_shot.gd` reads `Hotbar` and `Inventory` from Main, which look removed; not followed up (outside the area).
- docs/design-system.md drift beyond the lines cited (DimFull, GlyphSlot, `Count` role, `CursorFrame(x, y)`, `Vitals.TextLabel` users) was not checked line by line.
- Nothing was compiled or run; no finding is confirmed by a failing test.
