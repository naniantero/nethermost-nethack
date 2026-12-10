# HUD design system

Forged Bronze & Obsidian. The tokens are defined in `game/Scripts/HudTheme.cs`. Use a token,
not a raw number. If no token fits, add one here and in HudTheme.

## Spacing: 4-px grid

| Token | px | Where |
|---|---|---|
| `SpaceXs` / `RowGap` | 2 | between rows of a list (rows carry their own padding) |
| `SpaceS` | 4 | icon to its text |
| `HeadingGap` | 8 | section heading to its tiles (= `SpaceM`) |
| `GroupGap` | 16 | between sections of a list, menu groups (twice `HeadingGap`) |
| `SpaceM` | 8 | items in a row; tabs to the slots |
| `TilePad` | 6 | a slot's or tile's frame to its content (glyph, name, letter) |
| `TileGap` | 6 | between tiles and slots, in both directions |
| `SpaceL` / `Edge` / `PanelPad` / `SectionGap` | 12 | screen edge to a docked panel; a docked panel's frame to its content; between groups in a panel |
| `PopoverPad` | 8 | inside lists, tips, menus |
| `IconButton` | 40 | an `Icon` button's side |
| `SpaceXl` / `PanelGap` / `DialogPad` | 16 | between two docked panels; the minimap to the Here panel; between cells of an info row; a modal dialog's frame to its content; between buttons in a button row |
| `SpaceXxl` | 24 | major breaks, dialogs |

## Type scale (serif; use it through the text roles below)

| Token | px | Where |
|---|---|---|
| `TextSmall` | 12 | item letters, counts, slot names; BUC in an Items view row |
| `TextBody` | 14 | info rows (Dlvl, gold, turn, AC), section headings, footer hints, HP/Pw bar text, tile tips, radial menu labels, popover and docked buttons |
| `TextLarge` | 16 | dialog list rows and buttons, message log, popover titles |
| `TextTitle` | 20 | dialog titles, single large numbers (Lvl), on-screen keyboard keys |

