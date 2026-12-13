# 84 — On the pad, nothing says how to see what a far creature is

Status: done
Category: clunky
Size: low
Seen in: 20261212-231038

## What players met
Arriving on Dlvl 11 into a crowd (issue 86), the pad newcomer couldn't tell which creatures were the worst. The `monster`
card's pad text says "Rest the cursor on it first to see what it is" (`NewcomerHints.cs`), but on the pad the only
cursor is the Map view's: resting it on a creature shows its name (`MapScreen` tile tip → `TileCommands.Describe`, the
Core's Glyph name). Nothing says so. The testers' `[view]` line says "a creature" on purpose (what the 3D view shows).

## Evidence
- dlvl9-pad (turn 555, depth 10, odd): "Creatures show only as 'a creature' so I can't tell which ones are the worst."; expected: "a way to see what each creature is from afar".
- dlvl9-pad final report: "creatures show only as \"a creature\", so I couldn't tell which were the worst."
- `dlvl9-pad/setup.log`: "hint: monster" at 23:13:19 (the card came).
- screenshots `20261212-231038/dlvl9-pad/screens/020.png`, `021.png` (turns 348–352, Dlvl 11: the outlined figures round the stairs)

## Fix proposal
`dotnet/NetHack3D.Core/NewcomerHints.cs`, the `monster` card's pad text: "Open the Map (Start, Map) and rest the cursor
on it to see what it is". With issue 81's jumps, a trigger puts the cursor on the next creature. Case in
`NewcomerHintsTests`.

## Comments

2026-12-13: done. The `monster` card's pad text: "To see what it is first, open the Map in the Hub (Start) and rest its
cursor on it". Case `NewcomerHintsTests.TheMonsterCard_TellsThePadWhereItsCursorIs`. The Map cursor's jumps are issue 81.
