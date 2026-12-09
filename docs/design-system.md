# HUD design system

Forged Bronze & Obsidian. The tokens are defined in `game/Scripts/HudTheme.cs`. Use a token,
not a raw number. If no token fits, add one here and in HudTheme.

## Spacing: 4-px grid

| Token | px | Where |
|---|---|---|
| `SpaceXs` | 2 | hairline nudges only |
| `SpaceS` / `HeadingGap` | 4 | icon to its text; section heading to its tiles |
| `SpaceM` | 8 | items in a row; tabs to the slots |
| `TilePad` | 6 | a slot's or tile's frame to its content (glyph, name, letter) |
| `TileGap` | 6 | between tiles and slots, in both directions |
| `SpaceL` / `Edge` / `PanelPad` / `SectionGap` | 12 | screen edge to a docked panel; a docked panel's frame to its content; between groups in a panel |
| `PopoverPad` | 8 | inside lists, tips, menus |
| `SpaceXl` / `PanelGap` | 16 | between two docked panels (Minimap and pack); between cells of an info row |
| `SpaceXxl` | 24 | major breaks, dialogs |

## Type scale (serif, `Vitals.TextLabel`)

| Token | px | Where |
|---|---|---|
| `TextCaption` | 11 | F-keys, item letters, counts, slot names (shrinks to 9 at most, to fit a slot) |
| `TextSmall` | 12 | item names on pack tiles |
| `TextBody` | 14 | info rows (Dlvl, gold, turn, AC), list rows, section headings |
| `TextTitle` | 16 | tip and list headers |
| `TextDisplay` | 20 | single large numbers |

Item names are shown with a capital first letter: "Gold pieces", "+1 Spear" (`InventoryColumn.Capitalise`).
Section headings use title case ("Comestibles").

## Surfaces

| Role | Look | Used by |
|---|---|---|
| Docked panel | `ApplyPanelShader`, `ObsidianBg`, 2 px bronze frame, `PanelPad` | Minimap, pack, Hotbar |
| Popover | `ApplyPanelShader`, `ObsidianDeep`, `PopoverPad` | tips, context lists, hotbar menu |
| Slot / tile | `ApplySlotShader` + `AttachSlotJuice`; frame colour shows state (BUC, filled) | pack tiles, hotbar slots |
| Icon button | a slot frame under a 22 px gold SVG icon, with hover sheen and press punch | ⚙ settings, map button |
| Text button | `InventoryColumn.StyleButton`: no frame, gold on hover | list rows, page arrows |

## Layout rules

- Text in a tile or slot is vertically centred in its own space. A slot name sits `TilePad` above the bottom.
- Corner marks (letter, count) are `TilePad - 1` in from the frame. Badges stay inside the tile.
- Icons are 24×24 white SVGs (1.85 stroke, 14% fill), tinted with Modulate, drawn at 14 px (badges) or 22 px (commands).
- Set `ClipText` before `Size` on a Label. Otherwise the label grows to fit its text and moves off centre.
