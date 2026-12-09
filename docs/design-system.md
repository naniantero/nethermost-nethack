# HUD design system

Forged Bronze & Obsidian. The tokens are defined in `game/Scripts/HudTheme.cs`. Use a token,
not a raw number. If no token fits, add one here and in HudTheme.

## Spacing: 4-px grid

| Token | px | Where |
|---|---|---|
| `SpaceXs` / `RowGap` | 2 | between rows of a list (rows carry their own padding) |
| `SpaceS` | 4 | icon to its text |
| `HeadingGap` | 8 | section heading to its tiles (= `SpaceM`) |
| `GroupGap` | 16 | between sections of a list, pack groups (twice `HeadingGap`) |
| `SpaceM` | 8 | items in a row; tabs to the slots |
| `TilePad` | 6 | a slot's or tile's frame to its content (glyph, name, letter) |
| `TileGap` | 6 | between tiles and slots, in both directions |
| `SpaceL` / `Edge` / `PanelPad` / `SectionGap` | 12 | screen edge to a docked panel; a docked panel's frame to its content; between groups in a panel |
| `PopoverPad` | 8 | inside lists, tips, menus |
| `IconButton` | 40 | an `Icon` button's side |
| `SpaceXl` / `PanelGap` / `DialogPad` | 16 | between two docked panels (Minimap and pack); between cells of an info row; a modal dialog's frame to its content; between buttons in a button row |
| `SpaceXxl` | 24 | major breaks, dialogs |

## Type scale (serif; use it through the text roles below)

| Token | px | Where |
|---|---|---|
| `TextSmall` | 12 | F-keys, item letters, counts, slot names (shrinks to 9 at most, to fit a slot); pack answer buttons, Hotbar tabs (20 px tall) |
| `TextBody` | 14 | info rows (Dlvl, gold, turn, AC), section headings, footer hints, HP/Pw bar text, tile tips, radial menu labels, popover and docked buttons |
| `TextLarge` | 16 | dialog list rows and buttons, message log, popover titles |
| `TextTitle` | 20 | dialog titles, single large numbers (Lvl), on-screen keyboard keys |

