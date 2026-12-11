# 25 — Core: each NetHack Command's label and key written once

Status: resolved
Category: dup / core (test-first)
Blocked by: 27
Risk: low: TileCommandsTests, HereActionsTests, ItemVerbsAndPromptsTests pin labels and key bytes
Audit: main-bridge-core 2.3, 3.3

## Sites
"Enhance" M-e (C/TileCommands.cs:99, 214; S/Main.cs:1563); "Pick up" `,` (C/TileCommands.cs:104, C/HereActions.cs:23, S/Main.cs:1214); "Go down/up" (C/TileCommands.cs:101, 103; C/HereActions.cs:19, 21); "Loot" M-l (C/TileCommands.cs:211, C/HereActions.cs:25); "Offer" (:212, C/HereActions.cs:36); "Sit" (:213, C/HereActions.cs:39); "Kick" ^D (C/TileCommands.cs:135, 152, 209); "Cast" Z (:157, :208, C/SpellQuestion.cs:50); "Quaff" q (:188, C/ItemVerbs.cs:47, C/HereActions.cs:28, 32); "Fire" f (:207, C/ItemVerbs.cs:33); Search `s` (C/TileCommands.cs:105, S/Main.cs:1216).

## Canonical
`TileCommands.KeysEntry(label, keys)` builds a `CommandEntry` (C/ItemVerbs.cs:89-90).

## Change
New C/Commands.cs: `public static class Commands` with one `CommandEntry` (or key) per Command: `Commands.Enhance`, `PickUp`, `GoDown`, `GoUp`, `Loot`, `Offer`, `Sit`, `Kick`, `Cast`, `Quaff`, `Fire`, `Search`. TileCommands, HereActions, ItemVerbs, SpellsList and Main use them. S/Main.cs:1563 `RunEnhance` sends `Commands.Enhance` instead of rebuilding the entry.

## Proof
Core tests unchanged and green; `-- skill`, `-- pad`, `-- door`.

## Comments
- Done: C/Commands.cs, one shared `CommandEntry` each for Enhance, PickUp, GoDown, GoUp, Loot, Offer, Sit, Kick, Cast,
  Quaff, Fire, Search; TileCommands (Hero ring, More… ring), HereActions, ItemVerbs (Quaff and Fire), SpellQuestion
  (Cast) and Main's `RunEnhance` use them; an item or spell is added with `with { Pick = … }`. `Commands.Toward(entry,
  dir)` aims a Command (Kick, and Chat and Check for traps, which drop the 3-argument `KeysEntry` overload). Nothing
  writes into an entry's `Keys` or compares entries by reference (checked by the reviewer).
- Left: Main's pad X/Y `SendKey(',')`/`SendKey('s')` send the key itself, not an entry through OnRingChosen, and
  the characters read as themselves (27's rule). RadialMenu's icon table keyed by label strings ("Kick", "Loot"…)
  is older than this ticket: a candidate for 31 or later.
- Proof: core 205 → 218 (13 new facts in CommandsTests), build 0 errors, fast suites green, skill 9, pad 23, door 10,
  hub 69.

