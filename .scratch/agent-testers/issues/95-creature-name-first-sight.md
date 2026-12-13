# 95 — A creature's name shows only when the Map cursor rests on it

Status: wontfix
Category: clunky
Size: low
Seen in: 20261213-140731

## What players met
The Dlvl 9 newcomer learnt from the `monster` card to open the Map and rest its cursor on a creature (issue 84's
fix). It worked ("shrieker"), and she liked it. She still wanted the name when a creature first appears, not after a
trip into the Hub. She also had no sense of how hurt the imp she fought was. That one is NetHack's: the terminal shows
no monster health either.

## Evidence
- dlvl9-pad (turn 223, depth 10, good): "Resting the map cursor on a monster names it (shrieker) and the travel cursor works well. Nice way to check before attacking. Wish the name showed when the monster first appears." Text screen: `[map] ... "shrieker"  "Attack · Chat"`.
- dlvl9-pad (turn 72, depth 9, good): "Imp fight took many presses with no feedback on how hurt it is."
- dlvl9-pad final report: "Monsters are not named when they first appear."

## Fix proposal
Developer's choice, newcomer-only either way (principle 2: hints can be off).
- Smallest: the `monster` card in `dotnet/NetHack3D.Core/NewcomerHints.cs` names the creature it points at in its
  title ("A jackal!"), from the Glyph name the card already reads (`glyphName`, `Hostiles.IsHostileName`). It is
  one-time, so this names only the first.
- Wider: while hints are on, a short fading name label over a hostile the first time it comes into view on a Level
  (`game/Scripts/LevelView.cs` and the `HudTip` style), from the Core's Glyph name (principle 4). Monster health stays
  hidden, as in NetHack.

## Decision (2026-12-13)
Developer: wontfix. The messages name a creature once it acts, the 3D model shows what it is at a distance (as the
letter does in NetHack), and the Map cursor names it on demand. No first-sight label or named card.
