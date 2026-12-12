# 06 — Travel `_` then `>` once left the cursor on the Hero

Status: wontfix
Category: bug
Size: low
Seen in: 20261212-141213

## What players met
On Dlvl 5 the veteran pressed `_` then `>` to put the travel cursor on the down stairs; the cursor stayed on the
Hero and `.` answered "You are already here." Later `_` then `<` worked. The tester was unsure whether the first try
failed from keys sent too fast. The message log at the failure also holds "Count: 20".

## Evidence
- dlvl5-keys (turn 19, depth 5): "Travel \"_\" then \">\" should jump the cursor to the staircase like the terminal game; here the cursor stayed on me and \".\" said \"You are already here.\""
- dlvl5-keys (turn 176, depth 6): "Correction: \"_\" then \"<\" does jump the cursor to the staircase and \".\" travels there … Earlier \"_>\" failed probably because I sent both keys in one type call too fast, or the > key behaves differently."

## Fix proposal
Unconfirmed. `dotnet/NetHack3D.Core/GetposCursor.cs` `KeyAction` passes `>` to the Core like `<`, so the HUD looks
right. Add a case to `game/Tests/GetposTest.cs`: `_`, `>` on a Level with stairs down in view moves the getpos cursor
there (and the same after a count, `20` then `_`). If it passes, close this as tester input timing.

## Comments

2026-12-12: not reproduced. `GetposTest` types `_ >` and `20 _ >` the way the agent port's `type` does (one key
event per character, 0.15 s apart) on a mapped Level: both put travel's cursor on the stairs down. Closed as tester
input timing; the case stays as a guard.
