# Corridor and floor texture detail

**Goal** — At gameplay zoom, corridors read as worn earth mixed with exposed stone. Room flagstones catch the light unevenly while remaining a quiet backdrop for items.

## 1. Capture the current appearance

- [ ] In one dungeon, frame a corridor bend opening into a tiled room. Record the camera position, zoom and lighting. Capture the lit junction and the same area in remembered terrain for comparison.
- [ ] Read the working-tree versions of `game/Scripts/LevelView.cs` and `game/Scripts/EnvMesh.cs`. Both contain ongoing edits. The floor mesh supplies the stone and mortar masks. The inline shader already supplies cracks, grain, wetness and a shared height-to-normal calculation.

## 2. Make corridor materials legible

- [ ] In `surf_corridor` in LevelView.cs, keep the warm packed-earth centre. Use the existing broad and mid-scale world-space noise to expose irregular patches of desaturated grey stone, roughly one quarter to half a tile across. Increase their coverage towards the rock face using the existing wall-distance mask.
- [ ] Return the exposed-stone mask as the third component alongside shade and height. In the corridor fragment branch use that mask to blend the earth and stone colours before fog shading. Give the exposed patches a shallow raised lip using the same mask.
- [ ] Enlarge a sparse subset of the existing pebbles into angular chips at the margins. Check a straight and a bend at normal zoom. The packed centre should remain readable across tile boundaries and individual chips should stay smaller and quieter than dropped items.

## 3. Give room flagstones subtle relief

- [ ] In `surf_floor`, add a low-frequency variation to the stone height using world position and the existing per-stone hash. Start around 0.005 tile units of height variation across a slab. Apply the stone mask before the missing-stone and wetness blends so mortar, exposed dirt and wet slabs retain their existing response.
- [ ] Inspect under angled light. Aim for a broad, shallow hollow or crown on individual slabs. Tune the height first and retain the existing cracks and fine grain.

## 4. Verify in play

- [ ] Rebuild and launch the game. Confirm the inline shader loads without shader errors. Compare the same camera views before and after at gameplay zoom.
- [ ] Pan and zoom across the junction. Check for sparkling gravel, abrupt seams and repetitive patches. Check that items remain immediately visible and remembered terrain stays subdued. Reduce chip contrast or soften the smallest edges if they flicker.
