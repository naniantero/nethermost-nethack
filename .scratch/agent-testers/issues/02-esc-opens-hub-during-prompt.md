# 02 — Esc opens the Hub instead of cancelling the Core's direction prompt

Status: done
Category: bug
Size: medium
Seen in: 20261212-141213, 20261213-140731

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

2026-12-13, run 20261213-140731 (at `16531d1`, dirty): returned, in a smaller form. Both keyboard veterans needed two
Esc presses to get back to the game. Which prompt isn't on record (no screenshot at the moment). The Sokoban veteran's
own words point at an Esc that came after the prompt had already ended: travel `_` `<` ended with "no travel path",
then Esc met the plain-command branch and opened the Hub, by the developer's choice of 2026-12-10. The Dlvl 5 veteran's
case was the Map: she travelled with `_` (getpos) and also used the Map, and Esc closes only the Map first.
- soko-keys (turn 7, depth 7, clunky): "Escape opens the Hub instead of cancelling a prompt (it took two Esc presses to get back to the game)."; expected: "Esc should cancel a prompt only." The text screen at the note has no prompt and no Hub.
- soko-keys final report: "Esc opens the Hub when no prompt is open, so backing out of a prompt took two presses."
- dlvl5-keys verdict (turn 326): "Esc from the map needs two presses (map then hub)". Final report: "Esc from the map overlay needs two presses (map, then hub) to get back to the game."

Next: two `HubTest` cases to find the path. (a) `_`, `<`, `.` on a Level with no path, then Esc. (b) `_`, Ctrl-M (the
Map over getpos), Esc, Esc. Whichever leaves the Hub open after an Esc that meant "back out" gets the fix in
`Main._UnhandledInput`. For (a), an Esc within a short time of the Core's prompt ending could be dropped rather than
open the Hub. For (b), Esc on a Map opened over getpos could close the Map and cancel getpos together. If both pass,
the veteran met Esc → Hub on a plain command, as designed, and this closes again.

2026-12-13: done. Two `HubTest` probes found the path: with the Map opened over travel's getpos (Ctrl-M, the pad's Back), Esc closed only the Map and Ⓑ cancelled only getpos, so each took a second press. Both now leave both (`Main.CancelGetpos`); case "one Esc/Ⓑ on the Map over getpos closes the Map and cancels getpos" (both devices). Esc after a prompt already ended still opens the Hub, as decided 2026-12-10. Found on the way: the first travel of a game shows NetHack's getpos help menu before the cursor.
