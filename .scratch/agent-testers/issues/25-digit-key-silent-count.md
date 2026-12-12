# 25 — A digit key does nothing visible

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-172124

## What players met
The veteran pressed the top-row 4 in Sokoban and saw nothing happen.

## Evidence
- soko-keys (turn 2, depth 7, good): "number key 4 silently did nothing."
- soko-keys final report: "numeric key 4 does nothing without feedback."

## Fix proposal
None. With `number_pad` off (the terminal default; `game/nethackrc` doesn't set it), a digit starts a count for the
next command. The Core shows "Count: N" only once the count passes 9 (`third_party/NetHack/src/cmd.c` `get_count`:
`if (cnt > 9 || backspaced || echoalways)`), so a lone 4 is silent in the terminal too. `KeyMap.Command` passes the
top-row digit to the Core unchanged, and the keypad's 4 moves west. ADR 0003.
