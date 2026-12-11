# 42 — Core: Main's pure logic (pending replies, question routing, tip text, key map), and commands as CommandEntry

Status: claimed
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

## Comments
- 42a: Core `PendingReplies` (C/PendingReplies.cs) holds what Main kept loose (`_pick`, `_answers`, `_then`, `_sheetAsked`, `_lastKey`, `_aimed`): `Expect(CommandEntry)`, `Travel(to, then)`, `PickAgain(letter)`, `Clicked(t)`, `Sent(key, snapshot)`, `Aimed`, `TravelAsked`, `Next(Snapshot, hereRows) → Reply?` (`Keys` / `Menu` / `Sheet`), `Clear()`. `Next` keeps Main's order and short-circuit (answers, item letter, keys after travel, Character sheet, things-here window; each but the answers spent on the Snapshot that reaches it). Main's AnswerNext, PickItem, AfterTravel, OpenSheet's decision and SkipHereList went; `Send(Reply)` does the sending. Until 42e the ring still hands Main a Dictionary, so OnRingChosen builds the CommandEntry for `Expect`. Changed on purpose: `ResetForNewGame` now clears what is pending (the ticket asks). Kept as it was, pinned by a fact: a travel without keys leaves the last travel's keys waiting. Facts written from the code, each guard broken once.
  Review: facts for the order past the answers (an item letter and the Character sheet wait behind an earlier reply) and for Ctrl-X followed by another window; `PromptAnswers.DirectionAsk` now names the "direction" phrase for PromptAnswers, TileCommands' Unlock answer and PendingReplies' aim rule; `Sent(Snapshot?, key)` puts the Snapshot first, as LockedDoors.Note does.
- 42b: Core `Questions.Route(Snapshot, replies, hereRows, pack, spells) → QuestionRoute(Kind, Reply / Item / Spell / Prompt)` holds the order owed reply → ItemQuestion → SpellQuestion → Menu with the prompt's ring answers; ShowQuestions switches on the kind and keeps the view calls (EndAsk, Menu.Close, CloseViews) in their old order. The prompt ring itself waits for 42f. Facts per route, each guard broken once; the Item-before-Spell order cannot be seen (no Menu is both).
  Review: Route's summary says it spends the reply; the Menu route is a named case. Gate: door "1 kicks the door" failed 4 of 5 runs on "Thwack!!" (the known flake: a kick message the check does not list), smoke "s searches" once; both passed on rerun.
- 42c: `TileCommands.TipText(s, tile, glyphName, locked, canEnhance, hintPrefix)`: the IsPlain + Describe + Hint join that Main.RefreshTip (with "🖱 right: " and Enhance) and MapScreen.TileTipText (neither) each spelled out. MapScreen keeps `TileTipText` for its null Snapshot. Facts written from the code (plain, name and hint, no hint line, the prefix, Enhance, a locked door's name), each step broken once.
  Review: Hint and IsPlain say "public for tests" (TipText is the way in); MapScreen.TileTipText is private; a fact for no prefix without a hint line. Gate: door "1 kicks the door" failed again on random causes (the pet in the way of the `l` that should say "locked", or a "Thwack!!" kick the check does not list); Kick sends plain keys, untouched by PendingReplies.
- 42d: Core `KeyMap.Command(keycode, unicode, shift, ctrl)` replaces Main's DirKeys table and KeyToCommand (now a private one-line adapter). The Core names the Godot key codes it needs (read from Godot 4.7.2: KEY_LEFT 4194319, KEY_KP_1 4194439…); a live check "ring keys: KeyMap's key codes are Godot's" (ring 8 → 9) pins them and goes red with Kp1 off by one. `meta` is left out: KeyToCommand never read it. Facts for every move key with and without Shift, Esc/Enter/KpEnter/Backspace, Ctrl+letter only for A–Z, ASCII only; each guard broken once.
  Review: the codes are written as Godot's keyboard.h builds them (`Special | n`) with a summary; KeyCodes' summary and the ring suite's say where the rule and the pin are. Left for the developer: the pin could be an xUnit fact if Core.Tests referenced GodotSharp (its `Key` members are compile-time constants).
