# Audit: HUD cross-file gaps (read-only)

Finishes the four gaps HUD-B left open. Paths: "S/" = game/Scripts/, "T/" = game/Tests/, "C/" = dotnet/NetHack3D.Core/.
"A#n" = item n of hud-views-a.md; "B" = hud-views-b.md; "MBC" = main-bridge-core.md.
Read whole for this pass: S/MenuOverlay, TextPrompt, HerePanel, HintView, MapScreen, MessageHistoryWindow, GetposView,
KeyCursor, TileTip, PadInput, C/PadDirection, docs/design-system.md. Read in part (line ranges cited): S/Main.cs 700-1360,
1380-1435, 1498-1520, 1548-1770; S/RadialMenu.cs 80-400; S/Minimap.cs 160-207; S/HudTip.cs 28-136; the Open/Close/input/hint
sections of every group A file. Nothing was built or run. "No test" = grep over T/ found no caller.

Format: `[kind] file:line — what — evidence — smallest fix — risk, test`.

## 1. Duplicates between the two HUD file groups

### (a) Open / Close flows

1.1 [dup] "a click beside closes" written five times as its own lambda — S/FavouritesView.cs:54-58, S/CharacterSheetView.cs:120-124, S/SettingsView.cs:35-39, S/MainMenuView.cs:66-70, S/HubView.cs:74-78 — each is `x.GuiInput += e => { if (e is InputEventMouseButton {…}) Close/Back(); }` on a full-rect `MouseFilter.Stop` control; three test `ButtonIndex: MouseButton.Left`, two do not (A#67). Group B has no copy of this shape: its modals do not close on a backdrop click (S/MenuOverlay.cs:123-128, S/TextPrompt.cs:41-46, S/HintView.cs:24,83 only stop the click) — one helper, e.g. `HudTheme.OnClickBeside(Control backdrop, Action back)`, holding the Left/touch rule once (fixes A#67 in the same edit) — low; T/SettingsTest, T/HubTest, T/FavouritesTest open these views, none clicks the backdrop (grep `MouseButton` in T/: unverified per test).

1.2 [bad] S/RadialMenu.cs:303-326 — any pressed mouse button that is not Left dismisses an open (not held) ring: `left` is false for wheel events, which arrive as `InputEventMouseButton { Pressed: true }`, so the `else { Dismiss(); }` arm at :323-326 runs on a wheel notch. Same defect class as A#67, in group B — evidence: :303 `mbPr.Pressed` with no `ButtonIndex` test, :306 `left` only true for Left or touch — ignore `MouseButton.WheelUp/WheelDown/WheelLeft/WheelRight` before the branch — low; T/RingKeysTest, T/DoorTest (no wheel event in T/: grep `Wheel` empty). Unverified in a running game.

1.3 [bad] "is this a click or tap" has four spellings — S/MenuOverlay.cs:716-719 (Left press or touch press, drops `DeviceIdEmulation`), S/RadialMenu.cs:280,306 (drops emulation, a touch counts as left), S/FavouritesView.cs:56 (any mouse button or touch, no emulation guard, so a tap delivers both), S/SettingsView.cs:37 / S/MainMenuView.cs:68 / S/HubView.cs:76 (Left mouse only, relies on the emulated event), S/Minimap.cs:76-82 — one predicate, e.g. `HudButton.IsTap(InputEvent e)`, used by 1.1's helper and MenuOverlay.OnRowInput — low; T/MenuKeysTest, T/RingKeysTest.

1.4 [bad] Who hears that a surface closed, three styles — guarded `if (!Visible) return;` then an event: S/SettingsView.cs:90-96 (`Closed`), S/MainMenuView.cs:159-166 (`Closed`; plus `HideForSettings` :181-185 to close without it), S/MessageHistoryWindow.cs:92-98 (`Toggled(false)`); silent `Visible = false`: S/HubView.cs:248, S/SpellsView.cs:219, S/ItemsView.cs:215-220, S/FavouritesView.cs:126-130, S/MapScreen.cs:82-92, S/TextPrompt.cs:122-128, S/CharacterSheetView.cs:156-160, S/RadialMenu.cs:163-169; unguarded event: S/GetposView.cs:105-110 fires `Moved(null)` on every `Close()`, open or not. MenuOverlay's `Close` is private (B) — pick one rule (silent idempotent `Close()`; an event only for a close the player made) — low; note for MBC's `IModal` item. T/SettingsTest covers `Closed`.

1.5 [bad] What `Open` and `Close` reset differs between twins — S/ItemsView.cs:182-191 `Open` resets `_cursor = 0` ("its first row selected") and S/SpellsView.cs:191-197 `Open` keeps it (`Build(keep: true)`, "or the one selected last"); S/ItemsView.cs:198 `Ask` forces `_class = All` and nothing restores the class the player had, though `Open`'s summary (:181) promises "the one last used"; S/ItemsView.cs:215-220 `Close` resets `_verb`/`_onClasses` that `Open` (:186-187) resets again, S/FavouritesView.cs:126-130 resets `_item` that `Open` (:108) resets again, S/SpellsView.cs:219 resets nothing — reset in `Open` only; decide Items-vs-Spells cursor memory (product) — low; T/HubTest, T/SpellsTest.

### (b) Key-hint footers

1.6 [dup] The device-dependent hint line, nine sites, same shape `HudText.SetKeyHint(_hint, HudButton.PadKeys() ? "pad…" : "keys…")` re-run on `PadKeysChanged` — S/ItemsView.cs:781-792, S/SpellsView.cs:529-536, S/FavouritesView.cs:390-395, S/CharacterSheetView.cs:63-65, S/HubView.cs:355-357, S/MainMenuView.cs:280-286, S/MapScreen.cs:58-60, S/MenuOverlay.cs:89-118 (keycap variant), S/TextPrompt.cs:111,164-166. Literal fragments repeated: `"{LB/RB}: view  ·  {Ⓑ} back to the game"` at ItemsView.cs:790, SpellsView.cs:532,535, CharacterSheetView.cs:64, MapScreen.cs:59; `"{Tab}: next view  ·  {Esc}: back to the game"` (with `{Ctrl-X} /`, `{Ctrl-M} /` variants) at ItemsView.cs:791, SpellsView.cs:532,536, CharacterSheetView.cs:65, MapScreen.cs:60; `"{Stick} or {D-pad}: choose  ·  {Ⓐ} …  ·  {Ⓑ} …"` / `"{Arrows}: choose  ·  {Enter}, {click} or {tap}: …"` at HubView.cs:356-357 and MainMenuView.cs:284-285; the separator `"  ·  "` in all. Punctuation drifts between copies: `{Esc}: back to the game` (Items, Spells, Sheet, Map) vs `{Esc} back to the game` (Hub, MainMenu) vs `{Esc}: back` / `{Esc} closes` (FavouritesView.cs:391,393) — `ViewTabs.HintTail(bool pad, string ownKey = "")` for the four Hub views' tail, and `HudText.JoinHints(params string[])` for the separator — low; no test reads a hint line (grep `KeyHint|_hint` in T/: none).

1.7 [existing-pattern] S/TextPrompt.cs:111,164-166 — the only hint that does not follow the device: no `PadKeysChanged` subscription (the file has no `_EnterTree`), and the wording is chosen by "is the on-screen keyboard up" (`ShowKeyboard`), so after one pad input the pad wording stays for the rest of the prompt even when the player types on the keyboard — every sibling in 1.6 subscribes in `_EnterTree`/`_ExitTree` — subscribe and pick by `KeyboardShown()` there; `KeyboardShown` already exists (:90) — low; T/TextInputTest.

### (c) Cursor movement and scroll-into-view

1.8 [bad] Wraparound has no rule. Clamp: S/ItemsView.cs:354,371,375, S/SpellsView.cs:296, S/FavouritesView.cs:186, S/MainMenuView.cs:209, S/CharacterSheetView.cs:191,203, S/MapScreen.cs:99-101. Wrap: S/MenuOverlay.cs:542 (list; its grid does not, :667,:692), S/MenuOverlay.cs:606 (Tab), S/KeyCursor.cs:74, S/TextPrompt.cs:297, S/MessageHistoryWindow.cs:122, S/ItemsView.cs:328 (`StepClass`, LT/RT and `[ ]`) while the arrows on the same class tabs clamp (:354, "no wrap"). Concrete contradiction: Tab is `Move`/`Step` (clamped) in S/FavouritesView.cs:213 ("as every popover") and S/MainMenuView.cs:228, but Tab wraps on every KeyCursor surface (Settings, Here) and in MenuOverlay ("round again", :592) — make Tab wrap in those two (`Mathf.PosMod`), write the arrows' rule into docs/design-system.md — low; T/FavouritesTest, T/SettingsTest (Main menu).

1.9 [bad] Page keys mean two things — S/ItemsView.cs:438-439 and S/SpellsView.cs:324-325 move the cursor 8 rows (`Move(±8)`, then `EnsureControlVisible`); S/MenuOverlay.cs:477-482 scrolls the view 0.8 of its height and leaves `_cursor`, so the next ↑/↓ runs `SetCursor` → `EnsureControlVisible` (:567-568) and the list jumps back to the old line. (B lists only the 0.8-vs-0.9 constant against MessageHistoryWindow.) — MenuOverlay: after the scroll put the cursor on the first selectable line in view, or move the cursor by a page as Items does — low-med; T/MenuKeysTest (no PageDown case: grep `Page` in T/ unverified).

1.10 [existing-pattern] Scroll-into-view, three sites, two forms — deferred with an index/`IsInstanceValid` guard at S/ItemsView.cs:652-657 and S/SpellsView.cs:496-501 (A#24), immediate at S/MenuOverlay.cs:567-568 — one `HudTheme.ScrollTo(ScrollContainer, Control)` (deferred, guarded) takes all three — low.

1.11 [existing-pattern] S/FavouritesView.cs:94-98,375-383 — its cursor never hides after a click or a touch: no `HudButton.PointerUsed` subscription and `ShowCursor` does not read `HudButton.PointerLast()`. The rule (docs/design-system.md:102) is implemented by S/ItemsView.cs:154,667, S/SpellsView.cs:153,475, S/MenuOverlay.cs:65,234, S/KeyCursor.cs:47,54, S/HerePanel.cs:202. Same class as A#49 (Character sheet), not listed there — subscribe `PointerUsed += ShowCursor`, gate the frame on `!PointerLast()` — low; T/FavouritesTest.

1.12 [bad] Space presses everywhere but in the two list views — taken at S/FavouritesView.cs:214, S/MainMenuView.cs:229, S/HubView.cs:336, S/CharacterSheetView.cs:221, S/KeyCursor.cs:105, S/MenuOverlay.cs:462, S/HintView.cs:178; dropped at S/ItemsView.cs:440 + :453 (`Unicode <= 32` returns) and S/SpellsView.cs:326 + :334 — add Space to `Accept`, or note it as meant — low; T/HubTest, T/SpellsTest.

1.13 [dup] Key/button → meaning tables written per view — "accept" as `Enter or KpEnter or Space`: KeyCursor.cs:105, FavouritesView.cs:214, MainMenuView.cs:229, HubView.cs:336, CharacterSheetView.cs:221, HintView.cs:178, Main.cs:806,810,884 (and `Enter or KpEnter`: ItemsView.cs:440, SpellsView.cs:326, MenuOverlay.cs:453-454); arrow key → (dx, dy): CharacterSheetView.cs:218-219, Main.cs:816-817, HubView.cs:332-335, ItemsView.cs:434-437, MenuOverlay.cs:471-476; D-pad button → direction: HubView.cs:348-351, Main.cs:1754-1757, SettingsView.cs:129-130, MainMenuView.cs:242-243 — `PadInput.IsAccept(InputEventKey)`, `PadInput.Dir(Key)`, `PadInput.Dir(JoyButton)` returning `Vector2I` — low; every view test.

### (d) Left-button check

Covered by 1.1-1.3. Sites with the check: SettingsView.cs:37, MainMenuView.cs:68, HubView.cs:76,180,185, CharacterSheetView.cs:356, MenuOverlay.cs:718, Minimap.cs:82, Main.cs:955. Without: FavouritesView.cs:56, CharacterSheetView.cs:122 (both A#67), RadialMenu.cs:303 (1.2), Minimap.cs:76 (takes every mouse button on the non-interactive minimap: meant, it only swallows).

## 2. Pad routing

How the pad reaches each view (Main.cs unless a file is named):

| View | Buttons | Stick / D-pad |
|---|---|---|
| TextPrompt | `_UnhandledInput` :730-741 → `TextPadButton` :1743-1769 | motion events :734-739 → `TextPrompt.PadAxis` (TextPrompt.cs:206-233, own edge detection); D-pad as buttons, no repeat |
| MenuOverlay | `PadButton` :1135-1145 (A press, X/Start confirm, B cancel) | `PadStep` :1310-1316 → `MoveCursor`, with repeat |
| HintView | `PadButton` :1195-1202 (A, X), last in the chain | none |
| MapScreen | `PadButton` :1146-1150 (LB/RB), :1175-1185 (A, B, Start) | `PadStep` :1328-1332 → `Step`, with repeat |
| GetposView | `PadButton` :1157-1174 (Back, A, B) | `PadStep` :1324-1327 → `Step`, with repeat |
| HerePanel | `PadButton` :1186-1194 (A presses the focused Button, B closes), map: :1207, :1209-1215 | Godot GUI focus; `PadStep` :1276-1280 stands back |
| RadialMenu | not through Main: RadialMenu.cs:238-328 `_Input` → `HandlePad` :335-380 | polled in `HandlePad` via `PadInput` :370-372; `PadStep` only stands back (:1282, :1285) |

2.1 [bad] Main.cs:1256-1343 `PadStep` has no `TextInput.IsOpen()` case, so the left stick is handled twice while the text prompt is open: once by `TextInput.PadAxis` (Main.cs:736 → TextPrompt.cs:222-231, moves the on-screen keyboard) and once by `PadStep`, where `onMap` is true (:1282-1283 does not list TextInput) and the last arm `SendKey(PadInput.DirKey(v))` (:1337-1341) sends a move key to the Core unless `_awaiting` — evidence: the chain :1258-1336 read whole; `_awaiting` is false once the prompt's Snapshot is applied (:466-467). What the Core does with that key inside getlin is unverified — add `if (TextInput.IsOpen()) { _padNext = 0; return; }` beside the Settings case (:1258) — low; T/TextInputTest, T/PadTest (no test pushes the stick with a prompt open: unverified).

2.2 [bad] The "Hints are off" note is modal for the mouse and four keys only, and its input comes two ways — S/HintView.cs:174-184 takes Enter/Space/Esc in its own `_Input`; every other key falls through Main's key chain (no `Hints`/note case in :715-939) to `SendKey` (:924-938). Pad: Main.cs:1195-1202 handles only A and X and only after ten earlier branches; with the note up B sends Esc to the Core (:1208), Y sends `s` (:1216), Start opens the Hub (:1217), D-pad ↑ opens Favourites (:1206), and `PadStep` walks the Hero (no Hints case). `HintView.NoteOpen()` (:94) has no caller outside T/HintsTest — Main: `if (Hints.NoteOpen())` first in the key chain, `PadButton` and `PadStep`; delete `HintView._Input` — low-med; T/HintsTest.

2.3 [bad] The message history window has no pad case — `PadButton` (:1086-1219) and `PadStep` (:1256-1343) never test `History.IsOpen()`, so every pad button and the stick act on the game behind the opaque window; keys close it first (:841-850) — in `PadButton`: B closes it, any other button closes and goes on, as the keys do; `PadStep`: scroll or return — low; T/TextInputTest covers the window's keys only.

2.4 [dup] + [bad] Trigger "once per pull" edge detection exists twice — Main.cs:1728-1741 (`_lt`, `_rt`, `ItemsTrigger`) and S/TextPrompt.cs:35,212-221 (`_ltHeld`, `_rtHeld`). Main's copy is only fed while the Items view is open (:717 `if (e is InputEventJoypadMotion jm && Items.IsOpen())`), so a trigger released after the view closed leaves `was == true` and the next pull in the Items view is dropped — one `PadInput.TriggerPulled(InputEventJoypadMotion)` edge tracker fed from `Main._Input` (:713) for every event — low; T/TextInputTest (triggers). MBC only notes where `_lt/_rt` are declared.

2.5 [dup] Stick "one step per push", third copy — S/TextPrompt.cs:36,222-231 (`_stick`, per-axis threshold `at = 0.5f` :208) beside S/HubView.cs:268-275 and S/MainMenuView.cs:212-219 (A#37, radial dead zone via `PadInput.Stick`). The text prompt's stick and D-pad get no repeat, the lists do (`_padNext`, Main.cs:1290-1292,1342) — use A#37's helper; feed TextPrompt from `PadStep` like Hub/MainMenu instead of raw motion events — low; T/TextInputTest.

2.6 [bad] S/RadialMenu.cs:238-380 — the one view that owns its pad input: reads `PadInput.Stick/Move` itself (:154, :370-372), handles A/B itself (:347-367) and swallows every non-key event (:274) before `Main._UnhandledInput`. No button is handled twice (verified: :274 marks the event handled; `PadStep` returns at :1285 while the ring is open), but Main must know to stand back in two places and the ring polls the stick inside an event handler — `Ring.PadButton(JoyButton)` + `Ring.Stick(Vector2)` called from Main's `PadButton`/`PadStep` — med; T/RingKeysTest, T/DoorTest, T/PadTest.

2.7 [dead] S/RadialMenu.cs:339-346 — "letting go of RB while held picks": no pad path opens a held ring. `held: true` is passed only by `OpenRing` (Main.cs:1428-1431, right click / long press); `RightShoulder` in Main is only `CycleView` (:1091-1148) and the text prompt (:1763) — grep `RightShoulder` S/Main.cs — delete the branch and the sentence in the summary (:333) — low; T/RingKeysTest.

2.8 [bad] Views that take input themselves although "Main routes input" (A's conventions) — own `_Input`: S/RadialMenu.cs:238, S/TextPrompt.cs:130 (Esc/Tab/↑/↓; needed while its LineEdit has focus, Main then swallows the rest at :740), S/HintView.cs:174 (2.2), S/HudTip.cs:97. Direct `Input.` reads: S/HudTip.cs:118 `Input.GetMouseButtonMask()`; via `PadInput`: RadialMenu only (2.6). No group A view does either (grep `Input\.|_Input\(` over both groups) — HintView and RadialMenu can move to Main (2.2, 2.6); TextPrompt and HoverTip are the documented exceptions to write down — low.

2.9 [dup] Cancelling the text prompt is written twice — Main.cs:1764-1766 (`TextInput.Close(); SendKey(27);`) and S/TextPrompt.cs:137-139 + Main.cs:288 (`Close(); Cancelled?.Invoke()` → `SendKey(27)`) — public `TextPrompt.Cancel()` used by both — low; T/TextInputTest.

2.10 [dup] "Ⓐ presses the focused line" — Main.cs:1189-1190 (Here panel's Other…) and S/CharacterSheetView.cs:241-242 (A#51 has the sheet's side). Main presses whatever `Button` has GUI focus in the viewport, not one it knows to be a Here row — `Here.PressFocused()` (the panel checks the focus owner is one of `_other`'s children) — low; T/PadTest.

2.11 [bad] The D-pad reaches views three ways — as button events, no repeat: S/HubView.cs:348-351, S/MainMenuView.cs:242-243, S/SettingsView.cs:129-130, text prompt Main.cs:1754-1757; polled with repeat through `PadInput.Move()` in `PadStep`: Favourites, Items, Spells, Menu, Sheet, Getpos, Map (Main.cs:1284-1332), where S/CharacterSheetView.cs:237-238 must swallow the button events; Godot GUI focus: Here's Other… and the sheet's Context list (Main.cs:1276-1280, 1319-1320). A held D-pad repeats in lists, not in Hub, Main menu or Settings — route all through `PadStep` — low-med; T/PadTest, T/SettingsTest.

2.12 [bad] (keys, found in the same trace) Main.cs:787-790 hands key echoes to `Items.Key`/`Spells.Key` (no `!ik.Echo`, unlike Favourites :763, Hub :770, Menu :853), and S/ItemsView.cs:430-465 has no echo test: a held Enter runs `Accept` (:404-414) twice, first `FocusVerbs`, then on the echo `PickVerb(_verb)`, the first verb on the selected item; a held `*` toggles the star back and forth (:448-451). The echo is wanted for the arrows only — in both views' `Key`: return on `k.Echo` unless the key is an arrow or Page key — low; T/HubTest, T/SpellsTest. Unverified in a running game (needs the OS key-repeat delay to pass).

2.13 [bad] Who owns Start and B is split — Start: Main for Items (:1096), Spells (:1112), Favourites (:1129), Map (:1182); the view for Hub (HubView.cs:347), Settings (SettingsView.cs:128), Main menu (MainMenuView.cs:241). B: the view's `Back()` for Items, Spells, Favourites, Hub, Settings, Main menu, Sheet; Main for Menu (:1142), Getpos (:1171), Map (:1180), Here (:1191), text prompt (:1764) — falls out of MBC's `IModal` item; no separate fix.

Already reported, not repeated: dominant-axis quantising ×5 and `0.38f` (MBC 2.10/3.5), `0.5f` at Main.cs:737 (MBC), thresholds in TextPrompt.cs:208 / HudButton.cs:572 / HudTip.cs:106 (B), the differing modal orders of keys / pad buttons / stick (MBC 4.x "what has the input").

## 3. The three "unverified" items

3.1 [existing-pattern] S/Minimap.cs:189-193 — verified: the file has no `_ExitTree` (only `_Ready`), `GetViewport().SizeChanged += Fit` is never removed; S/HerePanel.cs:203,210 pairs the same signal in `_EnterTree`/`_ExitTree`. Not a leak in practice: `Fit` is a method group on the node itself, which Godot disconnects when the node is freed (engine rule for C# delegates whose target is a GodotObject; from Godot's docs, not run here), and Main creates the Minimap once and never removes it (Main.cs:165-170; no `RemoveChild`/`QueueFree` of it in Main). The real hazard of this kind is A#63's lambdas, which Godot cannot track — move the `+=` to `_EnterTree` with a `-=` in `_ExitTree`, for the pattern only — low; T/MinimapTest, T/HudLayoutTest.

3.2 [bad] S/GetposView.cs:132-145 — verified: the box is not re-placed on a window resize. `_box.Position` is set only in `Changed()`, whose callers are `Open` (:95), `Sync` (:102), `Point` (:117), `Step` (:123); the file has no `SizeChanged`, `Resized` or `_Notification`; `Main.LayoutBottom` (Main.cs:1600-1613) does not call into `Getpos`, and `BottomTop` (:29) is read only inside `Changed()`. So the box keeps its old place until the cursor moves or a Snapshot arrives; the same holds when the Here panel or the hint banner changes height during getpos — split `Place()` out of `Changed()`, subscribe it to `GetViewport().SizeChanged` in `_EnterTree`/`_ExitTree` (beside the existing `PadKeysChanged` pair, :64-66) and call it from `Main.LayoutBottom` — low; T/GetposTest reads `BoxRect()`, no resize case.

3.3 [doc-drift] S/TileTip.cs:91-99 — verified: nothing records its pointer placement as an exception. docs/design-system.md names it only as a `TextBody` user ("tile tips", :28); :79 says every tip sits `TipGap` from its thing through `HudTip.Place` and that the mouse's hover tip is `HoverTip`; S/TileTip.cs:5-9,14 describe "by the pointer" without calling it an exception; GLOSSARY.md has no entry (grep `Tile Tip|TileTip` empty). The placement comes from docs/superpowers/specs/2026-12-07-tile-names-design.md:44-46 ("a label shows next to the pointer"), two days older than the design system's tip rule. So it is an older decision the newer rule never addressed, also 0.3 s against HoverTip's 0.5 s (B) — product decision: either one sentence in design-system.md:79 naming the map's tile tip as the exception, or place it `TipGap` off the Tile's screen rect with `HudTip.Place` — med; T/HudLayoutTest touches `Tip`.

## 4. docs/design-system.md drift

Every identifier in the doc was grepped in game/Scripts. Present with a matching meaning (not listed further): all spacing, type, glyph, button-height, slot, dim and colour tokens of lines 10-32, 75-83; `HudText.Make/Glyph/KeyHint/KeycapHint`; all `TextRole` members; `HudButton.DisplayFont/SerifFont/KeyFont/SetIndent/Bare/SetBareLit/Icon/Compass/SetSelected/ShowMark/SetCursor/Keycap/PlaceKeycap/SetKey/PadKeys/PadKeysChanged/PointerUsed/TabFace/Style/DrawKeycap/CompassFill/CompassRest/KeycapHeight`; `HudTheme.Apply{Docked,Popover,Dialog,View,Field}Frame/ApplySlotShader/AttachSlotJuice/PunchSlot/Dim/Blur/Divider/SchoolColor/MakeGlassBarMaterial/LoadIcon(name, px)/BottomRow/ViewFillAlpha/FadedAlpha/OverViewOutline`; `HudTip.Place/Panel`, `HoverTip`, `TipButton/TipPanel/TipPanelContainer/TipMargin`; `ItemTile.Fill/Height`, `ItemText.ClassIcon/RowIcon/Capitalise`; `Main.FavButton/HubButton/PlaceCorners/LayoutBottom`; `MessageLog.SetTopRight/SetPromptBottom/MaxLineWidth/MinLineWidth`; `Minimap.FITS`, `Vitals.LeftReach`, `HerePanel.FromBottom/Width`, `HintView.BannerYields`, `HubView.RoseRadius`, `ViewTabs.ViewRect/FitPanel`, `ItemsView.MinListWidth/CapColumn/GlyphColumn`, `KeyCursor`; all eight shaders, `cmd_favourites`, `badge_star`, the three fonts, `gui/timers/tooltip_delay_sec`.

Already reported, not repeated: `GlyphSlot` :34, `Count` :54, `Vitals.TextLabel` :56, `DimFull` :77, `HudButton.CursorFrame(x, y)` :101 (B); `ItemText.TipPanel` :81 (A#2); `HudTip.Place` as the rule for popovers :79 (A#50, B).

4.1 [doc-drift] docs/design-system.md:34 "the dragged item" and :56 "the drag ghost's '✕ Unpin'" — no drag or unpin exists — grep `Unpin|drag ghost` in game/Scripts and game/Tests: none (the only `drag` hits are touch-scroll comments at ItemsView.cs:547, SpellsView.cs:427 and RadialMenu's hold-drag) — delete both phrases — none.

4.2 [doc-drift] :56 "One font: `HudButton.SerifFont`" — contradicts :47, and the code has three faces: `SerifFont` HudButton.cs:37, `DisplayFont` :51, `KeyFont` :419 — delete the sentence — none.

4.3 [doc-drift] :73 Dialog row, "Used by: … Hub views (Items, Character sheet, map)" — they use `ApplyViewFrame` (ItemsView.cs:88, SpellsView.cs:76, CharacterSheetView.cs:77, MapScreen.cs:33); `ApplyDialogFrame` has four users (MenuOverlay.cs:135, SettingsView.cs:41, TextPrompt.cs:48, MessageHistoryWindow.cs:46). Line :134 says it right. The same stale list is the summary at S/HudTheme.cs:162 ("Character sheet, … map") — fix both lists — none.

4.4 [doc-drift] :74 the Bare row has four cells in a three-column table (Role | Look | Used by): "a choice standing on the view…" and "the Hub's four views" are both in "Used by" position, and the Main menu's choices (also `Bare`, MainMenuView.cs:103) are missing — merge the cells, add the Main menu — none.

4.5 [doc-drift] :91 Primary examples start with "Resume", and :111 "even on a full-width button (Resume)" — Resume is a `Bare` choice of the Main menu now (MainMenuView.cs:20,103; the doc's own :133); no Primary or full-width button is called Resume (grep `"Resume"`: MainMenuView.cs:20 only) — drop it from both lines — none.

4.6 [doc-drift] :93 Row examples end with "page arrows" — none exist: grep `page` (case-insensitive) in game/Scripts finds only PageUp/PageDown keys, `bar.Page` and ItemMesh's book pages; `TextRole.Caption`'s "page numbers" (:53) has no user either — drop both — none.

4.7 [doc-drift] :95 lists `Icon` under "Kind" and :96 "Slot / tile", but `ButtonKind` (S/HudButton.cs, enum) has only `Primary, Secondary, Row, Toggle`; `Icon` is the factory `HudButton.Icon(string icon, string tip, Vector2 size)` (HudButton.cs:332). And :114 "`Icon` is `IconButton` 40" against :123 "both buttons as tall as LevelInfo": the code follows :123 (Main.cs:1502-1508 sets both buttons to `LevelInfo.Size.Y`); `HudTheme.IconButton` only feeds the initial `IconButtonSize` (HudTheme.cs:67-68; no other user) — say "built by `HudButton.Icon`, not a `ButtonKind`", and that 40 is the size before `PlaceCorners` — none.

4.8 [doc-drift] :135 "the selected row's in `HoverGold`, with `SetSelected`'s bar" — `SetSelected` draws the mark (`ShowMark`, HudButton.cs:162-191); the doc's own :100 says the mark replaced "the gold bar and fill" — "bar" → "mark" — none.

4.9 [doc-drift] :18 `PopoverPad` "inside lists, tips, menus" — its only user is `ApplyPopoverFrame` without buttons (HudTheme.cs:185; grep: no use outside HudTheme.cs); NetHack menus are Dialogs with `DialogPad` (MenuOverlay.cs:135) — "tips, context lists" — none. Same stale words in the token's comment, HudTheme.cs:58.

4.10 [doc-drift] :99 `RowHoverFill` is named like a HudTheme token (:83 "Colours are the `HudTheme` palette") but is a private field of HudButton (HudButton.cs:67) — move it to HudTheme or say where it lives — none.

4.11 [doc-drift] :79 tips "(`HudTip.Place`)" — exists with the signature `Place(Control tip, Rect2 thing, Vector2 view, bool sideways, Rect2 under = default)` (HudTip.cs:34) and one caller (HudTip.cs:179); TileTip is the unnamed exception (3.3) — see 3.3.

## Not done

- No test was read whole; test names come from grep hits on the member or view.
- 1.2, 2.1 (what the Core does with the key), 2.12 are read from the code only; none was reproduced in a running game.
- Group A files were read in the sections cited, not whole (A's auditor read them whole).
