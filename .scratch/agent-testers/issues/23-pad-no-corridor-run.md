# 23 — Pad walking: one step per push, and no run along a corridor

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-172124

## What players met
The pad newcomer walked Dlvl 9's long corridors one stick push per step and was worn out by it. A held stick does
repeat steps (`Main.PadStep`: the first repeat after 2 × `PadDirection.RepeatSeconds` = 0.36 s, then every 0.18 s).
But the tester tool's default push is 0.3 s (`game/Testers/AgentPort.cs` `StickHold`), so a default push is exactly one
step, and the tester may not have used its `hold`. Even held, the stick only walks one way in a straight line: at a
bend it stops against rock. The pad has nothing like the keyboard's Shift+direction run, which follows a corridor
round its bends and stops at branches, doors and monsters (`KeyMap.Command` sends Shift+arrow as the upper-case run
key). The Map tab's Ⓐ travel exists but needs a known target.

## Evidence
- dlvl9-pad (turn 44, depth 9, clunky): "Stick moves only one step per push, so walking a long corridor is many presses."; expected: "run/auto-walk along corridors."
- dlvl9-pad (turn 49, depth 9, clunky): "the slow one-step-per-push walking and 3-press search wore me out."
- dlvl9-pad final report: "The stick moves only one step per push, and a held stick does not run. Long corridors take many presses."
- screenshot `20261212-172124/dlvl9-pad/screens/007.png` (Map tab: the long west corridor walked to its dead end)

## Fix proposal
`game/Scripts/Main.cs` `PadStep`: while the right trigger is held (no map binding today; Items uses the triggers only
inside its view), a stick push sends the run key once: `char.ToUpperInvariant((char)PadInput.DirKey(v))`, the same key
`KeyMap.Command` gives Shift+arrow. Then wait for the stick to come back to centre before stepping again, so the run's
end isn't followed by extra steps. The held stick's plain walk stays as it is (the Dlvl 1 newcomer liked it). Name the
run in the `start` hint's pad text (`dotnet/NetHack3D.Core/NewcomerHints.cs`) and on `docs/design-system.md`'s pad
map. Tester side: say in the `press` tool's `hold` description (`dotnet/NetHack3D.Testers/TesterTools.cs`) that a
held stick keeps walking, so testers can tell the walk from the tool's default flick.

## Decision (developer, 2026-12-12)
Right trigger held + stick push runs (2a).

## Comments

2026-12-12: In `Main.PadStep`, a stick push on the map with the right trigger held sends the run key once (the upper-case
direction, as Shift+arrow) and then waits for the stick to come back to the centre. The plain held-stick walk is as it
was. The `start` hint's pad text names it. The testers' `press` tool can now hold a pad button while it pushes the stick
(`{"pad":"RT","stick":"E"}`), or hold a button alone (`hold`); its description says a held stick keeps walking. Case in
`PadTest`.
