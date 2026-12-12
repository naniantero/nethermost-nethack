# 24 — The welcome hint stays over the map after the player has started moving

Status: resolved
Category: clunky
Size: low
Seen in: 20261212-172124

## What players met
In Sokoban the veteran played straight away (vi-keys, a boulder push, Ctrl-D, Z, `:`, i) with the "Welcome to the
dungeon" card still in the bottom centre over the map. Game keys pass through it, so it cost no keypress. It covered
part of the Level until clicked away. The card teaches moving, and the player had already moved. A Tile-less card stays
until Got it (`NewcomerHints.Follow`: "a card about no Tile stays until Got it").

## Evidence
- soko-keys (turn 2, depth 7, good): "Minor: the welcome tip stays on screen over the map until dismissed"; the text screen shows the `[tip] "Welcome to the dungeon"` with `"With great effort you move the boulder."` in the log
- soko-keys final report: "Minor: welcome tip overlays the map until dismissed"
- screenshot `20261212-172124/soko-keys/screens/001.png` (the card over the map's bottom centre, the boulder rooms above it)

## Fix proposal
`dotnet/NetHack3D.Core/NewcomerHints.cs` `Follow`: close the `start` card once the Hero stands on another Tile than when
it opened (it has done what the card teaches). `Main.OfferHint` (`game/Scripts/Main.cs`) passes the Hero's Tile at
`Hints.Show` time. Other Tile-less cards (low HP, hungry, enhance) keep waiting for Got it, as decided. Principle 1: the
card hides the Level only as long as the task needs it. Case in `NewcomerHintsTests`.

## Decision (developer, 2026-12-12)
The welcome card closes itself once the Hero has moved (3a).

## Comments

2026-12-12: `NewcomerHints` keeps where the Hero stood when the `start` card came; `Follow` drops it once she stands
anywhere else. Other Tile-less cards still wait for Got it. Case in `NewcomerHintsTests`.