Only these four sizes (12 / 14 / 16 / 20, chosen 2026-12-09 from rendered variants). No 11, 13, 15 or 18: pick the token above or below. One exception: the key in a keycap is `TextKey` 10 (developer's choice, 2026-12-09). An item tile's name that doesn't fit one line at 14 goes on two lines at 12, so it keeps air in the tile.

Glyphs (the NetHack character standing in for an item) aren't text. They scale with their tile: `GlyphRow` 16 at the start of a text row (Items view rows), `GlyphTile` 19 on item tiles, `GlyphSlot` 24 in slots and the dragged item, `GlyphDoll` 28 in doll slots. Build them with `HudText.Glyph(text, HudTheme.Glyph*, colour)`.

## Text roles

Pick the role, not the size: `HudText.Make(TextRole.X)` gives size, colour and serif face. Pass a colour only for state (picked, BUC, school of magic, faded), or for text on a coloured fill (the white letter on a pad-chord badge).

| Role | Size | Colour | Where |
|---|---|---|---|
| `Title` | `TextTitle` | gold | dialog titles |
| `Figure` | `TextTitle` | gold | single big numbers (LevelInfo tile values, coloured per stat; the Character sheet's stats), on-screen keyboard keys, the text prompt's `#`: in the body serif |
| `Subtitle` | `TextLarge` | gold | popover and docked-panel titles: tips, Here panel, hints |
| `Heading` | `TextBody` | bronze bright | section headings: Weapons, Coins, menu groups |

Title, Subtitle and Heading are in `HudButton.DisplayFont`: Cinzel Bold, weight 700 (bundled, SIL OFL, `game/Assets/Fonts`), Roman capitals, with its digits taken out so they come from Alegreya at weight 700 (Cinzel's 1 reads as I); every other role is Alegreya at weight 450 with lining figures (`HudButton.SerifFont`, bundled, SIL OFL), a pen-drawn book serif that replaced Palatino. Developer's choice 2026-12-10.
| `Row` | `TextLarge` | parchment | dialog list lines, setting names, Character sheet values, message history |
| `Body` | `TextBody` | parchment | running text, tip lines, info rows |
| `ItemName` | `TextBody` | parchment | an item's name on an item tile or a Here row |
| `Hint` | `TextBody` | muted sepia | footer key hints, "3 more…", "0 of 8 hints seen". A footer naming keys is `HudText.KeyHint`: centred (left beside a footer's buttons, as in menus), its keys in `GoldAccent` (`{Enter}` in its text is a key; developer's choice 2026-12-10) |
| `SlotLabel` | `TextSmall` | parchment | an item's name in a doll slot (shrinks to fit) |
| `Caption` | `TextSmall` | muted sepia | item letters, page numbers, LevelInfo tile names (TURN, GOLD…, in the heading face `HudButton.DisplayFont`, letter-spaced, centred over their centred values; developer's choice 2026-12-10) |
| `Count` | `TextSmall` | parchment | ×3 on an item tile |

**Outline:** text inside a panel has none; the panel is its background. Only text straight over the 3D view (message log, HP/Pw bar text, the Lvl diamond, radial menu labels, the drag ghost's "✕ Unpin") is outlined, always 4 px: that's `Vitals.TextLabel`. Every other label is `HudText.Make` or `HudText.Glyph`. One font: `HudButton.SerifFont`.

## Item tile

One item tile, `ItemTile.Fill`, for the pick-up menu: a well on the left with the glyph (`GlyphTile`), or for a worn or wielded item its gold slot icon (sword, shield, ring…) instead; the `ItemName` on one line at 14, or two at 12; the letter in a keycap top-right (`TilePad - 1` in), `ItemTile.Height` (44) tall, 232 wide; the well is 24 wide, the corner column one keycap wide. Names drop the article ("Sky blue potion"); a stack's count leads its name ("3 Gold pieces"), never a ×3 corner (developer's choice, 2026-12-09). The frame is `ApplySlotShader`, gold when picked.

In a NetHack menu (`MenuOverlay`) the item tiles sit in sections: the `Heading` `HeadingGap` above its tiles, sections `GroupGap` apart. A menu of lines (no items) has a `Row` per pickable line, its letter in a keycap before the words; headings, lines to read and lines without a letter line up with the lettered Rows' words (`HudButton.SetIndent`). A picked line in a pick-any menu has the selected Row's look (gold text over the selected mark), kept under hover; under the cursor the mark's line and pip rise inside the cursor frame, so the pick still shows; a hovered line only gets the faint Row hover, so it never reads as picked (developer's choices 2026-12-09, mark 2026-12-10).

Item names are shown with a capital first letter: "Gold pieces", "+1 Spear" (`ItemText.Capitalise`).
Section headings use title case ("Comestibles").

## Surfaces

| Role | Look | Used by |
|---|---|---|
| Docked panel | `HudTheme.ApplyDockedFrame`: `ObsidianBg`, 2 px bronze frame, `PanelPad` | Minimap, LevelInfo, Here panel, getpos bar |
| Popover | `HudTheme.ApplyPopoverFrame`: `ObsidianDeep`, `PopoverPad` (`hasButtons`: `PanelPad`) | tile and item tips, context lists, Favourites, hints |
| Dialog | `HudTheme.ApplyDialogFrame`: `ObsidianDeep`, 2.5 px frame, `DialogPad`; a `TextTitle` gold title, `SectionGap` between title, body and footer | menus, Hub views (Items, Character sheet, map), settings, text prompt, message history |
| Bare (`HudButton.Bare`, `SetBareLit`) | no frame: an icon over its name at `TextTitle`, outlined like Vitals' text (`OverViewOutline`); bronze icon and parchment name at rest, `HoverGold` when lit; its place says it can be clicked | a choice standing on the view, round a shape that shows what it is | the Hub's four views |
| Slot / tile | `ApplySlotShader` + `AttachSlotJuice`; frame colour shows state (BUC, filled); frame `SlotBorder` 1.5, `SlotBorderStrong` 2.0 for a state that matters (blessed/cursed tile, filled doll slot), `SlotBorderFaint` 1.0 for an empty doll slot; corners `SlotRadius` 2.5 | item tiles, doll slots, ability boxes |

A modal surface dims the 3D view behind it with `HudTheme.Dim(alpha)`: `DimPopover` 0.45 (the "Hints are off" note), `DimDialog` 0.55 (menus, settings, text prompt), `DimFull` 0.72 (unused since the Hub's views blur). The Hub and its views blur what is behind them instead (`HudTheme.Blur()`) (`hud_blur.gdshader`: the screen at a mip level, softened by a tap disc, half desaturated, warmed, `dim` 0.25 darker, vignetted), the Hub fading the blur in as it opens (its views open on it at full, so Hub → a view doesn't jump). A divider is `HudTheme.Divider()` (`vertical: true` in a row): 1 px `BronzeDark` at 90%, never Godot's `HSeparator`. A text field is `HudTheme.ApplyFieldFrame`: a `FieldWell` fill (darker than the dialog), 1 px `BronzeMid` frame, `ButtonLarge` tall; focused, the 2 px `CursorGold` edge (developer's choices, 2026-12-09).

Never call `ApplyPanelShader` for one of these surfaces; use its helper so the frames can't drift. Every tip and popover sits `TipGap` (12) from the thing it belongs to, never on it (`HudTip.Place`): above or below, toward the middle of the screen. The mouse's hover tip is `HoverTip` (rests 0.5 s, then placed like a pad tip); Godot's own tooltip never opens (`gui/timers/tooltip_delay_sec` is 100000).

Hover tips: never Godot's own tooltip (grey box, sans font). A control with a `TooltipText` is a `TipButton`, `TipPanel`, `TipPanelContainer` or `TipMargin` (`game/Scripts/HudTip.cs`), or overrides `_MakeCustomTooltip`; plain text goes through `HudTip.Panel`: a popover, the first line a gold `Subtitle` that names the thing, the rest `Body`. Keys and usage go on the next line, never in the title: "Settings\nSelect · in the Hub (Esc)", like the ★ button's "Favourites\n~ · F1 · D-pad ↑". Items use the item tip (`ItemText.TipPanel`).

Colours are the `HudTheme` palette: obsidian (`ObsidianBg`, `ObsidianDeep`), bronze (`BronzeDark`, `BronzeMid`, `BronzeBright`), gold (`GoldAccent`; `HoverGold` under the pointer; `CursorGold` for the cursor), text (`ParchmentText`, `MutedSepia`), BUC (`Buc*`), a number's state (`WarnAmber` chancy, `DangerRed` bad: a spell's failure %, too little Pw; not BUC's red, not gold, which means picked), a school of magic (`SchoolColor(school)`, on its ✦ only). No new `new Color(...)` in HUD code without a token.

## Buttons

Everything the player can click or press is one of these, and looks like it **without hover** (a pad and a touch screen have no hover). Build them with `HudButton` (`game/Scripts/HudButton.cs`), never with your own StyleBox.

| Kind | Look | When | Examples |
|---|---|---|---|
| `Primary` | filled bronze, bright bronze frame, gold text | the main action of a dialog or popover; **at most one per surface**, first in its button row (developer's choice, 2026-12-09) | Resume, Confirm (getpos), Got it, OK in a pick-any menu, the Here panel's default action |
| `Secondary` | dark fill, bronze outline, parchment text | every other action | Cancel, No more hints, Reset, Other… |
| `Row` | flat, no frame, square corners; hover fill | a line in a list, menu or tab row; the list's frame is what says "clickable" | Items view rows, class tabs and verbs, the views' tabs, context list verbs, `#` command matches, Favourites rows, message history tabs, page arrows |
| `Toggle` | rounded pill; filled + gold "On", outline + muted "Off" | an On/Off setting | Newcomer hints |
| `Icon` (`HudButton.Icon`) | slot frame under a 22 px gold SVG icon, hover sheen, press punch | a command without words, docked on the HUD; the Settings button shows no key (Select · in the Hub (Esc) in its tooltip) | Settings ≡ (top left, `Main.MenuButton`), map, Hub (`Main.HubButton`) |
| Slot / tile | `ApplySlotShader` + `AttachSlotJuice`; frame colour shows state; press punch (`HudTheme.PunchSlot`) when it acts, by click, tap, pad Ⓐ or its letter (not on a dimmed or empty tile; a one-pick menu closes at once, so only toggles show it) | a thing (item, slot), not a command | item tiles (pick-up menu), doll slots |

States, the same on every kind:
- **Hover**: text turns `HoverGold`, the fill lightens. A `Row` is the exception: a faint fill (`RowHoverFill`, alpha 0.30) and its text stays parchment, because gold text on a Row means selected or picked. Selected and cursor looks stay under hover.
- **Selected** (`HudButton.SetSelected`, Rows only): gold text over the selected mark, the Hub's highlight carried into lists (`HudButton.ShowMark`, `hud_tab.gdshader`, drawn behind the button): a soft gold glow, a 1 px gold hairline that fades out, a ◆ pip on it; no box, no bar. In a row of tabs (the views' title bar, message history: `centred`) the glow sits round the word and the line fades at both ends, the pip in the middle; in a column or a list (class tabs, Items and Spells rows, menu lines) glow and line start at the left edge and fade right, the pip at the left end. Kept under hover and the cursor; under the cursor frame only the glow stays, the frame says where the keys are, except on a picked menu line, where the pick and the cursor are two things: there the line and pip rise inside the frame (developer's choice 2026-12-10, replacing the gold bar and fill). In the Items and Spells views the selected row also has the cursor frame while the keys are on the rows (not on the class tabs or the verbs, and not after a click or a touch).
- **Cursor** (`HudButton.SetCursor`) and Godot focus: `CursorFrame`, a 2 px `CursorGold` edge over a faint gold fill. This is where the keys or the pad are. MenuOverlay's line cursor uses the same frame (`HudButton.CursorFrame(x, y)`).
- **The keys' cursor** on a dialog or popover (`KeyCursor`; developer's choices 2026-12-10, `.scratch/keyboard-cursor/spec.md`): it starts on the Primary (none in a one-pick menu) and shows when keys or the pad were used last; after a click or a touch it hides until Tab or an arrow (`HudButton.PointerUsed`). Tab / Shift-Tab walk every button (a menu's lines, then its footer), the arrows within; Space presses what's under it (a line picks or toggles), Enter the button under it, or the Primary from a line. The Primary keeps its own fill under the frame. Tab on the map gives the Here panel the keys the same way (Esc, or any other key, gives them back to the game).
- **Disabled**: muted text, dark frame, half the fill.
- The pointer is a hand over every kind.

Rules:
- Never plain text that is secretly clickable. A clickable line in a list is a `Row`; anything else is a framed kind.
- Never two Primaries side by side. In a button row: Primary first, then the Secondaries (getpos ✔ ✖, OK Cancel, Got it · No more hints, Here panel Quaff · Dip · Other…).
- A button's own key (item letter, Esc) is a **keycap**, the key at `TextKey` 10, never in the label. Two placements (developer's choice, 2026-12-09):
  - On a slot or tile (item tiles, doll slots): in the top-right corner (`HudButton.Keycap` + `PlaceKeycap`), a dark cap that shares the tile's top and right edges and draws only its left and bottom sides, in the frame's colour and width (gold, 2 px, under the cursor).
  - On a text button (`HudButton.SetKey(button, key)`): a small box of its own, 1 px in the button's frame colour (gold under the cursor), centred on the words' capitals. A `Row` (menu line) shows it before its words; a Primary, Secondary or Toggle right after its words, `SpaceS` apart, the words and the cap centred together, even on a full-width button (Resume). Examples: Cancel, OK, Resume, getpos ✔/✖, the Here panel's actions, the Items view's verbs, hint buttons, NetHack menu lines.
  - It shows the keyboard key, or the pad button (Ⓐ Ⓑ Ⓧ, Start) when the pad was the device used last (`HudButton.PadKeys`, one source for keycaps and hint words; a surface sets its keys again on `PadKeysChanged`). Hints and prompts that explain several keys in prose stay text.
- Tabs are `Row`s, the open one `SetSelected`: the mark centred under it in a row (message history, the views' title bar), from the left in a column (Items view classes); the keys' cursor on the open tab shows its frame over the mark's glow (developer's choice, 2026-12-10). A row of tabs keeps `SpaceS` between them; a column of tabs fills the height beside its content. Every tab is in the Heading role's face and size (`HudButton.TabFace`: Cinzel capitals at `TextBody`; developer's choice 2026-12-10).
- Button height follows its text size (`HudButton.Style` sets it): `ButtonSmall` 24 at `TextSmall`, `ButtonBody` 28 at `TextBody`, `ButtonLarge` 32 at `TextLarge` and up (developer's choice, 2026-12-09). Never a fixed height on a Primary, Secondary or Toggle; getpos ✔/✖ included. Rows size to their text; `Icon` is `IconButton` 40.
- Button text size: `TextLarge` in dialogs and Hub views, `TextBody` in docked panels and popovers (Here panel, hints, getpos, context lists, Favourites).
- `FocusMode.None` on buttons the pad reaches another way (the Hub's choices, the views' tabs, Items and Spells view rows, class tabs and verbs, Favourites rows: their own cursor, LB/RB, LT/RT). Lists the pad walks with GUI focus (context lists, the Here panel's Other… Rows) keep focus.

## Layout rules

- Text in a tile or slot is vertically centred in its own space. A slot name sits `TilePad` above the bottom.
- Corner marks (letter, count) are `TilePad - 1` in from the frame. Badges stay inside the tile.
- Icons are 24×24 white SVGs (1.85 stroke, 14% fill), tinted with Modulate, drawn at 14 px (badges) or 22 px (commands).
- The corners (`Main.PlaceCorners`, developer's choice 2026-12-10). Top left: the game menu ≡ (an `Icon`, `Edge` in) with LevelInfo `SpaceM` right of it, and the ★ Favourites button (an `Icon`, `cmd_favourites`) `SpaceM` under it; both buttons as tall as LevelInfo. Top right: the Hub button (an `Icon`, `cmd_hub`: four squares in a cross, as the Hub lays out its views, the same size) in the corner, `Edge` in, at every width; the message log under it, `SpaceL` below, its lines right-aligned to `Edge` (`MessageLog.SetTopRight`), a longer line wrapping at `MessageLog.MaxLineWidth` (720) or `PanelGap` short of LevelInfo, whichever is nearer, never under `MinLineWidth` (320). Bottom left: the Minimap, `Edge` in, a view only (no click or pointing; the full map, Ctrl-M or the Hub, is where the map is used); on a screen narrower than `Minimap.FITS` (it wouldn't fit `PanelGap` left of the vitals' room for six status icons, `Vitals.LeftReach`; about 1748) it hides, with no button in its place (developer's choices 2026-12-10).
- The bottom centre, one layout at every width (`Main.LayoutBottom`), a stack `PanelGap` apart: the vitals centred on the bottom line, `Edge` above the screen's bottom, whatever else shows; the Here panel centred over them (`HerePanel.FromBottom`), as wide (`HerePanel.Width`); a hint banner (a hint about nothing on the map, `HintView`, as wide) over it, or over the vitals without it; while Other… is open the banner gives way (`HintView.BannerYields`), as Other… can reach up to the Hero (developer's choice 2026-12-10: the vitals are glued to the bottom).
- The vitals (`Vitals`): the HP and Pw bars are glass tubes (`HudTheme.MakeGlassBarMaterial`, `hud_glass_bar.gdshader`): pill-shaped, round light and shadow across them, a crisp highlight along the top, thin glass walls round the liquid, and the view behind showing through the empty part, bent and blurred; no frame, no glow (developer's choice 2026-12-10, glass rather than neon). Their inner ends go wholly under the Lvl diamond (36 px, drawn over them), and the status icons (hunger, burden, conditions) stand in the bars' row before the HP bar, `TileGap` from it, most pressing nearest; nothing sits above the bars (developer's choice, 2026-12-09). They always show (developer's choice 2026-12-10: no fade when full). The getpos bar (`GetposView`) and the Core's prompt line (`MessageLog.SetPromptBottom`) sit centred `PanelGap` above the bottom centre's stack. The corner buttons' hover tips go beside them (sideways), off ★ and the log.
- The Here panel is at least `HudTheme.BottomRow` tall; with things listed it grows upward, its buttons keeping to the bottom and sharing the row's width: the Primary first, Other… last, a divider above them. Its things are names only, no map symbol, as in the pick-up menu (no article, first letter up: "2 Uncursed daggers"). A long title or item name ends in "…"; it never widens the panel. Other… (and pad Ⓐ) swaps the things for the Tile's commands, `Row`s under the title in columns at least 160 wide, so the panel stays below the Hero (their words in line with the title, `HeadingGap` below it, `RowGap` apart), and the buttons for one Secondary Back (Esc, Ⓑ); the panel grows upward and keeps its width. With the panel hidden, Ⓐ opens the Command ring on the Hero.
- Set `ClipText` before `Size` on a Label. Otherwise the label grows to fit its text and moves off centre.

## The Hub and its views

- The Hub (`HubView`, developer's choice 2026-12-10): a compass rose (`hud_compass.gdshader`, drawn from distance fields: a forged bronze ring with tick marks, four short diagonal points, four long cardinal points each half lit from the top left and half in shade, a gold collar round an obsidian hole) over the blurred world. `HubView.RoseRadius` 170 px from centre to a cardinal tip, or less in a short window: what is left once the names, the hint and `Edge` above and below have their room (not under 60 px). The rose's colours come from HudTheme. Each view sits `SpaceL` beyond its point as a `Bare` button: a 40 px icon (rasterized at size, `HudTheme.LoadIcon(name, px)`) over its name. The highlight: the point reaches 6% further, turns `HoverGold` and glows, a warm glow wakes behind the name, the name and icon turn `HoverGold`, and a gold rule with a small lozenge sits under the name (tweened, 0.14 s). Keys, stick, D-pad and the pointer (over a point or a name, the hand cursor on both) move the highlight; a click or tap on either opens on release; a press out past the points goes back to the game. Opening blurs the world in (0.22 s) as the rose turns into place and the stage scales up from 94%. A Secondary Settings button sits between the rose's names and the `Hint` line: ↓ from Map moves the highlight onto it (the cursor frame; the rose's points go dark), ↑ back, so Esc ↓ ↓ Enter opens Settings from the map; pad Select and the ≡ button open it too (developer's choice 2026-12-10). Esc on the map opens the Hub, as pad Start. A `Hint` line under the rose names the keys of the device in use.
- A Hub view is a Dialog surface (`HudTheme.ApplyViewFrame`: the dialog frame, its fill `ObsidianDeep` at `ViewFillAlpha` 0.6, the blurred world showing through; developer's choice 2026-12-10) in `ViewTabs.ViewRect`, its full height; Items, Spells and Character only as wide as their columns need, centred (`ViewTabs.FitPanel`; their lists `ItemsView.MinListWidth` 400, wider for a long name), the Map its full width (developer's choice 2026-12-10). `ViewRect` is `Edge` from the screen's sides and bottom, under the views' title bar (`ViewTabs`): the four views as `Row` tabs (`TabFace`), the open one `SetSelected`, between the keycaps of the keys that step them (⇧Tab / Tab, LB / RB), and a Secondary Close (Esc / Ⓑ keycap) at the right, `Edge` in, so touch can leave. The bar hides while the Core asks in the Items view, which then reaches up to `Edge`.
- The Items view (`ItemsView`), centred in `ViewTabs.ViewRect`, as narrow as its columns allow: the rows' column `MinListWidth` 400, wider when the longest name needs it, up to the view's width (developer's choice 2026-12-10). Class tabs (`Row`, `TabFace`, 168 wide, the open one `SetSelected`) | a vertical divider | the rows, `ButtonLarge` tall, `RowGap` apart: the letter's keycap, the class icon (22 px, `ItemText.RowIcon`: sword, shield, ring, amulet, tool, fork, flask, scroll, book, wand, gem, coin; the quiver's or eyewear's badge while there; `GoldAccent` while worn or wielded, `MutedSepia` in the pack; Other keeps its glyph), the name (`Row`; the selected row's in `HoverGold`, with `SetSelected`'s bar), BUC as a word in its colour (`Caption`; the name drops that word, developer's choice 2026-12-10: "3 Daggers"), the star (14 px) | a divider | the info pane, 320 wide: the full name (`Subtitle`), the BUC line and what it is worn as (`Body`), a divider, then the verbs as `Row`s with their keys' keycaps; the keys' or pad's verb has `SetCursor`. In prompt mode the rows' cursor is `SetCursor` (the keys' place, not "picked"), starting on the first offered item; a row the Core didn't offer is at `HudTheme.FadedAlpha` (0.4); the info pane and its divider go. On the verbs, a verb's keycap runs it. `SpaceXl` between the columns. The footer hint is a `KeyHint`. The keys and the pad walk three columns (developer's choice 2026-12-10): the rows (where they start) → the verbs, ← the class tabs, where ↑↓ open a class at once (no wrap) under the cursor frame; →, Enter or Esc go back to the rows. The full map keeps the arrows too: they move its cursor (as the D-pad), Enter or Space travel there.
- The Spells view (`SpellsView`): Items' layout without the class tabs. Over the rows a header of `Caption`s in capitals (SPELL, LEVEL, SCHOOL, FAIL) lines up with the columns (`ItemsView.CapColumn`, `GlyphColumn` shared with Items), also while the list's scrollbar shows (the header's end gives up its width); each row, `ButtonLarge` tall, has the letter's keycap, a ✦ in the school's colour (`HudTheme.SchoolColor`, `GlyphRow`), the name (`Row`, `HoverGold` when selected), the level (centred, 56), the school (`Row`, 120) and the failure % (`Row`, 56, right): `ParchmentText` up to 10 %, `WarnAmber` under 50 %, `DangerRed` from 50 %. The info pane (320): the name (`Subtitle`), "Level n school spell", the Pw cost ("Costs 5 Pw (you have 2)" in `DangerRed` when the Hero is short), the failure line in its colour, what is remembered (all `Body`), a divider, and one Primary, Cast (Enter / Ⓐ keycap). Enter / Ⓐ on a row casts at once: there is only one verb. Prompt mode (the Core's own `Z` Menu) as in Items: the Core's question as title, `SetCursor` rows, no info pane, a Cancel. No spells: one `Body` line where the rows start, "No spells known. Read a spellbook to learn one.", no header, no info pane, and the footer only names Tab / Esc.
- Favourites (`FavouritesView`): a Popover `TipGap` under the ★ button (top left), its left edge on the button's, kept on screen (it follows a resize). The title "Favourites" (`Heading`), then the rows, `ButtonBody` tall, `RowGap` apart: the letter's keycap, the glyph (`GlyphRow`) or the school's ✦, the name, and on a spell row its Pw cost ("5 Pw", `DangerRed` when the Hero is short) and "12% fail" (the Spells view's colours; no header here, so the word says it), right-aligned in columns as wide as "99 Pw" and "100% fail"; items first, then spells; the keys' or pad's row has `SetCursor`. Its lines are `ButtonBody` tall with `ItemName` words, the keycap in `ItemsView.CapColumn`; the ★ button's hover tip goes beside it, to its right. An item row swaps the rows for its verbs (the title becomes the item's short name, the verbs lined up with the rows, their keycaps in the same column) and a Secondary Back (Esc / Ⓑ). Empty: one `Body` line, "Star items with the Items view's Star button (*)." ("… Items view: Ⓨ" on the pad). A `Hint` line names the keys. A click beside it closes it.
- Star toggles in the Items and Spells views: a Secondary at `TextLarge`, "Star" or "Unstar", with the `*` / Ⓨ keycap, under the info pane's lines. A starred row shows the gold `badge_star` (14 px) in a column at its right end; an unstarred row keeps the column's room, so the columns line up.
