# 14 — One CommandEntry → Dictionary converter

Status: ready-for-agent
Category: dup
Risk: medium-low. First check that `OnRingChosen` reads "keys" the same way for both shapes (S/Main.cs:1441-1474: PackedInt32Array from ItemText's vs Godot Array from Main's).
Audit: hud-views-a #32; main-bridge-core 2.1

## Sites
- S/Main.cs:1789-1828 `ToEntryArray`/`ToEntryDict`: label, keys, travel, then, more, pick, answers. Used at Main.cs:205, 536, 639, 642, 1238, 1251, 1429.
- S/ItemText.cs:101-113 `ToEntryDict`: label, keys, pick only; drops Travel/Then/More/Answers. Used at S/Main.cs:177, 1212, 1563; S/ContextList.cs:37; S/FavouritesView.cs:172, 272; S/ItemsView.cs:707.

## Canonical
Main's complete one.

## Change
Move Main's `ToEntryDict`/`ToEntryArray` to ItemText (it is the view layer's CommandEntry/item text helper and views already reach it there), delete the lossy copy, point every caller at the one. Ticket 42 later removes the Dictionary round-trip altogether; this ticket only removes the second copy.

## Proof
`-- hub`, `-- favs`, `-- spells`, `-- sheet`, `-- ring`, `-- door` (the locked-door entry carries `Answers`).
