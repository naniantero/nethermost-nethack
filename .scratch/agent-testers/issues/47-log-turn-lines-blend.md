# 47 — The message log doesn't set this press's lines apart

Status: done
Category: clunky
Size: low
Seen in: 20261212-193558, 20261213-140731

## What players met
In fights the pad newcomer saw five or six lines in the log after each press and couldn't tell which were new.
`game/Scripts/MessageLog.cs` keeps up to six lines and fades a line by time (`HOLD` 6 s, then `FADE` 3 s). At a
pad's pace every line on screen is still in its hold, so last turn's lines look like this turn's.

## Evidence
- dlvl9-pad (turn 191, depth 9, odd): "The message log shows 5-6 lines per press so it's hard to tell what happened this turn vs before."; expected: "a clearer per-turn combat log." Text screen: six gecko lines in `[message log]`.
- dlvl9-pad verdict (turn 592): "six combat lines per press"
- screenshot `20261212-193558/dlvl9-pad/screens/014.png` (turn 143: six fight lines, all near full strength)

## Fix proposal
`game/Scripts/MessageLog.cs` `Apply`: when a Snapshot brings new lines, drop the lines from earlier Snapshots at once
to a reduced alpha (e.g. `HudTheme.FadedAlpha`), so this press's lines stand out; the time fade goes on from there.
No line is dropped (principle 4), and the history window is unchanged. A case in the log's tests.

## Comments

2026-12-12: Fixed: `MessageLog.Apply`: a Snapshot with new lines drops the lines before it to `HudTheme.FadedAlpha` at once; the time fade goes on. Check in `HudLayoutTest`.

2026-12-13, run 20261213-140731 (at `16531d1`, dirty): returned, for a move that says nothing. In Sokoban the veteran
pushed a boulder ("With great effort you move the boulder."), then stepped on without pushing. The line stayed at full
strength, as if the step had pushed again. `MessageLog.Apply` calls `MarkEarlier` only when the Snapshot brings lines
(`if (s.Messages.Count > 0)`). A silent step brings none, so the last line keeps its 6 s hold (`HOLD`) at full
strength. The testers' text view lists a faded line like a fresh one (`HudWalker` reads no alpha on a log line).
- soko-keys (turn 7, depth 7, clunky): "Also, the \"With great effort you move the boulder\" message stayed after I moved without pushing."
- soko-keys final report: "The \"With great effort you move the boulder\" message stayed on screen after I moved without pushing a boulder."

Next: `game/Scripts/MessageLog.cs` `Apply`: also `MarkEarlier()` when the Snapshot's turn moved on (`StatusLine.Turn`)
with no new lines. Then every line from an earlier turn reads as earlier, whether this turn spoke or not.
`game/Testers/HudWalker.cs`: a log line drawn at `FadedAlpha` reads "(dimmed)", as faded buttons do. Cases in
`HudLayoutTest` (a silent step dims the line) and `AgentViewTest`.

2026-12-13: Fixed: `MessageLog.Apply` also calls `MarkEarlier` when the Snapshot's turn (`StatusLine.Turn`) moved on,
so a silent step dims the line before it; a Snapshot in the same turn (a prompt) doesn't. `HudWalker` reads a log line
at `FadedAlpha` as "(dimmed)". Checks in `HudLayoutTest` and `AgentViewTest`.
