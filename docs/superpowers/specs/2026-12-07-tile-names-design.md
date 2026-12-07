# Tile names (tooltips for newcomers)

## Why
Newcomers (ADR 0003's audience) don't know NetHack's letters. Plan step 5: tooltips. A player
should see what a Tile holds without knowing what `{` or `^` mean.

## Goals
- A name for the Tile under the mouse, shown as a tooltip after a short rest.
- The same name in the middle of the Command ring (touch long press, right button, gamepad on the
  Hero), where today only monsters, doors and stairs have one.
- Items, features (fountain, altar, sink, throne, grave…), traps, doors, stairs and monsters
  are all named.

## Non-goals / anti-goals
- No Core lookups while the game runs: no farlook, no reading game state for names (ADR 0003
  stays as it is). Names come only from the Glyph, i.e. what the screen already shows.
- No hints about what to do ("press `>`"); that's the Command ring's job.
- Never more than the Hero knows: unidentified items show their appearance ("pink potion").
- Pruning Command ring entries by context: a separate task, after this.

## Approaches
- **A. Name from the Glyph (picked).** The Snapshot carries each Tile's Glyph number; a static
  Bridge lookup turns it into a name from the Core's constant tables. Instant, honest, no game
  state read. Can't tell peaceful from hostile; identified items keep their appearance. Pets are
  their own Glyphs, so "tame" comes free.
- B. Core's own farlook text (`do_screen_description`) on the Core thread while the Snapshot is
  built. Exact wording incl. "peaceful", but a Core lookup outside Commands; needed an ADR 0003
  addendum. Not picked.
- C. Farlook (`;`) through Commands on demand. Races the player's input, writes to the message
  line. Dropped.

## Design
- **Bridge:** Snapshot gets `glyphs` (PackedInt32Array, one per Tile, the last Glyph printed
  there, so Remembered Tiles keep theirs). Static `NetHackBridge.glyph_name(glyph) -> String`:
  - monster: species name; a pet Glyph: "tame <species>"; ridden: the species; invisible
    marker: "unseen creature"; warning: "warning".
  - object: its appearance (`OBJ_DESCR`), else its name (`OBJ_NAME`); corpse "<species>
    corpse", statue "statue of a <species>", boulder.
  - map symbol: `defsyms[].explanation` ("fountain", "trap door", "open door", "staircase
    down"…); altar by its explanation.
  - effects, unexplored: "".
- **TileCommands.describe:** uses `glyph_name` for every Tile but the Hero's ("You"); the
  terrain `match` goes away.
- **Tooltip** (new small CanvasLayer `TileTip`, under the ring and the MenuOverlay): mouse
  motion over the Level; after resting 0.3 s on one Tile with a non-empty, non-plain name, a
  label shows next to the pointer, kept inside the screen. Hidden when the pointer moves to
  another Tile, a button is pressed, a Menu or the ring opens, or the next Snapshot changes the
  Tile's name. Plain names get no tooltip: floor, corridor, wall, dark part of a room, stone.
- **Touch and gamepad:** the ring's middle is their tooltip; nothing else.

## Tests
- `tests/tile_commands_test.gd`: describe() names a fountain, a pet, an object by appearance.
- Smoke test: a mouse motion event over a monster's or the stairs' Tile, then the tip shows its
  name; moving away hides it (emit events to the node, the headless viewport is 64×64).

## Left to the builder
Exact wording for odd Glyphs (strange object, detected monsters, swallow/explosion), tooltip
style (reuse the ring's colours and font).
