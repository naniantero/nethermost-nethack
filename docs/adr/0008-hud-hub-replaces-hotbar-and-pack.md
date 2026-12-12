---
Status: accepted (supersedes ADR 0007's Hotbar and always-on inventory column)
---

# A Hub of full-screen views replaces the Hotbar and the pack column

The HUD drops the Hotbar and the always-on inventory column. One input (pad Start, Tab, the
top-right Hub button) opens the Hub, a 4-way choice: ← Items, → Spells, ↑ Character, ↓ Map. Each
is a full-screen view over the dimmed 3D world. Quick access comes from Favourites: a short list
of starred items and spells that opens with one input (pad D-pad ↑, a star button by the Here
panel, a key). The bottom of the screen keeps only the Here panel, centred, and vitals that fade
while HP and Pw are full and nothing is wrong. The right edge keeps only the minimap. The Command
ring, the Here panel and every NetHack key (`i`, `+`, `^X`…) stay as they are. Decided in a
grilling session on 2026-12-09; spec in `.scratch/hud-hub/spec.md`.

Why: NetHack is turn-based, so an extra press costs no game time, and a one-press quick-use bar
buys little. It costs a lot: at 1280×800 the Hotbar, pack and vitals took the bottom and right of
the screen and kept running into each other (the Here panel became a strip that hides the
vitals). It also needed Hotbar Chords on the pad, which newcomers can't discover. The dungeon is
the subject (PRODUCT.md), so the HUD shows nothing the player didn't ask for.

ADR 0007 still holds for the rest: equal inputs, every UI action as the Core's own keys or Menu
pick, the minimap, the Character sheet and tips everywhere. The item views follow SkyUI's
row-and-column lists, not vanilla Skyrim's, and no art is taken from either.

## Considered options

- **Keep ADR 0007's layout and tune it**: rejected. Five commits of layout fixes at 1024 wide
  (Here strip over the vitals) showed the bottom row has no room on the Deck.
- **A one-press bar alongside the Hub**: rejected. It brings back the crowding for a speed that a
  turn-based game doesn't need. Favourites take its place at two presses.
- **Vanilla Skyrim's item list (names only, a 3D model of the item)**: rejected. NetHack players
  need the letter, BUC and worn state at a glance, so the views use rows with columns.

## Consequences

- Hotbar, Hotbar Chord, Pin, Inventory column and pad focus areas go from the HUD and GLOSSARY.
  F1–F12, LT/RT on the map and LB/RB on the map are left without a binding.
- On the map the D-pad no longer moves the Hero (D-pad ↑ opens Favourites); the left stick does.
- The Core's "What do you want to …? [fgh or ?*]" questions open the Items view filtered, instead
  of lighting the pack column.
- Vitals out of sight while full means a slow drain is noticed later. The developer accepted this.

## Amended 2026-12-10

After step 5 the developer kept the vitals always shown (no fade) and moved the corners: the star
button under the game menu (top left), the minimap to the bottom left, the Hub button and the
message log to the top right. The bottom centre keeps only the Here panel and the vitals.

## Amended 2026-12-12

The minimap leaves the HUD. At its fixed 342 px it fit beside the vitals only on screens 1748 px wide or more, so no
agent tester (Deck 1280, desktop 1600, phone) ever saw it (agent-tester issue 08). The Hub's Map view is the Level's
overview instead, and it frames what is explored rather than drawing all 80 × 21 Tiles small: early in a Level the
explored part fills the view at up to 40 px a Tile, with a 2-Tile margin; the whole Level once explored end to end.
The bottom left of the HUD stays empty.
