# Corridors

## Intent
The developer's wish (2026-12-07): corridors should read as tunnels cut through dark rock, not a
dotted line of 0.9-wide boxes floating over black. Dark rock walls along narrow corridors, even
unlit; ground that runs on instead of separate boxes with gaps; edges that don't follow the Tile
grid. Same direction as Soft light edges: away from square-by-square graphics.

## Goals
- Every `T_STONE` Tile touching a corridor Tile (8 neighbours) gets a rock block: dark, rough,
  irregular stone, not masonry.
- Rock is full wall height (WALL_H 1.2) on the north, east and west of a corridor and cut low
  (FRONT_WALL_H) on the south, by the same rule as room walls (developer's choice 1a).
- Rock faces wobble: the vertex shader pushes faces in and out by noise on world position, so two
  neighbouring rock blocks show one continuous uneven face and no straight Tile edge.
- Corridor ground is a full 1.0 wide, so it continues from Tile to Tile; the rock's wobble covers
  where ground meets rock.
- Remembered terrain: LevelView keeps each Tile's last known terrain, so ground (and rock) does
  not vanish when a monster, object or effect glyph covers the Tile (the bridge gives `T_NONE`
  for those).

## Non-goals
- A generated, merged tunnel mesh (approach B below): possible later.
- Rock around rooms (outside room walls) or on any stone not touching a corridor.
- Texture variety on floors and walls, clutter, gravel sparkle: separate tasks.
- Changing fog semantics, lights or torch placement.

## Anti-goals
- Rock hiding the Hero or what stands in a corridor (the south cut must hold, wobble included).
- Rock pinching a diagonal corridor step shut.
- Rock bright enough to read as lit masonry when it is remembered or unlit.
- Rock revealing map knowledge the player doesn't have.

## Constraints
- `T_STONE` means solid rock or unexplored; the glyph doesn't tell them apart. Rock is only placed
  next to known corridor Tiles: NetHack digs corridors through rock, so such a stone neighbour is
  rock in practice. Accepted: a stone Tile that is really an unseen corridor continuation shows
  rock until it is seen, then the rock goes.
- ADR 0003 fog semantics unchanged. FogMask already gives `T_NONE`/`T_STONE` Tiles the max of
  their 8 neighbours, so rock next to a corridor takes the corridor's view/lit values. No new
  fog rule needed; the dilation must stay keyed on the *remembered* terrain so rock Tiles (stone)
  keep it.
- Level 80 × 21, Tile (x, y) at world (x, 0, y). Mobile renderer must handle it: rock MultiMesh
  vertex count stays modest (a few subdivisions per face).
- Headless MultiMesh keeps no instance data: tests check pure static helpers.
- Checks: fog mask, block surface, light layout, smoke tests green; shader check clean; preview
  screenshot; developer's eye in `godot --path game`.

## Approaches
- **A. Rock block kind (chosen, developer 2a).** New MultiMesh "rock" (+ "front_rock" for the cut
  ones), a subdivided box, wobble in the vertex shader from world position. Fits the existing
  block system; most of B's look for a fraction of the work.
- **B. One generated rock mesh per Snapshot** (marching squares over corridor/stone): most organic
  outline, but a new mesh builder rebuilt each Snapshot, more code, harder to test. Left for later.
- **C. Shader only** on the existing boxes: cheapest, but the Tile edges stay, which is what the
  developer wants gone. Dropped.

## Design
### Remembered terrain
- LevelView holds `_known: PackedByteArray` (COLS × ROWS). Each Snapshot: where the Snapshot's
  terrain is not `T_NONE`, store it; where it is `T_NONE`, keep the stored value. Reset to the
  Snapshot's terrain on a Level change.
- Level change detection (builder's call, after review): depth alone misses same-depth hops
  (Quest portal, Ludios, branch stairs), and with `_known` that would leave the old Level's ground
  and rock on screen. The Snapshot gains the dungeon number (`u.uz.dnum`) next to `depth`
  (bridge `nhb_hero`, gdext Snapshot dict, tests); a Level change is (dnum, depth) changing. The
  fog snap in `_apply_fog` uses the same key. This is also the "dungeon branch in the Snapshot"
  that area looks need later.
- A pure static helper `merge_terrain(known, terrain) -> PackedByteArray` does the merge, so it
  is testable.
- The merged terrain feeds `_build_blocks`, `FogMask.build` and `_build_lights`. Cards keep using
  the Snapshot's own glyph data. `TileCommands` (tile names, reads `s.terrain`) is out of scope.
- A Tile never seen without something on it stays `T_NONE` (e.g. the Hero's start Tile): no
  ground, as today.

### Rock placement
- Pure static helper `is_rock(terrain, x, y) -> bool`: the Tile is `T_STONE` (out of bounds is
  not rock) and one of its 8 neighbours is `T_CORRIDOR`.
- Height: `is_front_wall(terrain, x, y)` true → "front_rock" at FRONT_WALL_H, else "rock" at
  WALL_H. `is_ground` already treats stone as not ground, so the rule carries over unchanged.
- Diagonal pinch: a rock Tile whose orthogonal neighbours include two corridor Tiles that touch
  only diagonally (e.g. corridor at x+1,y and x,y+1, rock at x,y) is cut low too (builder's call:
  the diagonal step stays open to the eye). Same for the opposite rock of that step.

### Rock look
- Mesh: BoxMesh 1 × h × 1 with subdivisions (about 4 across, 3–4 up), placed like walls.
- Vertex shader (rock surface only): a world-space displacement field. Every vertex moves in x
  and z by an offset taken from noise of its world position (amplitude about ±0.12), the same
  whatever face it belongs to, so faces of neighbouring blocks and the two faces at a corner move
  together and nothing tears open (moving along each face's normal would pull shared faces apart).
  Top vertices also move up/down a little (about ±0.08 for full rock). Bottom-edge vertices move
  sideways too (covers the ground edge) but never below y = 0. Normals are recomputed in the
  fragment shader from screen-space derivatives of the world position.
- Fragment: new `SURF_ROCK` in BLOCK_SHADER: no regular joints; darker base (about
  Color(0.24, 0.22, 0.2)), large cracked-stone noise, height bumps through the existing normal
  perturbation. Fog terms (in view, remembered shade, cold fill) as for other blocks.
- block_surface_test lists "rock" and "front_rock" with SURF_ROCK.

### Corridor ground
- Corridor block becomes 1.0 × 0.08 × 1.0 (y stays -0.04). Gravel is already world-position
  noise, so it runs on across Tiles.

## Left to the builder
- Exact noise frequencies, amplitudes, subdivision counts and rock colour, tuned against a preview
  screenshot (dark corridor, lit room exit, diagonal step, south rock cut).
- Whether "front_rock" is its own block kind or rock gets a per-instance height scale.
- Whether doorway Tiles (a corridor meeting a door) need rock tweaks once seen in the preview.
