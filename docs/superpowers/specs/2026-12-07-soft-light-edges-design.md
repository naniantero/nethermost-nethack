# Soft light edges

## Intent
The developer's feedback on Lights (2026-12-07, screenshot): "light goes square by square, get away
from square thinking in the graphics". Each Tile is either in view (GLOW_IN_VIEW 0.45, full albedo)
or remembered (GLOW_REMEMBERED 0.12, REMEMBERED_SHADE 0.55), and lit or not (cold fill), switched
per Tile through the MultiMesh instance colour (r in view, g lit). A room therefore shows hard,
Tile-sized brightness steps. This step makes those values fade smoothly and roundly across Tile
edges, so the area in view reads as a pool of light rather than a shape made of Tiles, and makes
the change when the Hero moves fade in time instead of snapping.

## Goals
- In-view and lit values blend across Tile edges with a rounded falloff about 1.5 Tiles wide
  (developer's choice 1b), not a one-Tile linear ramp with diamond corners.
- When a Snapshot changes what is in view, the look fades from the old mask to the new over about
  0.15 s.
- Works on phones (Mobile renderer): one texture read per pixel, no per-pixel blur.
- A foundation that later work can extend: the mask is a whole-Level RGBA texture with two free
  channels, and it does not depend on how blocks are grouped into MultiMeshes.

## Non-goals
- Torch and fill lights, their placement or flicker (Lights; their deferred minors stay open).
- Using the free B/A channels now (e.g. baked torch light for phones): only reserved.
- Monster models, item cards, the Hero and other non-block meshes: unchanged.
- Corridor look, texture variety: separate tasks.

## Anti-goals
- In-view Tiles at the edge of the view getting so dim that what is on them can't be read: the
  soft edge must not eat the readable area.
- Smearing that makes the boundary between seen and remembered unclear at a glance.
- A visible frame-rate cost on phones, or a hitch on each Snapshot.

## Constraints
- ADR 0003: fog semantics unchanged. What is in view, remembered and lit comes from the Snapshot
  flags exactly as today (F_CANSEE; F_LIT and F_SEEN); only how it is drawn changes.
- Level size COLS × ROWS (80 × 21); Tile (x, y) sits at world (x, 0, y), Tile centres on integers.
- Headless MultiMesh keeps no instance data, so tests check pure helpers, not instances.
- New global classes need `godot --headless --path game --import` once before tests see them.
- Checks: block surface test, light layout test, smoke test stay green; shader check stays clean;
  visual check by the developer in `godot --path game`.

## Approaches
- **A. Blur on the CPU, one texture** (chosen by the developer, after asking which lasts best for
  a good look on phones): each Snapshot draws the mask at several pixels per Tile, blurs it in
  GDScript and uploads one texture; the shader does one bilinear lookup. Cheapest on the GPU, the
  usual mobile pattern (like lightmaps), testable headless, extendable through free channels.
- **B. Blur in the shader**: upload the 80 × 21 mask and average 9–16 samples per fragment. No CPU
  work, but every pixel pays for it, a poor fit for Mobile; only the compile check can test it.
- **C. A separate GPU blur pass** (SubViewport or compute): overkill for a mask this small; adds
  render plumbing the project doesn't have.

## Design
- **Mask builder**: a pure function (its own small class, e.g. `FogMask`) from the Snapshot flags
  to an `Image`, RGBA8, at RES pixels per Tile (start at 4: 320 × 84). Channel R = in view
  (F_CANSEE), G = lit (F_LIT and F_SEEN), B and A reserved (0 and 1). Unseen Tiles are 0 in both,
  which already means "remembered, not lit" in the shader, so the edge of the seen area does not
  darken toward black.
- **Stone does not dim the view** (my call, after the builder check): Tiles with no block (unseen
  Tiles, rock behind walls) take the highest R and G of their 8 neighbours before the blur, so a
  one-Tile-wide corridor in view, a 3 × 3 patch in a dark room or a wall line with stone behind it
  stays bright at its centre. Only edges between in-view and remembered Tiles blend. Then a
  separable blur (box blur run twice or a small Gaussian) with radius
  of about 0.75 Tile (about 3 px at RES 4), so the full falloff spans about 1.5 Tiles. Blocks of
  the same Tile keep one value per Tile in the unblurred mask; the blur alone makes the edges
  round.
- **Readability at the edge**: after the blur the shader remaps R with a smoothstep (e.g.
  0.15–0.85) so Tile centres just inside the view stay close to full brightness and only the
  outer half Tile fades. The exact remap is tuned by eye.
- **Shader**: `BLOCK_SHADER` drops the instance-colour varyings and samples the mask by world
  position: `uv = (wpos.xz + 0.5) / vec2(COLS, ROWS)`, linear filtering, clamp to edge. Wall faces
  sample at their own world position, so a wall face gets the same soft value as the floor in
  front of it. The four existing lines (albedo shade, glow, cold fill) use the sampled values
  unchanged.
- **Global parameter**: the mask textures and the fade value are global shader parameters (added
  once through RenderingServer at startup, or declared in project settings), so every block
  material, now and future, sees them without per-material wiring.
- **Fade in time**: two textures, previous and current, and a global `fog_blend` 0→1. On each
  Snapshot the old current becomes previous (if a fade is still running it is cut short; the
  small jump on very fast input is acceptable), the new mask
  becomes current and `fog_blend` restarts at 0; `_process` advances it over FOG_FADE (about
  0.15 s). The shader mixes the two samples by `fog_blend`. The first Snapshot shows with no fade, and so does one whose
  depth differs from the previous Snapshot's (Level change: fading would light the new Level in
  the old one's shape; my call). The Snapshot carries `depth`
  (nethack_bridge.cpp); a branch change at equal depth still fades, accepted until the branch
  reaches the bridge. Teleports within a Level fade like any move.
- **Instance colours**: `block_color` and `set_instance_color` go away (MultiMeshes no longer
  need `use_colors`); the block surface test's `block_color` cases move to tests of the mask
  builder.
- **Tests** (headless, on the mask builder): image size COLS·RES × ROWS·RES; deep inside an in-view
  area R ≈ 1 and inside a remembered area R ≈ 0; R falls monotonically across an edge and reaches
  between 0 and 1 at the edge, i.e. no hard step; G follows F_LIT and F_SEEN, not F_LIT alone;
  the same flags give the same image; the centre of a one-Tile-wide in-view corridor between
  stone keeps R ≥ 0.9 before the remap. The shader check scene still compiles clean.

## Left to the builder
- RES (4, or 8 if the falloff looks blocky), blur kind and radius, the smoothstep remap, FOG_FADE:
  tuned in the game, then by the developer's look.
- Whether the blur runs on the `Image` in GDScript per channel or via a precomputed kernel; it must
  not hitch (27k pixels per Snapshot).
- Whether global parameters are added at runtime or declared in `project.godot`, and how that
  behaves headless (tests must still run).
- `ImageTexture.update` versus a new texture each Snapshot.
