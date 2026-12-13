# 98 — The Hub reopens with the last view lit

Status: done
Category: taste
Size: low
Seen in: 20261213-140731

## What players met
The Dlvl 9 newcomer opened the Hub for Items. The Hub lights the view picked last (`HubView.Open` → `Highlight(_hi)`),
which was the Map, so Ⓐ opened the Map. She then stepped LB three times through the views to Items. The rose answers
the stick (Items is west: Start, stick W, Ⓐ), but she didn't use it.

## Evidence
- dlvl9-pad (turn 72, depth 9, good): "I had to go Start > Map-tab > LB LB LB to reach Items because the hub reopens on the last tab"

## Fix proposal
None needed: remembering the last view saves a repeat visit a press, and the stick reaches any view in the same three
presses. If the developer prefers a fixed start, `HubView.Open` could light Items every time. That is a preference
either way, with no principle behind it.

## Decision (2026-12-13)
Developer: change it. `HubView.Open` lights Items every time. Cost: a repeat visit to another view takes a press more.

## Comments

2026-12-13: done. `HubView.Open` lights Items every time. Case in `HubTest` ("it opens with Items lit every time, not the last pick"); design-system.md (the Hub) follows.
