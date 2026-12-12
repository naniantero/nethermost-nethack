# 41 — The pet looks like any other creature

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261212-193558

## What players met
Nothing on the 3D view marks the Hero's pet. The Core's map names it ("tame little dog"; `Hostiles` reads that
prefix), but `game/Scripts/LevelView.cs` draws a pet like any monster of its kind. The veteran, at turn 3 on Dlvl 5,
took the only creature beside them for a hostile, used `F` + `u` and killed their own dog Hachi ("You dishonorably
attack the innocent! ... You kill poor Hachi!", a Luck penalty). `F` asks nothing before attacking a pet: that is
NetHack's. The newcomer on Dlvl 1 had a creature beside them from the first turn and never learned it was their
kitten. The testers' `[view]` line says "a creature" for every monster (`ViewSummary`: "what a player tells from the 3D
view"), which matches the screen.

The veteran also felt the "A monster!" card came up on the pet. `NewcomerHints` skips tame monsters
(`Hostiles.IsHostileName`); `setup.log` has "hint: monster" at 19:36:53, before the kill note, with another creature in
view 6 W 1 N. Unconfirmed.

## Evidence
- dlvl5-keys (turn 3, depth 5, odd): "the only adjacent creature was my dog. I used F+u assuming a hostile and killed Hachi (Luck penalty). The view line says only \"a creature\", no pet marker, and the monster tip popped up on a pet."; expected: "Pet clearly distinguished from hostiles in the view summary." Screenshot `20261212-193558/dlvl5-keys/screens/001.png` (turn 3, after the kill)
- dlvl5-keys verdict (turn 583): "the room-wide view line does not mark pets/peacefuls"
- dlvl1-pad final report: "The first-turn \"creature\" was never identified for me."; text screen `[view] ... a creature 7 W`; screenshot `20261212-193558/dlvl1-pad/screens/002.png` (turn 11, the kitten beside the Hero)

## Fix proposal
- `game/Scripts/LevelView.cs`: a small mark under a monster whose Glyph is a pet (the name starts "tame "; the same
  test as `dotnet/NetHack3D.Core/Hostiles.cs`), e.g. a soft gold ring on the floor at its feet, from the design
  system's palette. Principle 4: the Core says it's tame. Add the mark to `docs/design-system.md`.
- `dotnet/NetHack3D.Core/Testers/ViewSummary.cs`: "your pet 2 E" where that mark is drawn.
- Optional: a one-time `pet` card in `dotnet/NetHack3D.Core/NewcomerHints.cs` pointing at the pet on the first
  turns ("Your pet: it fights beside you; walking into it swaps places"). Hints cost a veteran nothing.
- Cases: `LevelViewTests` (a tame Glyph gets the mark), `ViewSummaryTests`.
