# 10 — A pad newcomer isn't told that dead ends need searching, or that Ⓨ searches

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-141213, 20261212-172124

## What players met
The newcomer reached two dead ends on Dlvl 9, guessed Search was the way on, and could only look for it in the ring
(issue 01). Nothing in the game said a dead end hides a passage, and nothing named Ⓨ, which already searches on the
pad.

## Evidence
- dlvl9-pad (turn 19, depth 9): "I hit a dead end with no hint to search."
- dlvl9-pad (turn 59, depth 9): "The game never tells a newcomer that dead ends need searching."; expected: "A reachable Search slice, or a hint about dead ends."

## Fix proposal
Pad Ⓨ sends `s` (`game/Scripts/Main.cs` `PadButton`, `case JoyButton.Y: SendKey('s')`), but the only hint naming Ⓨ
is the low-HP one ("rest (Ⓨ)"); the start hint names the stick, Ⓐ and Start only.
`dotnet/NetHack3D.Core/NewcomerHints.cs`: add a `dead_end` hint when the Hero stands on a corridor Tile with one known
walkable neighbour and no door or stairs in view: "Dead end? Search here a few times (Ⓨ / s / touch and hold
yourself, Search): hidden doors and corridors show up." Add its id to `Ids`. Hints are off for veterans who turn
them off, so no keypress is added (principle 2).

## Comments

2026-12-12: a `dead_end` newcomer hint: the Hero on a corridor with rock or wall on 7 of 8 sides. Pad: "Press Ⓨ a
few times to search here"; keys: s (or 10s); touch: the Hero's ring, Search. Cases in `NewcomerHintsTests`.

2026-12-12, run 20261212-172124 (at `c1c3e7b`, the `dead_end` hint in): returned. On the same seed-4201 Dlvl 9 the
newcomer reached both dead ends from the start room and again wrote that nothing hinted to search. They searched
about 12 times through the ring (Ⓐ, stick NE, Ⓐ: 3 presses a turn), so they never learnt that Ⓨ searches, which is
what the hint says.
- dlvl9-pad (turn 44, depth 9, clunky): "Searching for hidden passages in a dead-end corridor takes 3 presses per single turn (A, stick NE, A). Both corridors from the start room dead-end with no hint."
- dlvl9-pad final report: "Dead-end corridors give no hint to search."
- The text screens at turns 44 and 49 have no `[tip]` section; screenshot `20261212-172124/dlvl9-pad/screens/007.png` (Map tab, the Hero at the corridor's south end).
Unconfirmed whether the card fired: it is one-time, and the turn-2 screen already shows no welcome tip, so the tester
may have dismissed it unread or pressed "No more hints". The runner deletes the run's hints file at teardown. Check first:
replay seed 4201 to the dead end with hints on. If `AtDeadEnd` stays false there, look at what `Snapshot.Terrain`
holds for the Hero's own Tile and its unseen neighbours (the test fixture fills everything with seen `Stone`). If it
fires, the card's words are fine and the newcomer missed it. Then show Ⓨ on the ring's Search entry as well
(issue 22), so the shortcut is taught where they look.

2026-12-12, diagnosis: from screenshot 007, the start room's east corridor ends one step past a bend, so the Hero
there had corridor on her west and north-west. `AtDeadEnd` wanted rock on 7 of 8 sides, so it never fired at that end.
The south end (one open side) would have fired, unless a card was already up or hints were off: the hints file is gone,
so that is unknown. Fixed: a dead end is one open neighbour, or two side by side round the Hero (a bend's corner has its
two apart). Cases in `NewcomerHintsTests`. The runner now logs each hint card coming and going in `setup.log`, and starts
the hints afresh after its setup (`Main.RestartHints`: the setup's own Snapshots met the welcome card before the
teleport). The pad text names the hold (issue 22).
