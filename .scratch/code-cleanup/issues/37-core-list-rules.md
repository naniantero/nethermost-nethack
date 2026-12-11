# 37 — Core: spell, favourite and item-question rules out of the views

Status: resolved
Category: core (test-first, `mattpocock-skills:tdd`)
Risk: low
Audit: hud-views-a #30, #45, #46, #58, #59 (all but ItemsFocus); hud-views-b §4 (TextPrompt `Kind == "ext_cmd"`)

## Canonical
Views draw; rules live in `NetHack3D.Core` as pure functions over the Snapshot's types, with xUnit tests (C/ItemsList.cs `Rows(pack, tab, ask)` :119 is the Items twin of what Spells does in the view).

## Sites and change (one red-green cycle each)
- S/SpellsView.cs:391 prompt-mode filter → `SpellsList.Rows(spells, ask)` (C/SpellQuestion.cs:46-54; give `SpellsList` its own file).
- S/SpellsView.cs:462-467 fail % thresholds 10/50 → `SpellsList.FailRisk(int) → {Sure, Chancy, Likely}`; the view maps the enum to a colour.
- S/SpellsView.cs:512, S/FavouritesView.cs:311 `sp.Pw > pw` → `SpellEntry.Affordable(pw)`.
- S/FavouritesView.cs:232-241 (a typed letter when an item and a spell share it) → `Favourites.Typed(rows, cursor, letter)`; :122 item identity `Letter + Glyph` → the rule in `Favourites.IsStarred` (C/Favourites.cs:27).
- S/ItemsView.cs:286 `new ItemMenuPick(x.Index, false)` → `ItemQuestion.Answer(ItemQuestionExtra)` (C/ItemQuestion.cs:220).
- S/ItemsView.cs:638-646 `ExtraLabel` (strips "(…)" and "your " from the Core's menu line) → `ItemQuestionExtra.Label`.
- BUC as raw strings "blessed"/"uncursed"/"cursed"/"": S/ItemsView.cs:629-635, 699; S/ItemText.cs:18-24, 78 → `enum Buc` on `InventoryItem` (parsed in SnapshotParser); `itemClass == "$"` (S/ItemText.cs:42) → a named Core predicate.
- Verb key from an entry: S/ItemsView.cs:713, S/FavouritesView.cs:273, S/RadialMenu.cs:511 → `CommandEntry.KeyCap`; the typed-character mirror S/ItemsView.cs:453-455, S/SpellsView.cs:334-336, S/FavouritesView.cs:223-225 → `HudButton.Typed(InputEventKey)` → `string?`.
- `Kind == "ext_cmd"` ×7 in S/TextPrompt.cs (:108, 134, 164, 197, 284, 307, 320) → `TextInputRequest.IsExtCommand`.
- Slot ids as scattered literals (S/CharacterSheetView.cs:21-37, S/ItemText.cs:27-37, 63; C/ItemVerbs.cs:29) → `const string` ids in C/CharacterSheet.cs; `EmptyGlyph[slot.Id]` (S/CharacterSheetView.cs:363) → `TryGetValue`.

## Proof
New Core facts per rule, written before the move; `-- spells`, `-- favs`, `-- hub`, `-- sheet`, `-- text`.

## Comments
- 37a: spells, Favourites and the item question. `SpellsList` in its own file (C/SpellsList.cs) with `Rows(spells, ask)` and `RiskOf(fail) → FailRisk`; `HudTheme.FailColor` (where ticket 31 had moved the 10/50 thresholds) maps the enum. `SpellEntry.Affordable(pw)`. `Favourites.Typed(rows, cursor, letter)` → `FavouriteTyped(Row, Pick)`; item identity is `Favourites`' private `Same`, used by `IsStarred`, `SyncPack` and the new `Favourites.Holding(pack, item)` that FavouritesView uses to find its open item again. `ItemQuestion.Answer(ItemQuestionExtra)`, `ItemQuestionExtra.Label`. Each new Core fact broken once and seen red.
- 37b: `enum Buc` on `InventoryItem`, read by SnapshotParser through `ItemsList.ParseBuc`; `ItemsList.BucWord` gives NetHack's word back (ItemsView's BUC column and info line, RowName's strip); `ItemText.BucTextColor(Buc)`. `ItemsList.IsGold` for ItemText and the two live tests that skipped gold. `CommandEntry.KeyCap`: of the ticket's three verb-key sites only ContextList.Entries was left (Items and Favourites list its VerbLines since ticket 20). RadialMenu.CapOf keeps its own rule (it reads a ring Dictionary and shows a cap only for a one-key entry). The key → keycap text step has one home, `KeyCodes.Cap(key)`: used by `KeyCap`, RadialMenu.CapOf and `HudButton.Typed(InputEventKey)`, which reads the typed letter in Items, Spells and Favourites. `ItemsList.ParseBuc` is derived from `BucWord`, so the words are written once.
- 37c: `TextInputRequest.IsExtCommand` (the Kind words as consts in the record; `GetLine` public for the live tests); TextPrompt's seven `Kind == "ext_cmd"` use it. `SlotId` consts next to `InventoryItem` (Snapshot.cs, not CharacterSheet.cs: they describe `InventoryItem.Slot`, and ItemVerbs and ItemText read them too), used by CharacterSheet.SlotOrder, ItemVerbs, CharacterSheetView, ItemText and the live suites. The Core tests keep the slot words as literals: they pin the Bridge's words. `EmptyGlyph[slot.Id]` → `EmptyGlyphOf` (TryGetValue). Follow-up idea outside 37: EmptyGlyph (which class goes in a slot) could be a third field of SlotOrder.
- Commits: 37a 16630e3, 37b dfc6f38, 37c (this one).
