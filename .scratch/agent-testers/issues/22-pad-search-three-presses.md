# 22 — Searching on the pad: the ring doesn't show Ⓨ, and there is no repeat or count

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261212-172124

## What players met
At a dead end the pad newcomer searched through the Hero's Command ring: Ⓐ, stick NE to Search, Ⓐ. That is three
inputs for one turn of searching, and they did it about 12 times. Ⓨ already searches in one press
(`Main.PadButton`, `case JoyButton.Y: SendKey('s')`), but on the pad the ring draws no keycaps (`RadialMenu.CapOf`
returns null while the pad was used last), so nothing on the ring's Search slice names Ⓨ. There is no pad way to search
several turns at once: the ring's More… and Actions offer no count, while a keyboard player types `10s`.

## Evidence
- dlvl9-pad (turn 44, depth 9, clunky): "Searching for hidden passages in a dead-end corridor takes 3 presses per single turn (A, stick NE, A)."; expected: "Search repeat (hold or count)"
- dlvl9-pad (turn 49, depth 9, clunky): "the slow one-step-per-push walking and 3-press search wore me out. Would play more if search could repeat."
- dlvl9-pad final report: "Search needs 3 presses per turn (A, stick NE, A) and has no repeat or count. The ring's More/Actions submenus offer no count either."
- screenshot `20261212-172124/dlvl9-pad/screens/005.png` (the Hero's ring: Search in the upper right, no button shown on it)

## Fix proposal
- `game/Scripts/RadialMenu.cs` `CapOf`: while `HudButton.PadKeys()`, give an entry the face button that already sends
  its Command directly (Search → Ⓨ, from `Main.PadButton`), drawn as the keycap is for keys. It teaches the shortcut
  where the newcomer looks and costs nobody a press (principle 2).
- `game/Scripts/Main.cs` `PadButton` / `PadStep`: Ⓨ held past about 0.5 s sends a counted search (`2`, `0`, `s`, as
  a keyboard player's `20s`). The Core interrupts a counted search itself (a hostile next to the Hero, or HP refilled as
  in issue 15), so a held button doesn't search on through a fight. A tap stays one `s`. Name it in the `dead_end` hint's pad text in
  `dotnet/NetHack3D.Core/NewcomerHints.cs` ("press Ⓨ, or hold it to search for a while").
- Tests: a `RingKeysTest` case that a pad ring's Search entry carries Ⓨ; a pad case that a held Ⓨ sends `20s`.
