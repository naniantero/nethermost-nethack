# Combat feedback

## Intent
The developer's wish (2026-12-08): fights should read in the 3D view. The Hero has a visible HP;
hits, misses and kills show on the creatures involved; a dead monster falls and leaves blood (and
its corpse, when NetHack leaves one); the Hero's death is staged before the tombstone.
Decisions: 1a, 2a, 3a, 4a, 5a (below).

## Goals
- **Combat events from the Core.** A small patch in the NetHack fork (ADR 0004) records events into
  a buffer the bridge drains into each Snapshot as `s.events`: an Array of
  `{kind, x, y, from_x, from_y, mon}`. Kinds: `hit`, `miss`, `kill` (monster died, any cause),
  `hero_hit`, `hero_miss` (monster attacked the Hero), `hero_die`. Positions are map Tiles;
  `mon` is the species id of the target (for `kill`, the one that died).
  - Hook sites to confirm in the plan: `hmon` / `missum` (uhitm.c, Hero → monster),
    `hitmm` / `missmm` (mhitm.c, monster → monster), `hitmsg` / `missmu` (mhitu.c,
    monster → Hero), `mondead` (mon.c, every monster death), `done` (end.c, Hero death).
  - Only events the Hero can see (`canspotmon` / `cansee` at the Tile) are recorded, so nothing
    reaches the view that NetHack wouldn't tell the player.
- **Hero HP (1a).** The bridge puts `s.hp` and `s.hp_max` in each Snapshot (read from `u.uhp`,
  `u.uhpmax`; `u.mh`/`u.mhmax` while polymorphed, as the status line does). A small bar floats
  over the Hero (green → yellow → red), and a status panel shows HP and the rest of NetHack's
  status line (from `shim_status_update`, which the bridge drops today).
- **Enemy feedback, no numbers (2a).** On `hit` the target's model flashes red and staggers
  (a short knock-back tween away from `from`); on `miss` a small dust puff at the target.
  Attackers (Hero or monster) play a short lunge toward the target.
- **Monster death (3a).** On `kill` the model falls over (tip onto its side, ~0.4 s), then sinks
  and fades; a blood pool decal spreads on the floor at the Tile and fades over ~60 s of real
  time (or N turns; plan decides). If the next Snapshots show a corpse object of that species on
  the Tile, the species' model lies there on its side, darkened, instead of the `%` Card; a
  corpse with no model keeps its Card.
- **Hero death (4a).** On `hero_die` the Hero model collapses, the camera eases in, the screen
  fades to black, then NetHack's end-of-game questions and tombstone run as today.
- **Floating words (5a).** "Hit", "Miss", "Killed" rise and fade over the target (Label3D,
  billboard, ~0.8 s). Hero being hit: "-N" in red over the Hero, N from the HP drop between
  Snapshots.
- New animations: `attack`, `hurt`, `die` loops per body plan in `art/monsters/build.py`; the
  view falls back to tweens when a model lacks them.

## Non-goals
- Monster HP in any form, numeric or vague (2a; ADR 0003).
- Gore beyond a blood pool; blood on walls; persistent blood across Level changes.
- Spell/ranged projectiles in flight (later task; events carry `from` so it can grow there).
- Sound.

## Anti-goals
- The view guessing combat from message text or vanished glyphs.
- Any event about something the Hero can't see.
- Animations that delay input: the Core is already a turn ahead; effects play over the new
  Snapshot and never block Commands.
- A corpse model staying after the Core says the corpse is gone (eaten, picked up, rotted).

## Constraints
- ADR 0003: the view only shows; the Core decides. Events are records of what happened.
- ADR 0004: the hook lives in the fork as a small patch, compiled only with `WANT_LIBNH`.
- Several events can land in one Snapshot (pets fighting, a multi-attack monster); play them
  staggered by ~0.1 s in order.
- A killed monster is already gone from the Snapshot that carries `kill`: the view keeps its
  model instance for the fall instead of returning it to the pool at once.

## Testing
- Host test (`host/`): scripted fight in wizard mode produces `hit`/`miss`/`kill` with the right
  Tiles; an unseen fight produces none.
- Godot tests: a synthetic Snapshot with events triggers flash, floating word, fall, blood decal;
  corpse model appears for a corpse object and goes when the object goes; Hero HP bar follows
  `s.hp`.
- Developer look: a fight against a jackal pack in the running game.
