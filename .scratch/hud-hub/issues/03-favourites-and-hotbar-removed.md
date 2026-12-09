# Favourites; Hotbar removed

Status: ready-for-agent
Blocked by: 01, 02
Spec: `.scratch/hud-hub/spec.md` (Favourites, Removed: step 4)

Favourites: star toggle in the Items and Spells views (pad Y, `*`, a star button), learned spells
starred automatically, unstar sticks, stars saved per game, a star drops when its letter empties or
changes kind. Opens with pad D-pad ↑ on the map, the ★ button by the Here panel, and a key (open
question 1: default `~` and F1). A popover with letter keycaps; an item row opens its verbs, a spell
row casts.

Remove: `Hotbar` (tabs, slots, F1–F12, edit menu, drag and drop onto it), Hotbar Chords, Pins,
`PadFocus` / `HudArea`, D-pad Hero movement on the map (stick only).
GLOSSARY: remove Hotbar, Hotbar Chord, Pin, Gamepad focus. `docs/design-system.md`: Hotbar
sections, keycap rules that name the Hotbar. Drop the `dnd` suite's Hotbar checks and
`.scratch/touch-device` items about the Hotbar.

Downside to state to the developer before merging: D-pad no longer moves the Hero.
