# 01 — Command ring: the pad can't aim Search on your own Tile

Status: resolved
Category: bug
Size: high
Seen in: 20261212-141213

## What players met
On Dlvl 9 the newcomer (pad) needed Search at a dead end. The Ⓐ ring on the Hero has six entries (Pick up, Search,
Look here, Inventory, Pray, More…). Stick NE and D-pad Up both landed on Pick up, D-pad Right and stick E on Look here.
Search was never aimed. Trying, the tester opened Pray by accident. The ring also opens with nothing aimed, so Ⓐ
right after opening does nothing visible. The tester stopped the scenario because of this.

## Evidence
- dlvl9-pad (turn 19, depth 9): "In the Ⓐ ring I can't highlight Search (the upper-right slice). Stick NE and D-pad Up both land on Pick up, D-pad Right/stick E on Look here, Down on Inventory. Search is skipped. Ring also reopens with no selection so Ⓐ right after opening does nothing visible."; screenshots `20261212-141213/dlvl9-pad/screens/010.png`, `015.png` (turn 19, Look here aimed)
- dlvl9-pad (turn 59, depth 9): "I can't select Search in the Ⓐ ring (stick NE and D-pad both skip it). I accidentally opened the Pray prompt trying."; screenshot `20261212-141213/dlvl9-pad/screens/036.png` (turn 59, Pick up aimed)
- dlvl9-pad verdict (turn 59): "Wouldn't keep playing until Search is reachable."

## Fix proposal
`game/Scripts/RadialMenu.cs`:
- Entries sit at `AngleOf(k) = -90° + 360°·k/n`. With six entries Search is at -30°, Look here at +30°. The D-pad gives
  only 0°, 90°, 180°, 270°: Right (0°) is the Search/Look here boundary and `IndexAt` rounds it to Look here, so the
  D-pad can never aim Search or More…. Make D-pad Left/Right step to the previous/next entry (clockwise) from the
  aimed one, and D-pad Up/Down aim as now.
- `HandlePad` re-aims on every `InputEventJoypadMotion`, including the ones as the stick returns. The axes come back
  one at a time (`game/Testers/AgentPort.cs` `Stick` zeroes X, then Y; a real stick passes through the same in-between
  state), so a NE push ends aimed at Up = Pick up. Aim only while the stick is tilted past a threshold (e.g. length
  ≥ 0.5) and keep the last aim while it falls back, as the doc comment already promises ("the entry stays aimed when
  it is let go").
- Add pad cases to `game/Tests/RingKeysTest.cs`: stick NE then release on a six-entry ring leaves Search aimed;
  D-pad Right twice from Pick up reaches Look here via Search.

## Comments

2026-12-12: fixed in `RadialMenu.HandlePad`. The D-pad aims its way; on a Command ring with an entry aimed, Left/Right
step to the previous/next entry (a direction ring's D-pad keeps its compass). The stick aims only past
`PadDirection.AimTilt` (0.8), so the half-way state on its way back no longer re-aims. Pad cases in `RingKeysTest`. The ring still opens with nothing aimed (A then
picks the middle entry if there is one).
