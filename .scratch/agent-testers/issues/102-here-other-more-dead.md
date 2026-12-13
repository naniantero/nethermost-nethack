# 102 — The Here panel's Other… has a More… row that does nothing

Status: needs-triage
Category: bug
Size: high
Seen in: 20261213-175338

## What players met
At 6/50 HP, blind, with a giant spider and a raven on her, the Dlvl 9 pad newcomer stood on 14 gold and pressed Ⓐ to
find Pray. The Here panel showed (things lie there), so Ⓐ opened its Other… grid: Pick up, Search, Look here,
Inventory, More…. Ⓐ on More… closed the grid back to the panel's first view and nothing else happened. Pray lives in
More… (issue 51), and the low-HP card's pad text points there ("Pray (Ⓐ, More…)"). She died a turn later.

Why: `HerePanel.PickOther` closes the grid and raises `OtherChosen` with the row's entry; `Main` wires it to `Run`
(`Here.OtherChosen += Run`, `game/Scripts/Main.cs` line ~207). The More… entry (`TileCommands.ForTile` adds
`new CommandEntry("More…", More: More())`) has no `Keys` and no `Travel`, so `Run` sends nothing. In the Command ring
(when no Here panel shows) More… opens its sub-ring, so the gap is the Here panel only, which shows on every Tile with
something on it. `HudLayoutTest`'s `OtherCmds` lists "More…" but no case presses it.

## Evidence
- dlvl9-pad (turn 321, depth 11, broken): "The tile menu (A on my square) has Pick up/Search/Look here/Inventory/More... and pressing A on \"More...\" just closes it back to the first panel, no Pray."; expected: "A visible Pray option when HP is critical, and More... that actually opens something."
- dlvl9-pad (turn 321, depth 11, clunky): "no potions left, no findable pray."
- screenshot `20261213-175338/dlvl9-pad/screens/016.png` (turn 320, HP 6/50: "14 GOLD PIECES", the grid Pick up · Search · Look here · Inventory · More…, Inventory focused); `017.png` (same turn: the panel back to Ⓧ Pick up · Ⓐ Other…)
- `20261213-175338/dlvl9-pad/end.json`: died, depth 11, turn 321

## Fix proposal
`game/Scripts/Main.cs`: wire `Here.OtherChosen` to a handler that, for an entry with `More`, opens the next level
instead of running it: `Here.OpenOther(entry.More, pad)` with a Back that returns to the level above
(`game/Scripts/HerePanel.cs`: keep a stack of shown levels; `CloseOther` pops one level, the Back button and Ⓑ
follow it). Other entries still go to `Run`. Same path for the keys' cursor and a click. Cases in `HudLayoutTest`
(More… → Items / Wear / Actions / Info / Pray / # Command; Back returns to the Tile's commands) and a pad case
(Ⓐ on More…, Ⓐ on Pray, then NetHack's "Are you sure you want to pray?").
