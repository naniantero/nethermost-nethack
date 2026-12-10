# 45 — Main: runtime files, step queue, HUD layout, command sender leave the file

Status: ready-for-agent
Category: split
Blocked by: 42, 44
Risk: medium; one extraction per commit
Audit: main-bridge-core 4.1 (the responsibility map: use its line ranges and interfaces), 4.2 (`_Ready`), 4.11

## Extractions (each its own commit, in this order)
a. `RuntimeFiles` (static): S/Main.cs:20-21, 309-409, 1037-1040. `Prepare(runtimeDir, character, debug)`, `HasSave(dir)`, `DeleteSaves(dir)`, `PruneDeadLocks(dir)`; `PruneDeadLocks`/`ProcessAlive` (:328-372) are pure System.IO: Core, with a unit test (T/RestartTest covers them live).
b. `StepQueue` (plain class): S/Main.cs:44, 139-140, 411-462, 1347-1352. `Push`, `Tick(double)`, `Flush()`, `Busy`, `event Apply`.
c. `HudLayout` (Node): S/Main.cs:1494-1514, 1595-1616. `PlaceCorners()`, `LayoutBottom()`, `StackTop`.
d. `CommandSender`: S/Main.cs:1435-1492, 1516-1589. `Key(int)`, `Menu(int[])`, `Click(TilePos)`, `Run(CommandEntry)`; owns `_awaiting`. The three senders stay the only way to the Core (convention: views raise an event, Main sends).
e. `_Ready` (S/Main.cs:143-307, 165 lines) → `BuildHud()`, `WireEvents()`, `StartGame()`; the two null-guards that exist only because of construction order (:1500-1501, :1602-1603) go if the order allows.

## Leave
The error handling gaps in a. (ignored results, null `FileAccess`) are ticket 51: move the code as it is.

## Proof
After each: `-- restart`, `-- travel`, `-- smoke`, `-- layout`, `-- settings`; at the end `-- all`. Main.cs under ~900 lines.
