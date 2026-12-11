# 31 — Names for numbers and colours that have none (values unchanged)

Status: resolved
Category: pattern
Risk: low when the value stays the same. Any site where naming would mean changing a value (two near-equal numbers becoming one) is left as it is and listed under Comments for decision 4 in ticket 52.
Audit: hud-views-a #52-54, #65, #66; hud-views-b §3 (tokens, colours, outline), §4 (magic numbers, layers); world3d 4.7

## Canonical
docs/design-system.md: sizes `HudTheme.Text*`/`Glyph*`, spacing `HudTheme.Space*`, colours as palette tokens, "no new `new Color(...)` in HUD code without a token"; buttons through `HudButton.Make(kind, text, px)`.

## Sites and change
- `new Button { … }` + `HudButton.Style`: S/SettingsView.cs:18-20, 52, 151; S/ContextList.cs:55-60 → `HudButton.Make`.
- Icon sizes: `ListRow.BadgeSize = 14` (S/ListRow.cs, since cleanup 20), `IconSize = 22` (:30), raw `new Vector2(14, 14)` at S/CharacterSheetView.cs:406, S/LevelInfo.cs:44, 47; `22` at S/HudButton.cs:346 → `HudTheme.IconBadge = 14`, `HudTheme.IconCommand = 22`. `ItemTile.IconSize = 16` and `HubView.IconSize = 40` keep their values, named in HudTheme too.
- CanvasLayer numbers: S/HintView.cs:63 (1), S/TileTip.cs:25 (1), S/MenuOverlay.cs:122 (2), S/RadialMenu.cs:91 (3), FavouritesView (5), Hub views (6), S/MapScreen.cs:25 (6), S/GetposView.cs:38 (7), S/MessageHistoryWindow.cs:41 (20), S/TextPrompt.cs:40 (21), S/HudTip.cs:80 (30) → one `HudLayers` static with a comment per layer saying what it sits over.
- Outline `4` + `new Color(0.02f, 0.015f, 0.01f, 0.92f)` at S/RadialMenu.cs:452, 476, 492 → `HudTheme.OverViewOutline`/`OverViewOutlineColor` only if the values are equal; else Comments.
- S/GetposView.cs:171 → `new Color(HudTheme.CursorGold, 0.18f)`; `MinimapView.CursorColor` alias (S/Minimap.cs:27) → the token. S/MenuOverlay.cs:401 `1.5f` → `HudTheme.SlotBorder`; :295 `32.0f` → `2 * HudTheme.DialogPad`. S/RadialMenu.cs:147-148 `12.0f` → `HudTheme.Edge`.
- Text size bypass: S/ItemTile.cs:83, S/FavouritesView.cs:324 measure with `HudTheme.TextBody` → `HudText.Size(TextRole.ItemName)`.
- Unnamed numbers → consts at the top of their file (same value): the lists in hud-views-a #65 and hud-views-b §4 "Magic numbers" (Vitals, RadialMenu, MenuOverlay, HintView, TextPrompt, LevelInfo, MapScreen, MessageLog). HubView: `HubDead = 0.12f`, `HubReach = 1.1f`.
- Raw HUD colours that repeat an existing token exactly → the token. The rest (bar fills, message kinds, map palette: hud-views-b §3 last bullet) get new tokens in HudTheme with today's values.
- S/CharacterSheetView.cs:299 `Vitals.KindColors["bad"]` by string key → a named token.
- World: the "remembered" dimming values and Fx literals (world3d 4.7): name those that appear twice; unify nothing.

## Proof
`git diff` shows no changed numeric value (spot-check each new const against the literal it replaces); `HUB_SHOTS`/`HUD_SHOTS` screenshots identical before/after; `-- layout`, `-- hub`, `-- settings`, `-- menu`.

## Comments
- 31a: `HudLayers` (every CanvasLayer number; per-site comments kept only where specific: ViewTabs, TileTip,
  Settings); icon tokens `HudTheme.IconBadge` 14 (+ `IconBadgeSize`), `IconCommand` 22, `IconTile` 16, `IconHub` 40
  replace ListRow.BadgeSize/IconSize, ItemTile.IconSize, HubView.IconSize, HerePanel.ChevronPx and the raw 14/22s;
  `HudButton.Make` for every `new Button` + `Style` (ContextList, Settings ×3, HerePanel Other…, GetposView ✔/✖,
  MessageHistoryWindow tabs, TextPrompt matches, HintView; Settings' 96 width set after Make so Style's height
  stays); getpos/Minimap cursor colours → `CursorGold` (alias `MinimapView.CursorColor` gone); MenuOverlay `32` →
  `2 * DialogPad`, `1.5f` → `SlotBorder`; RadialMenu `12` → `Edge`; ItemTile/Favourites measure with
  `HudText.Size(TextRole.ItemName)`. The radial labels' outline (size 4, colour 0.02/0.015/0.01/0.92) is not
  OverViewOutline's colour, so it stays local (`LabelOutlineSize`, `LabelOutline`), added to decision 4 in ticket 52.
- Proof 31a: every swap checked value for value (reviewer and by hand); build 0 errors, fast suites green, layout 77,
  hub 69, settings 55, getpos 17, favs 29, sheet 31, text 33, minimap 7, hints 16.
- 31b (colours and numbers, one commit: the two steps share files): HudTheme tokens for the shared kinds
  (`StatusDeadly/Bad/Note`, `Hp/Pw/Xp` fills and troughs, `BarFigures`, `LogCombat/LogItem`, `HistoryCombat/HistoryItem`;
  docs/design-system.md names them); single-use colours as named statics at the top of their file (MessageLog's line
  outline/shadow, TextPrompt's keys, LevelInfo's and the sheet's AC, the sheet's empty slot, ItemTile's well,
  Minimap's feature shade, HeroHpBar's back, Vitals' pulse targets). `Vitals.KindColors` private (the sheet uses
  `StatusBad`). Not moved: the Minimap palette and HeroHpBar's GREEN/YELLOW/RED were already named statics with one
  user each. Ticket 52's decision 4 now cites the new names.
- Numbers: Vitals (bar, diamond, mark, level label, XP bar, LowHpShare), RadialMenu (labels, pop), HintView's arrow,
  `NetHackPalette.Gray`, MapScreen, LevelInfo's paddings, TextPrompt's sizes, `ListRow.PageRows`/`CapAir`
  (GlyphColumn's `+ 4` is `SpaceS`), MessageLog `FADE_IN`, CharacterSheetView, HubView (`HubDead`, `HubReach`, …),
  ItemTile. Left: MessageLog's Style outline/shadow sizes and Vitals' status icon 20 px (not in the audit's lists).
- 31c, world (world3d 4.7): the values that appear twice are named: LevelView `DoorH` (its centre was 0.65),
  `FrontDoorH`, `OpenDoorShift`; `EnvMesh.DebrisSlabReach/DebrisStoneReach` (the mesh's x reach and LevelView's
  placement radius). Already named: the monster step timings. Left, unify nothing: the "remembered" dimming values and
  the Fx literals per event kind (one use each; decision 4). LevelView.cs held another session's debug lines: the
  commit has only these hunks (blob from HEAD).
- Proof 31c: bit-identical floats (1.3f/2 is 0.65f), build 0 errors, fast suites green, mesh 205, level 160, door 10.
- Proof 31b: every swap checked value for value and type (reviewer and by hand); build 0 errors, fast suites green,
  layout 77, hub 69, settings 55, text 33, sheet 31, spells 20, hints 16, skill 9, getpos 17, favs 29 (a spell-cast
  flake once, green twice alone).
