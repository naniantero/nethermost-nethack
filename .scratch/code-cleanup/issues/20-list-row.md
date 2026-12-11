# 20 — One list-row builder for Items, Spells and Favourites

Status: resolved
Category: dup
Blocked by: 16, 17
Risk: medium: layout is pixel-tested (`SpellsView.FailColumns`, T/HudLayoutTest widths). Record every row's and column's global rect before; they must match after.
Audit: hud-views-a #22-26, #31, #43, #57, #60, #73

## Sites
- Row skeleton ×3: S/ItemsView.cs:544-560; S/SpellsView.cs:424-440; S/FavouritesView.cs:340-357 (the most general: optional cap, taller body).
- Name label: S/ItemsView.cs:565-572; S/FavouritesView.cs:365-371; S/SpellsView.cs:374-385.
- `ShowRows`: S/ItemsView.cs:665-682 = S/SpellsView.cs:473-490; cursor-only S/FavouritesView.cs:375-383. `Select`: S/ItemsView.cs:648-659 = S/SpellsView.cs:492-503.
- `Layout`: S/ItemsView.cs:795-802 = S/SpellsView.cs:539-546. `ListWidth`: S/ItemsView.cs:615-626 ≈ S/SpellsView.cs:549-555 (hand-counted HBox gaps `4 * SpaceM`, `6 * SpaceM`).
- Shared helpers living in ItemsView and reached from siblings: `ItemsView.CapColumn`, `GlyphColumn`, `BadgeSize`, `MinListWidth`, `InfoWidth`, `RowHeight`, `StarButton(Action)`, `ShowStar`, `StarMark`; `SpellsView.FailColor` used by S/FavouritesView.cs:314.
- S/FavouritesView.cs:310 `b.GetChild<HBoxContainer>(0)` depends on child order.
- Info pane and constructor shell: S/ItemsView.cs:80-99, 120-142 ≈ S/SpellsView.cs:68-87, 113-139.
- Verb rows: S/ItemsView.cs:705-720, S/FavouritesView.cs:269-279, S/ContextList.cs:36-63 all start from `ItemVerbs.ForItem(it)` + `ToEntryDict`. Parallel lists `_verbEntries`/`_verbKeys`/`_verbs` (S/ItemsView.cs:70-72) and `_verbs`/`_verbKeys`/`_buttons` (S/FavouritesView.cs:36-38).

## Change (in this order, building and running the three suites between steps)
1. New S/ListRow.cs (static): `Make(string? key, float height)` → `(Button Row, HBoxContainer Box)`; `Name(TextRole, string)`; the shared consts and star helpers move here; `FailColor` moves next to `HudTheme.SchoolColor`.
2. `ListRow.Show(rows, cursor, bool prompt, bool keysHere)` and a shared `Select`.
3. `ViewTabs.AskRect(vp)` beside `ViewRect` (S/ViewTabs.cs:16-20) for the "no tabs while the Core asks" rect; `ListRow.Width(names, fixedColumns)`.
4. `ContextList.Entries(InventoryItem)` → `(CommandEntry Entry, string Key, string Label)[]` used by the three verb builders; the parallel lists become one list of that record.
5. Shell/info-pane builder for Items and Spells only if steps 1-4 left the constructors still near copies; else stop.

## Proof
`-- hub`, `-- spells`, `-- favs`, `-- layout`, `-- sheet` same counts; screenshots `HUB_SHOTS=<dir>` of Items, Spells, Favourites before and after, compared side by side.

## Comments
- Done: new `ListRow` (game/Scripts/ListRow.cs): `Make(key, height, px)` (Favourites' general skeleton; "" leaves the
  keycap column empty), `Name(role, text)`, `Show(rows, cursor, prompt, keysHere)`, `ScrollTo(scroll, rows, i)`,
  `Width(names, params columns)` (one gap per fixed column: Items' 4, Spells' 6 as before), and the shared consts and star
  helpers out of ItemsView. `FailColor` is `HudTheme.FailColor` beside `SchoolColor`. `ViewTabs.AskRect(vp)`.
  `ContextList.VerbLine(Entry, Key)` and `ContextList.Entries(item)` feed the Context list, Items and Favourites verbs;
  the parallel lists are one list each (Items keeps `(Line, Button)` pairs); the entry dictionary is made when a verb is
  picked (`ItemText.ToEntryDict` is pure). Favourites' `GetChild<HBoxContainer>(0)` is gone: `Line` returns the box.
- `Select` stays in each view (it calls the view's own ShowRows/ShowInfo); the shared part is `ListRow.ScrollTo`.
  Favourites' `ShowCursor` stays: its cursor name is `CursorGold`, not `HoverGold`.
- Step 5 skipped: the constructors share the frame/scroll/info-pane shell, but the differences are interleaved (Items'
  class column before the list, Spells' header and its scrollbar room between title and scroll, different info lines
  and Cast vs the verb box), so a shared shell would need a hook per gap.
- Left for later (reviewer): the verb keycap rule (first key if printable, bare 32/127) is one copy now but view-side,
  and the key handlers repeat the range: ticket 27 (key codes by name). `FailColor`'s 10/50 thresholds are a
  classification a Core `SpellsList` could own: not done here (moved as is).
- Proof: a throwaway no-Core probe (fixed pack, spells, favourites) dumped every visible Control's global rect for Items
  (list, a selected row, its verbs), Spells, Favourites and the Context list at 1600×900 and 1280×800: identical before
  and after each step (12 dumps). Probe removed. Gate: core 155, build 0 errors, mesh 204, level 160, parser 26, menu 16,
  ring 8, hub 69, spells 20, favs 26 (flaked once with 3, green on rerun), layout 75, sheet 28.
