# 42 — Core: Main's pure logic (pending replies, question routing, tip text, key map), and commands as CommandEntry

Status: ready-for-agent
Category: core (test-first)
Blocked by: 14, 26, 27
Risk: medium-high: this is Main's core behaviour and has no fast test today. Each part is its own commit; write Core tests from the code's behaviour before moving.
Audit: main-bridge-core 3.4, 3.8, 3.9, 4.1, 4.7, 4.9; hud-views-b §2 (tile tip text)

## Canonical
`LockedDoors`/`SkillAdvance`: state inferred from the Core's messages lives in a Core tracker with `Note(Snapshot)` and `Clear()` (C/LockedDoors.cs:19, 56).

## Parts
a. `PendingReplies` (Core): replaces the loose fields `_pick`, `_answers`, `_then`, `_sheetAsked`, `_lastKey`, `_aimed` (S/Main.cs:126-141) and `AnswerNext` (:545-557), `PickItem` (:653-663), `AfterTravel` (:665-674), `OpenSheet`'s decision (:565-574), `SkipHereList` (:580-586). `Expect(CommandEntry)`, `ExpectSheet()`, `Reply? Next(Snapshot)` (`Key`/`Menu`/`Keys`), `Clear()`. `ResetForNewGame` (S/Main.cs:688-701) calls `Clear()`.
b. `Questions.Route(Snapshot, pack, spells)` (Core): the order "auto-answer → ItemQuestion → SpellQuestion → Menu → prompt ring" from S/Main.cs:606-633 as an enum + payload.
c. `TileCommands.TipText(s, tile, glyphName, doors, canEnhance)`: S/Main.cs:997-1008 and S/MapScreen.cs:146-155 (the same IsPlain + Describe + Hint join) both call it; the "🖱 right: " prefix is a parameter.
d. `KeyMap` (Core): S/Main.cs:1771-1787 `KeyToCommand` typed on plain values `(keycode, unicode, shift, ctrl, meta)`.
e. `Main.Run(CommandEntry)` as the one entry: views' events carry `CommandEntry` (as `HerePanel.Chosen`, `SpellsView.CastChosen` do) instead of a Dictionary (`HerePanel.OtherChosen`, `ItemsView.VerbChosen`, `FavouritesView.Chosen`, `RadialMenu.chosen`, `CharacterSheetView.chosen`); RadialMenu passes an index into the list it was opened with. `ToEntryDict`/`ToEntryArray` and `OnRingChosen`'s string-key parsing (S/Main.cs:1441-1474) go; `CommandEntry.Travel` stays a `TilePos` end to end.
f. `_promptRing` (S/Main.cs:129, reset by hand at 9 sites) → a `Purpose` set in `RadialMenu.Open`.

## Proof
Core facts per part; `-- smoke`, `-- door` (Answers), `-- ring`, `-- hub`, `-- favs`, `-- spells`, `-- sheet`, `-- pad`, `-- getpos`, `-- restart`, then `-- all`.
