# 07 — Corridors are too dark to follow in the 3D view

Status: resolved
Category: clunky
Size: high
Seen in: 20261212-141213

## What players met
Four of five testers, on all three devices, couldn't see where corridors go: known corridors out of the Hero's light
are near-black, branches and dead ends don't show, and players walked into dead ends without warning or fell back on
the Map tab. The terminal shows every known corridor as `#`, so the Core does say they are known.

## Evidence
- dlvl1-pad (turn 59, depth 3): "Dark corridors with no visible path were confusing."; screenshot `20261212-141213/dlvl1-pad/screens/002.png` (turn 11)
- dlvl5-keys (turn 638, depth 6): "The dark 3D view makes corridor branches hard to spot, with no terminal-style overview map on screen, so I rely on the Map tab."; screenshot `20261212-141213/dlvl5-keys/screens/008.png` (turn 35)
- minetown-phone (turn 74, depth 5): "The 3D view is dark and only shows a thin strip"; screenshot `20261212-141213/minetown-phone/screens/007.png`
- dlvl9-pad (turn 19, depth 9): "the 3D view is so dark I can't see corridors; I hit a dead end with no hint to search."; screenshot `20261212-141213/dlvl9-pad/screens/005.png`
- dlvl9-pad verdict (turn 59): "the 3D view is too dark to see corridors"; screenshot `20261212-141213/dlvl9-pad/screens/030.png` (turn 55)

## Fix proposal
`game/Scripts/LevelView.cs`: remembered Tiles are drawn with `RememberedShade = 0.55` albedo and
`GlowRemembered = 0.12` emission (block shader, `ALBEDO = c * mix(remembered_shade, 1.0, in_view)` /
`EMISSION = c * mix(glow_remembered, glow_in_view, in_view)`), which on corridor rock reads as black at arm's length.
Give remembered corridor floor its own, higher emission floor (or a faint edge line along the corridor's sides),
so a known corridor and its branches read on the Deck while unlit room floor stays dark. This is a shade on what the
Core says is known, not a new light source, so the light rule in PRODUCT.md holds. Judge on Deck screenshots
(1280×800) of these scenarios; constants and shader only, so `scripts/bench.sh perf` should not move.

## Comments

2026-12-12: Selected 1b from 1280×800 Forward+ renders of a reconstructed dead end and a branching passage.
The block shader uses 0.65 remembered emission on corridor tops. It checks the terrain mask because rock also
uses the corridor mesh underneath. The existing fog blend fades the boost as the corridor comes into view.