Only these four sizes (12 / 14 / 16 / 20, chosen 2026-12-09 from rendered variants). No 11, 13, 15 or 18: pick the token above or below. Two exceptions: the key in a keycap is `TextKey` 10 (developer's choice, 2026-12-09), and a slot name may shrink to fit (down to 9, `Hotbar.FitLabel`). An item tile's name that doesn't fit one line at 14 goes on two lines at 12, so it keeps air in the tile.

Glyphs (the NetHack character standing in for an item) aren't text. They scale with their tile: `GlyphRow` 16 at the start of a text row, `GlyphTile` 19 on item tiles, `GlyphSlot` 24 in slots and the dragged item, `GlyphDoll` 28 in doll slots. Build them with `HudText.Glyph(text, HudTheme.Glyph*, colour)`.

## Text roles

Pick the role, not the size: `HudText.Make(TextRole.X)` gives size, colour and serif face. Pass a colour only for state (picked, BUC, school of magic, faded), or for text on a coloured fill (the white letter on a pad-chord badge).

| Role | Size | Colour | Where |
|---|---|---|---|
| `Title` | `TextTitle` | gold | dialog titles, single big numbers (LevelInfo tile values, coloured per stat) |
| `Subtitle` | `TextLarge` | gold | popover and docked-panel titles: tips, Here panel, hints |
| `Heading` | `TextBody` | bronze bright | section headings: Weapons, Coins, menu groups |
| `Row` | `TextLarge` | parchment | dialog list lines, setting names, Character sheet values, message history |
| `Body` | `TextBody` | parchment | running text, tip lines, info rows |
| `ItemName` | `TextBody` | parchment | an item's name on an item tile or a Here row |
| `Hint` | `TextBody` | muted sepia | footer key hints, "3 more…", "0 of 8 hints seen" |
| `SlotLabel` | `TextSmall` | parchment | a command's name under its Hotbar icon (shrinks to fit) |
| `Caption` | `TextSmall` | muted sepia | item letters, F-keys, page numbers, LevelInfo tile names (TURN, GOLD…, letter-spaced capitals) |
| `Count` | `TextSmall` | parchment | ×3 on a Hotbar slot |

**Outline:** text inside a panel has none; the panel is its background. Only text straight over the 3D view (message log, HP/Pw bar text, the Lvl diamond, radial menu labels, the drag ghost's "✕ Unpin") is outlined, always 4 px: that's `Vitals.TextLabel`. Every other label is `HudText.Make` or `HudText.Glyph`. One font: `HudButton.SerifFont`.

## Item tile

One item tile, `ItemTile.Fill`, for the pack and the pick-up menu: a well on the left with the glyph (`GlyphTile`), or for a worn or wielded item its gold slot icon (sword, shield, ring…) instead; the `ItemName` on one line at 14, or two at 12; the letter in a keycap top-right (`TilePad - 1` in; in the pack only while the Core asks for an item, when a letter answers: developer's choice, 2026-12-09), `ItemTile.Height` (44) tall; the well is 24 wide, the corner column one keycap wide. Names drop the article ("Sky blue potion"); a stack's count leads its name ("3 Gold pieces"), never a ×3 corner (developer's choice, 2026-12-09); the pack also drops BUC, which its frame shows. Only the width differs: 156 in the pack, 232 in the menu. The frame is `ApplySlotShader`: the BUC colour in the pack, gold when picked in the menu. Hotbar slots are 56 wide, 64 tall (twelve must fit beside the Here panel and the pack at 1600) and have their own layout, with the same roles: the icon, `SpaceM` of air, the name `TilePad` above the bottom.

In a NetHack menu (`MenuOverlay`) the item tiles sit in sections: the `Heading` `HeadingGap` above its tiles, sections `GroupGap` apart, as in the pack. A menu of lines (no items) has a `Row` per pickable line, its letter in a keycap before the words; headings, lines to read and lines without a letter line up with the lettered Rows' words (`HudButton.SetIndent`). A picked line in a pick-any menu has the selected Row's fill and gold text and a 4 px gold bar on its left, all kept under hover; under the cursor the bar is the cursor frame's left side, 6 px; a hovered line only gets the faint Row hover, so it never reads as picked (developer's choice, 2026-12-09).

Item names are shown with a capital first letter: "Gold pieces", "+1 Spear" (`InventoryColumn.Capitalise`).
Section headings use title case ("Comestibles").

## Surfaces

| Role | Look | Used by |
|---|---|---|
| Docked panel | `HudTheme.ApplyDockedFrame`: `ObsidianBg`, 2 px bronze frame, `PanelPad` | Minimap, LevelInfo, pack, Hotbar, Here panel, getpos bar |
| Popover | `HudTheme.ApplyPopoverFrame`: `ObsidianDeep`, `PopoverPad` (`hasButtons`: `PanelPad`) | tile and item tips, context lists, Hotbar edit menu, hints |
| Dialog | `HudTheme.ApplyDialogFrame`: `ObsidianDeep`, 2.5 px frame, `DialogPad`; a `TextTitle` gold title, `SectionGap` between title, body and footer | menus, Character sheet, settings, text prompt, map, message history |
| Slot / tile | `ApplySlotShader` + `AttachSlotJuice`; frame colour shows state (BUC, filled); frame `SlotBorder` 1.5, `SlotBorderStrong` 2.0 for a state that matters (blessed/cursed tile, filled doll slot), `SlotBorderFaint` 1.0 for an empty doll slot; corners `SlotRadius` 2.5 | item tiles, Hotbar slots, doll slots, ability boxes |

A modal surface dims the 3D view behind it with `HudTheme.Dim(alpha)`: `DimPopover` 0.45 (the "Hints are off" note), `DimDialog` 0.55 (menus, settings, text prompt), `DimFull` 0.72 (map, Character sheet). A divider is `HudTheme.Divider()` (`vertical: true` in a row): 1 px `BronzeDark` at 90%, never Godot's `HSeparator`. A text field is `HudTheme.ApplyFieldFrame`: a `FieldWell` fill (darker than the dialog), 1 px `BronzeMid` frame, `ButtonLarge` tall; focused, the 2 px `CursorGold` edge (developer's choices, 2026-12-09).

Never call `ApplyPanelShader` for one of these surfaces; use its helper so the frames can't drift. Every tip and popover sits `TipGap` (12) from the thing it belongs to, never on it (`HudTip.Place`): beside the pack column, above or below elsewhere, toward the middle of the screen. Over the Hotbar it also clears the HP/Pw bars (`Vitals.ShownRect`): pad and hover tips, the Hotbar edit list. The mouse's hover tip is `HoverTip` (rests 0.5 s, then placed like a pad tip); Godot's own tooltip never opens (`gui/timers/tooltip_delay_sec` is 100000).

Hover tips: never Godot's own tooltip (grey box, sans font). A control with a `TooltipText` is a `TipButton`, `TipPanel`, `TipPanelContainer` or `TipMargin` (`game/Scripts/HudTip.cs`), or overrides `_MakeCustomTooltip`; plain text goes through `HudTip.Panel`: a popover, the first line a gold `Subtitle` that names the thing, the rest `Body`. Keys and usage go on the next line, never in the title: "Game menu\nEsc · Start", like a Hotbar slot's "Pray\nF2". Items use the item tip (`InventoryColumn.TipPanel`).

Colours are the `HudTheme` palette: obsidian (`ObsidianBg`, `ObsidianDeep`), bronze (`BronzeDark`, `BronzeMid`, `BronzeBright`), gold (`GoldAccent`; `HoverGold` under the pointer; `CursorGold` for the cursor), text (`ParchmentText`, `MutedSepia`), BUC (`Buc*`). No new `new Color(...)` in HUD code without a token.

## Buttons

Everything the player can click or press is one of these, and looks like it **without hover** (a pad and a touch screen have no hover). Build them with `HudButton` (`game/Scripts/HudButton.cs`), never with your own StyleBox.

| Kind | Look | When | Examples |
|---|---|---|---|
| `Primary` | filled bronze, bright bronze frame, gold text | the main action of a dialog or popover; **at most one per surface**, first in its button row (developer's choice, 2026-12-09) | Resume, Confirm (getpos), Got it, OK in a pick-any menu, the Here panel's default action |
| `Secondary` | dark fill, bronze outline, parchment text | every other action | Cancel, No more hints, Reset, Other…, pack answers |
| `Row` | flat, no frame, square corners; hover fill | a line in a list, menu or tab row; the list's frame is what says "clickable" | context list verbs, `#` command matches, Hotbar edit menu, Hotbar tabs, message history tabs, page arrows |
| `Toggle` | rounded pill; filled + gold "On", outline + muted "Off" | an On/Off setting | Newcomer hints |
| `Icon` (`HudButton.Icon`) | slot frame under a 22 px gold SVG icon, hover sheen, press punch | a command without words, docked on the HUD; the game menu shows no key (Esc · Start in its tooltip) | game menu ≡ (top left, `Main.MenuButton`), map, collapsed pack |
| Slot / tile | `ApplySlotShader` + `AttachSlotJuice`; frame colour shows state; press punch (`HudTheme.PunchSlot`) when it acts, by click, tap, pad Ⓐ or its letter or F-key (not on a dimmed or empty tile; a one-pick menu closes at once, so only toggles show it) | a thing (item, slot), not a command | item tiles (pack, pick-up menu), Hotbar slots, doll slots |

States, the same on every kind:
- **Hover**: text turns `HoverGold`, the fill lightens. A `Row` is the exception: a faint fill (`RowHoverFill`, alpha 0.30) and its text stays parchment, because gold text on a Row means selected or picked; the Hotbar page arrows (a command on the bar, not a list line) keep `HoverGold`. Selected and cursor looks stay under hover.
- **Selected** (`HudButton.SetSelected`, Rows only): a gold bar on the left and gold text: the open tab.
- **Cursor** (`HudButton.SetCursor`) and Godot focus: `CursorFrame`, a 2 px `CursorGold` edge over a faint gold fill. This is where the keys or the pad are. MenuOverlay's line cursor uses the same frame (`HudButton.CursorFrame(x, y)`).
- **Disabled**: muted text, dark frame, half the fill.
- The pointer is a hand over every kind.

Rules:
- Never plain text that is secretly clickable. A clickable line in a list is a `Row`; anything else is a framed kind.
- Never two Primaries side by side. In a button row: Primary first, then the Secondaries (getpos ✔ ✖, OK Cancel, Got it · No more hints, Here panel Quaff · Dip · Other…).
- A button's own key (item letter, Hotbar F-key, Esc) is a **keycap**, the key at `TextKey` 10, never in the label. Two placements (developer's choice, 2026-12-09):
  - On a slot or tile (item tiles, Hotbar slots): in the top-right corner (`HudButton.Keycap` + `PlaceKeycap`), a dark cap that shares the tile's top and right edges and draws only its left and bottom sides, in the frame's colour and width (gold, 2 px, under the cursor). In a Hotbar item slot the item letter moves top-left (after the pin).
  - On a text button (`HudButton.SetKey(button, key)`): a small box of its own, 1 px in the button's frame colour (gold under the cursor), centred on the words' capitals. A `Row` (menu line) shows it before its words; a Primary, Secondary or Toggle right after its words, `SpaceS` apart, the words and the cap centred together, even on a full-width button (Resume). Examples: Cancel, OK, Resume, getpos ✔/✖, the Here panel's actions, the pack's question answers, hint buttons, NetHack menu lines.
  - It shows the keyboard key, or the pad button (Ⓐ Ⓑ Ⓧ, Start) when the pad was the device used last (`HudButton.PadKeys`, one source for keycaps and hint words; a surface sets its keys again on `PadKeysChanged`). Hints and prompts that explain several keys in prose stay text.
- Tabs are `Row`s, the open one `SetSelected`: the gold bar on its left in a column (Hotbar) and in a row (message history) alike (developer's choice, 2026-12-09). A row of tabs keeps `SpaceS` between them; a column of tabs fills the height beside its content. Their text size follows the surface (below).
- Button height follows its text size (`HudButton.Style` sets it): `ButtonSmall` 24 at `TextSmall`, `ButtonBody` 28 at `TextBody`, `ButtonLarge` 32 at `TextLarge` and up (developer's choice, 2026-12-09). Never a fixed height on a Primary, Secondary or Toggle; getpos ✔/✖ included. Rows size to their text; `Icon` is `IconButton` 40; Hotbar tabs `Hotbar.TAB_H` 20.
- Button text size: `TextLarge` in dialogs, `TextBody` in docked panels and popovers (Here panel, hints, getpos, context lists, Hotbar edit menu), `TextSmall` in the pack and Hotbar tabs/arrows.
- `FocusMode.None` on buttons the pad reaches another way (Hotbar tabs and page arrows: D-pad; pack answers: the tiles). Lists the pad walks with GUI focus (context lists, the Hotbar edit menu) keep focus.

## Layout rules

- Text in a tile or slot is vertically centred in its own space. A slot name sits `TilePad` above the bottom.
- Corner marks (letter, count) are `TilePad - 1` in from the frame. Badges stay inside the tile.
- Icons are 24×24 white SVGs (1.85 stroke, 14% fill), tinted with Modulate, drawn at 14 px (badges) or 22 px (commands).
- The top-left corner holds the game menu ≡ (an `Icon`, `Edge` in); the message log starts `SpaceL` right of it (`MessageLog.LEFT`). Top right, the Minimap starts at `Edge`; its row of buttons above the map shows only on a narrow screen, with the Map icon.
- The bottom row, Here panel | Hotbar | pack, ends on one line `Edge` above the screen's bottom with `PanelGap` between the panels (`Main.LayoutBottom`). While the pack is shown and the screen has room, the Hotbar moves right to sit `PanelGap` from it, and the Here panel stretches to `PanelGap` from the Hotbar. Without room (Deck) the Hotbar stays centred and the pack stops `PanelGap` above it.
- The vitals (`Vitals`) sit centred over the Hotbar: the HP and Pw bars' inner ends go wholly under the Lvl diamond (36 px, its bottom tip on the Hotbar's top frame, drawn over it), and the status icons (hunger, burden, conditions) stand in the bars' row before the HP bar, `TileGap` from it, most pressing nearest; nothing sits above the bars (developer's choice, 2026-12-09).
- Docked, the Here panel is at least `Hotbar.HEIGHT` tall, so its top lines up with the Hotbar's; with things listed it grows upward, its buttons keeping to the bottom and sharing the row's width: the Primary first, Other… last. Without room beside the Hotbar (Deck, 1024 wide) it is a strip (`HerePanel.SetStrip`, developer's choice, 2026-12-09): from the Hotbar's left edge to its right edge, or `PanelGap` short of the open pack, `PanelGap` above the Hotbar, over the HP/Pw bars, Lvl diamond and status icons, which hide while it shows (`Main.ShowVitals`, developer's choice 2026-12-09: no HP in sight while standing on things at that width), never over the Hotbar; the title and the buttons share its top line, the buttons at the right sized to their words; one thing and no feature goes in that line ("Here: Scroll labeled …"), several things or the Other… Rows go under it (the Rows in columns at least 160 wide, so the strip stays below the Hero), the strip growing upward; no divider. It draws under the Hotbar, whose Change to… grid opens over it. Its things are names only, no map symbol, as in the pick-up menu (no article, first letter up: "2 Uncursed daggers"). A long title or item name ends in "…"; it never widens the panel. Other… (and pad Ⓐ) swaps the things for the Tile's commands, `Row`s under the title (their words in line with it, `HeadingGap` below it, `RowGap` apart), and the buttons for one Secondary Back (Esc, Ⓑ); the panel grows upward and keeps its width. With the panel hidden, Ⓐ opens the Command ring on the Hero.
- Set `ClipText` before `Size` on a Label. Otherwise the label grows to fit its text and moves off centre.
