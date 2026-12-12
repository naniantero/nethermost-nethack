# 42 — On the pad, nothing offers Open for a closed door

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261212-193558

## What players met
The pad newcomer met closed doors on Dlvl 9 and 10. Pushing into one said "That door is closed." (an RT run; NetHack
doesn't auto-open during a run, issue 52) or "The door resists!", and it opened only on a later push. They looked
for Open and found none: the Ⓐ ring is the Hero's own Tile (Pick up, Search, Look here, Inventory, Pray, More…), and
More… → Actions lists Fire, Cast, Kick, Chat, Loot, Offer, Sit, Engrave. Open exists only in a neighbouring door
Tile's ring (`TileCommands.ForTile`, "Open" = `o` + direction), which the pad can't open. They kicked the door instead
("Whammm!!"). The `door` card's pad text says "Walk into it to open it", but not that a run won't.

## Evidence
- dlvl9-pad (turn 42, depth 9, confused): "Walking into a closed door just says \"That door is closed.\" No Open option in the A ring or Actions list (Fire, Cast, Kick, Chat, Loot, Offer, Sit, Engrave). I ended up kicking it."; expected: "Walking into a door opens it, or a clear Open button." Text screen: log "Whammm!!", `[view] a door 1 W`.
- dlvl9-pad final report: "A closed door gives \"That door is closed.\" on the first push and only opens on a later push."
- screenshot `20261212-193558/dlvl9-pad/screens/032.png` (turn 385: "The door resists!", then "The door opens.")

## Fix proposal
- `dotnet/NetHack3D.Core/TileCommands.cs` `ForTile`, the Hero's own Tile: when a closed door is beside the Hero, add
  "Open" (`o`; the Core asks the direction and the prompt ring answers it), and "Close" beside an open door. Also add
  Open and Close to `More()` → Actions. Only existing Commands, no press added anywhere.
- `dotnet/NetHack3D.Core/NewcomerHints.cs`, the `door` card's pad text: "Push the stick into it to open it (an RT run
  stops in front of doors). Locked? …".
- Cases in `TileCommandsTests` (a closed door beside the Hero puts Open in the Hero's ring) and `NewcomerHintsTests`.
