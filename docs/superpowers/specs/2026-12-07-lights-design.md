# Lights: torch pools and cold shadow

## Intent
Lit rooms are lit by an even grid of warm-white OmniLights: flat, tidy, monotonous, clinical
(the developer's words). The reference is Baldur's Gate 3: warm firelight pools against cold, dark
blue shadow; much of the "life" comes from the light. This step replaces the even wash with
torches on the walls of lit rooms and gives shadow a cold blue tone.

## Goals
- A lit room is lit by wall torches: a small visible flame on the wall, a warm light that falls
  off fast. Pools along the walls, darker middle and corners, but the whole room stays readable.
- Torch lights flicker (energy and a little colour), each out of step with the others.
- Shadow reads cold blue, not black: a stronger, bluer fill than today's ambient 0.08.
- Core Light sources (a carried lamp, a glowing monster) keep a warm light and flicker too.
- The masonry bumps (tile textures) catch the torch light: grazing light along the walls.
- Fog of war unchanged: GLOW_IN_VIEW 0.45, GLOW_REMEMBERED 0.12, REMEMBERED_SHADE 0.55.

## Non-goals
- Dark rooms and corridors get no torches; there the fog glow and Core Light sources do the work
  as today.
- Area looks (Mines, Gehennom torch colours): later, with the dungeon branch through the bridge.
- Day/night, weather, volumetric fog, light shafts.
- Phones (my call, the developer can overturn): Godot's Mobile renderer applies at most 8 omni
  lights per mesh instance, and each block kind is one MultiMesh for the whole Level, so many
  torches would not reach floors and walls on phones. This step targets desktop (Forward+);
  splitting the MultiMeshes into room or chunk pieces is a follow-up task.

## Anti-goals
- A room so dark that monsters, items or the floor can't be read from the play camera.
- Flicker that strobes or pulls the eye away from play.
- Frame-rate trouble on phones from too many shadowed lights.

## Constraints
- ADR 0003 and GLOSSARY "Light source": light only where the Core has Light sources. A lit room is
  one; how its light is drawn (torches) is pure looks. Torches appear only in seen, lit areas,
  exactly where the grid lights are placed today (`_lit_ground`).
- The same room always gets the same torches: placement derived from wall positions, no randomness
  that changes between Snapshots.
- Front walls (camera side, cut down to FRONT_WALL_H) carry no torches.
- Targets include iOS and Android (see Non-goals: phone light limits are a follow-up).
- Smoke test and block surface test stay green; shader check stays clean; visual check by the
  developer in `godot --path game`.

## Approaches
- **Wall torches** (chosen by the developer): lit rooms lit by torches on their walls; visible
  source, uneven pools, a story for the light. Most work: flame model, placement, shadow budget.
- **Break up the grid**: fewer lights, jittered, varied, flickering. Cheap, but no visible source,
  so it stays clinical.
- **One overhead light per room**: dramatic, but big rooms go dark at the edges and every room
  looks the same.

## Design
- **Placement** (`_build_lights`, replacing the grid in `_lit_area_points`): for each seen lit
  area, collect the full-height wall Tiles that touch the area's ground on their room side
  (north wall faces south into the room, west/east walls face east/west). Walk those candidates
  and keep one about every 4–5 wall Tiles, choosing with a hash of the Tile position so spacing is
  uneven but stable. Skip a candidate next to a door or doorway. If an area gets no torch (no
  suitable wall, e.g. an irregular lit cave), fall back to one light over its centre as today.
- **Torch**: a small bracket and flame mesh on the wall face, about 0.9 up (below WALL_H 1.2),
  flame emissive and unshaded so it reads as the source. An OmniLight a little out from the wall,
  warm orange (about Color(1.0, 0.62, 0.3)), range about 4–5 Tiles, steeper attenuation than
  today's 0.8 so pools are distinct.
- **Flicker**: per light, energy and colour wander on noise in `_process`, phase from a hash of
  its position; small amplitude (about ±15 % energy).
- **Shadows**: only the torches nearest the Hero cast shadows (2–3, a constant), recomputed on
  each Snapshot like today's nearest-point rule.
- **Inner fill** (developer's choice for big lit areas such as the Big Room): ground in a lit area
  more than about 6 Tiles from any torch gets a dim warm light with no visible source, spaced so
  each covers its gap; no shadows. Fewer and dimmer than today's grid, so the torch pools still
  lead.
- **Cold fill, lit areas only** (my call, the developer can overturn): Environment ambient stays
  as today, so dark rooms, corridors and remembered Tiles look unchanged. Instead the block shader
  adds a cold blue fill (around Color(0.3, 0.4, 0.7), strength tuned so shadowed floor is dark blue
  but readable) on Tiles of seen lit areas. A per-Tile "lit" value reaches the shader through the
  instance data (e.g. the custom data or a colour channel next to in-view); the block surface test
  is updated for it. The fog glow stays the readability floor for in-view Tiles.
- **Core Light sources**: same warm colour family and flicker; their range rule (radius + 2) and
  shadow casting unchanged.

## Left to the builder
- Exact colours, energies, ranges, attenuation, spacing and flicker speed, tuned in the game, then
  by the developer's look.
- The flame mesh (simple low-poly, in code or a small scene), and whether it gets a glow halo
  (glow is already enabled in the Environment).
- How lights and torch meshes are pooled (extending `_light`).
- Whether tests can check placement (stable, no torches on front walls, at least one light per
  lit area) headlessly.
