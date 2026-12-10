# 25 — Core: each NetHack Command's label and key written once

Status: ready-for-agent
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
