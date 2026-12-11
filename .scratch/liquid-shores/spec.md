# Dungeon water and lava shores

Give each pool a shoreline that belongs to the surrounding dungeon. At normal play zoom a single liquid tile should read as a depression in stone, and a connected pool should read as one body. Keep terrain identity, movement and hazard rules intact.

## Establish the baseline

Commit `2445472` replaced the blue shared water color with neutral gray (0.24 per channel), removed blue caustic and rim emission, and updated the falling streams. Dungeon water, fountain basins and sinks now share the neutral base. Before tuning color, capture a pool in dim dungeon light and in torchlight on the current checkout. Keep camera, terrain and lighting fixed for the after images. If water already picks up the room light naturally, keep that palette.

## Build the banks first

1. Start in `game/Scripts/LevelView.cs`. Follow `Apply` → `BuildBlocks`, the terrain water/lava box registrations and the floor/corridor material branches. Inspect `EnvMesh.Floor()` for the stone UVs, per-stone vertex colors and relief. The shore needs to meet that actual geometry at floor height. A colored outline around the lowered liquid leaves the original floor cut visible.
2. Derive exposed sides and corners from the eight neighbors in remembered terrain. Two cardinally connected tiles of the same liquid share an open edge. Diagonal-only contact should leave a stone pinch between pools. Round the inside corner of an L. Unknown neighbors must give the same result regardless of what the hidden map contains. Update affected shores when a neighbor becomes known or changes, including after a level switch.
3. Keep the existing batched liquid surface underneath. Prototype a narrow, opaque shoulder inside the liquid footprint, flush at the dry edge and sloping below the surface at its irregular inner edge. Match adjoining flagstone or corridor material, scale, and orientation at the join. Use level-space variation and matching endpoints across tiles. Vary width along straight runs while keeping a clear liquid center in a one-tile pool. Batch or reuse bank meshes through the existing renderer.

## Tune the two surfaces

- **Water.** Start with the existing world-space ripples in `surf_water`. Aim for dark depths, damp stone visible along the shallows and small moving highlights under the torch. Adjust ripple scale, roughness and contrast from the gameplay camera. Scope any pool-specific settings to terrain water. Check the fountain rings and sink stream afterward.
- **Lava.** Build on the existing moving crust and hot veins in `surf_lava`. Carry the bank into rough, cooled basalt. Concentrate orange emission in exposed fissures farther in. A single tile still needs enough exposed heat to read immediately as lava.
- **Mist.** `game/Scripts/PoolMist.cs` masks currently visible water, while banks follow known terrain. Inspect mist against the new shoreline and adjust its fade only if it spills onto dry stone or outlines the grid.

## Acceptance and evidence

- Compare before/after images of an isolated tile, an L and a larger pool beside flagstones and corridor rock. Inspect in motion at gameplay zoom for repeating square rims, interior seams, flicker, holes and bright straight cuts. Check diagonal-only contact and adjacent water/lava.
- Check a pool as it enters and leaves sight, on revealing a neighboring tile and after changing depth. Remembered terrain stays readable. Hidden terrain cannot be inferred from shore shape. Mist stays confined to visible water.
- Build the Godot C# project and run the existing `level` suite in `game/Tests/TestRunner.cs`. Extend `game/Tests/LevelViewTests.cs` for adjacency and knowledge transitions if existing checks miss them. Inspect shader diagnostics in the rendered run. Return the comparison images and actual check results.
