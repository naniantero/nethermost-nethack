# 79 — The Items list shows what is wielded or worn only by an icon's colour

Status: done
Category: bug
Size: medium
Seen in: 20261212-231038

## What players met
The Dlvl 9 newcomer believed she started with nothing in hand and "fought bare-handed for ages". She found her weapon's
state only by opening the item. The list row drops the Core's "(weapon in hand)" (`ItemsList.RowName` cuts at " (") and
shows the state only as the class icon tinted gold instead of sepia (`ItemText.RowTint`, `ItemsView.RowIcon`). The words
come back only in the item's info pane (`ItemsList.WornAs`). PRODUCT.md: "state never carried by colour alone". The
testers' text view reads no tint at all, so there the list says nothing.

Not confirmed that she was unarmed: `setup.log` has "worn: a long sword (weapon)" (the wished +3 long sword wielded
before turn 1), and she wrote "with my spear" at turn 27, which a Valkyrie's kit doesn't hold. What she wielded at
turn ~90 isn't on record. Either way the list didn't tell her.

## Evidence
- dlvl9-pad (turn 90, depth 9, clunky): "I started with no weapon in hand. Nothing told me; I fought bare-handed for ages and nearly died (HP 2). The item list only shows Wield/not-wielded when I open that item. Found Wield in Hub > Items > item > Ⓐ."; expected: "A hint at the start: 'you are not wielding anything', or a wielded marker in the list."
- dlvl9-pad (turn 27, depth 9, confused): "Missed the rock mole about 15 times in a row with my spear. ... Some hint about to-hit, or what weapon I'm holding."
- dlvl9-pad final report: "The item list only shows \"Wield\" when you open an item; nothing says \"you are not wielding anything\"."
- `dlvl9-pad/setup.log`: "worn: a long sword (weapon)", "worn: a dwarvish mithril-coat (body)", "worn: a hexagonal amulet (amulet)".

## Fix proposal
`game/Scripts/ItemsView.cs` (the row builder beside the BUC word): for an item with a `Slot`, add a short caption from
`ItemsList.WornAs` ("Weapon in hand", "Being worn"; or the slot's badge icon from `ItemText.BadgeIcons` plus that word),
so the state has words, not only the gold tint. Same in `FavouritesView` rows. `game/Testers/HudWalker.cs` then reads
it as text. Document it in `docs/design-system.md` (Items view row). A case in `AgentViewTest` (a wielded row reads
"in hand"). No press added.

## Comments

2026-12-13: done. Items view and Favourites rows show the slot word in capitals (`ItemsList.SlotWord`: WIELDED, ALTERNATE,
QUIVERED, WORN; `Caption`, `GoldAccent`) before the BUC word; the star column keeps its room on every row so the words
line up. The testers' text reads it ("+1 Quarterstaff WIELDED BLESSED"). Cases `ItemsListTests`, `AgentViewTest`;
`docs/design-system.md` (Items view, Favourites, `Caption`). Why she thought she was bare-handed: `setup.log` has the long
sword wielded from the start and the diary names a spear no Valkyrie carries; the list never said, which this fixes.
Nothing else on record.
