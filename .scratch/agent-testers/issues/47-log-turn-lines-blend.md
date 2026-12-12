# 47 — The message log doesn't set this press's lines apart

Status: done
Category: clunky
Size: low
Seen in: 20261212-193558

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
