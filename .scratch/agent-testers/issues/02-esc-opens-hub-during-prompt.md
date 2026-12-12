# 02 — Esc opens the Hub instead of cancelling the Core's direction prompt

Status: resolved
Category: bug
Size: high
Seen in: 20261212-141213

## What players met
The veteran pressed Ctrl-D (kick); the Core asked "In what direction?". Esc did not cancel it: it opened the Hub,
and a second Esc closed the Hub. The prompt stayed pending until a direction was given. In the terminal game Esc
aborts the prompt. The tester called it "the main thing that would annoy me".

## Evidence
- soko-keys (turn 2, depth 7): "After Ctrl-D (\"In what direction?\"), Esc does not cancel the prompt; it just toggles the Hub menu open and closed. In the terminal Esc aborts the prompt. I had to answer the direction to get out." The text screen at that note shows `[message log] "In what direction?"` and `[hub]` open.
- soko-keys verdict (turn 3): "The Esc-in-prompt problem is the main thing that would annoy me. I'd keep playing if that were fixed."

## Fix proposal
`game/Scripts/Main.cs` `_UnhandledInput`, the Esc branch (around line 849, "Nothing else waits for this Esc"):
something does wait. When the Core is asking (`_snap is { Prompt.Length: > 0 }`, or any pending question that has no
view of its own), send `KeyCodes.Esc` to the Core with `SendKey` instead of `ToggleHub()`. Keep Esc → Hub only when
the Core waits on a plain command. Add a case to the keys tests: Ctrl-D, Esc → no prompt left, Hub closed.
Principle 2 (a veteran loses no speed).

## Comments

2026-12-12: fixed in `Main._UnhandledInput`: Esc while `Snapshot.Prompt` is set goes to the Core as Esc; the Hub
opens only when the Core waits on a plain command. Case in `HubTest` (Ctrl-D, Esc → no prompt, Hub shut).

2026-12-12: no tester has reached it since (soko-keys stops at turn 2); `HubTest`'s case stands in for that (developer's
choice 3b).
