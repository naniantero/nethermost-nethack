# Dungeon lighting implementation plan

**Goal** — From the gameplay camera, the player should see flame motion reflected in nearby torchlight, see that light move across the hero when walking past it, and recognize a pool by the shallow mist catching light above it.

**Approach** — Implement three independently reviewable changes in the Godot 4.7 .NET Forward+ renderer. Use the existing snapshot, torch pool and visibility flags. All effects are presentation only. The numeric values below are starting points for visual tuning.

## 1. Establish a repeatable comparison

- [x] Read `AGENTS.md`, the Godot C#, 3D and shader skills, then `game/Scripts/LevelView.cs` (`Apply`, `BuildLights`, `SetLight`, `GetTorch`, `_Process`) and the environment in `game/main.tscn`.
- [x] Use the snapshot setup in `game/Tests/LevelViewTests.cs` and capture pattern in `game/Tests/ItemShowcase.cs` to stage one repeatable view. Use a temporary preview harness with its own runtime directory. Pick a wall torch returned by `LightLayout.Torches`, put two adjacent water tiles on its lit side, and leave a dry walking route past it. Include a dark stretch beyond the torch's 4.5-tile range.
- [x] Capture the baseline from the gameplay camera with fixed resolution, camera position and exposure. Record a short sequence with the hero far away, alongside the torch and past it. Use the same snapshot, positions and elapsed times after each change. Save comparisons under a temporary output directory.

## 2. Give the wall torch a moving flame

**Where** — `game/Scripts/LevelView.cs` constructs the bracket, cone and embers in `GetTorch`. The altar's `FlameShaderCode` already demonstrates a height-weighted bend and a hot core. `dotnet/NetHack3D.Core/LightLayout.cs` owns the flicker waveform.

- [x] Replace the cone with a shared upright teardrop mesh. Give it a narrow base at the bracket, a wider lower third and a tapered tip. Encode normalized height from 0 to 1 per vertex. Build the mesh and shader material once for the torch pool.
- [x] Anchor the wick. Weight lateral displacement by height squared, tint the lower core pale yellow and soften the amber tip. Begin with a tip excursion of 0.03 tile sideways and a height change of roughly 15%. Judge the silhouette at gameplay zoom.
- [x] In the existing light update, sample `m = LightLayout.Flicker(time, phase)` once. Pass `(m - 1) / LightLayout.FlickerAmplitude` to the associated flame through an instance shader parameter. For wall-torch energy start with `baseEnergy * fade * (1 + 0.4 * (m - 1))`. The present waveform then gives at most ±6% brightness variation. Keep the existing fade on discovery.
- [x] Associate each flame with its actual light slot during `BuildLights`. Snapshot light sources occupy the first slots and altar lights follow torches. Clear the association when reassigning a slot. Exercise a snapshot with a changing source count to catch a pooled flame following the wrong light.
- [x] Verify two torches move out of phase, the base stays attached from both wall orientations, embers follow torch visibility, and newly revealed torches brighten smoothly. Preserve the existing two-shadowed-torch budget.

## 3. Let nearby torchlight model the hero

**Where** — `LevelView.cs` creates a warm hero-child omni light with energy 0.8 and range 2. Store that node in a field. `BuildLights` runs on snapshot updates and `PlaceHero` can animate movement between snapshots.

- [x] During snapshot processing, retain active torch positions and enough terrain/visibility information to reject a torch across a solid wall or closed door. Use the torch's room-facing light position for this check. A remembered torch around a corner must not darken the hero.
- [x] During movement, use the hero's drawn X/Z position. For each eligible torch, start with influence 1 within one tile, falling smoothly to 0 at `TorchRange`. Weight by the torch's discovery fade and use the strongest influence. Exclude source lights, altar candles and inactive pool entries.
- [x] Interpolate the fill target from 0.8 in darkness to about 0.25 beside a fully lit torch. Smooth energy changes with a time-based weight such as `1 - exp(-delta / 0.12)`. Initialize the fill on level changes so the previous floor's lighting cannot carry over.
- [x] Extend the room fixture in `game/Tests/LevelViewTests.cs`. Check the far and near endpoints, an intervening closed door, overlapping torches, removal of the final torch and a depth change. Walk in both directions for visual review. The illuminated side should switch as the hero passes the bracket, with the face and silhouette still legible at the darkest point.

## 4. Concentrate mist at visible pools

**Where** — `game/main.tscn` sets global volumetric density to 0.012. `LevelView.Apply` merges remembered terrain before updating geometry and fog of war. Fountain and sink materials also use the water shader, so select pools by `TerrainKind.Water` and current `TileFlags.CanSee`.

- [x] Begin with global density 0.006. Compare the dry corridor at this stage to isolate the effect of reducing haze. Keep the existing tonemapping and glow settings for this comparison.
- [x] On snapshot updates, group contiguous visible water into horizontal runs and merge matching runs on adjacent rows into rectangles. This covers L-shaped shores and holes accurately. Reuse box-shaped `FogVolume` nodes with a shared fog material. Position each volume above the rendered water surface and start with a 0.3-tile height.
- [x] Fade density vertically and near the outer shoreline. For adjoining rectangles, avoid fading both sides of an internal seam. Use neutral, low-emission mist so the nearby light supplies its warm colour. Tune density from the ordinary camera until water highlights remain visible through it.
- [x] Hide surplus volumes on each rebuild and clear previous depth assignments. Check a single pool tile, an L-shaped pool with a dry inside corner, water leaving sight, and a water-to-dry depth transition. Repeat the same snapshot and confirm the volume count stabilizes. A fountain or remembered pool alone should produce zero active volumes.

## 5. Verify

Run the build before launching the C# runner. The existing suites cover torch counts, fade-in, embers and fog memory.

```sh
dotnet build /Users/janimatkala/dev/nethack/game/NetHack3D.csproj
dotnet test /Users/janimatkala/dev/nethack/dotnet/NetHack3D.Core.Tests
godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- level
godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- mesh
```

- [x] Expect a successful build, passing .NET tests and `ALL PASSED` from each Godot suite. Check the Godot output for shader and script errors.
- [x] Render the baseline fixture again in Forward+. Inspect successive frames for anchored flame motion, continuous hero lighting and pool mist with a readable shoreline. Inspect the dry side and an unseen tile for light or mist leaking through geometry.
- [x] Compare frame time on the same camera path with several torches and a large pool after warm-up. If mist is costly, inspect the active volume count and coverage first. Record the final tuning values, test results and comparison captures. Mark any unavailable GPU checks as skipped.

## Verification record

- Captured the unchanged baseline first on Godot 4.7.2 .NET, Forward+ Metal, Apple M5 Max. The temporary harness uses the gameplay camera at 1280 × 720, a fixed exposure multiplier of 1, and 60 simulation frames per second. It loads the level, camera, and environment without starting the game bridge. The 23 frames in each sequence cover the same positions and elapsed times, with the hero walking past the torch in both directions.
- Final flame tuning uses a 0.24-tile mesh, a 0.03-tile tip excursion, up to 15% height variation, and a shader colour multiplier of 1.75. Wall-light energy varies by at most ±6%. Discovery still fades over 0.5 seconds and two wall torches cast shadows.
- The hero fill ranges from 0.8 to 0.25, with a 0.12-second response, full local influence within one tile, and a falloff to zero at 4.5 tiles. The captured face and silhouette stayed readable in both directions. The level checks cover movement, occlusion, overlap, removal, and a floor change.
- Global fog density is 0.006. The pool mist uses height 0.3 tiles, peak density 0.85, neutral albedo 0.78, zero emission, and a 0.22-tile shoreline fade. The shader uses the exact box boundary to avoid the renderer's default fade at internal joins. The water highlights remain visible. The same-exposure haze and mist frames show no visible change on the dry side or the unseen tile. The L-shaped example used two active boxes and dropped to zero when remembered.
- ✅ Build passed with three existing warnings in HerePanel.cs and RestartTest.cs. Core tests passed (152). Godot level and mesh reported ALL PASSED (150 and 209 checks). The final Godot logs had no shader or script errors.
- ✅ Two alternating performance runs per build measured 972 frames per run after warm-up with six torches and 65 water tiles. The baseline medians were 1.87 and 1.96 ms, and the final medians were 2.56 and 7.96 ms. The p95 ranged from 8.43 to 10.24 ms for the baseline and from 9.35 to 9.85 ms for the final. The final pool used two active volumes. These are elapsed frame intervals on the test machine, with substantial run-to-run variation in the final median.
- Temporary captures, harness and logs are under /private/tmp/dungeon-lighting.twQeQj. The stage directories contain the full frames. The comparison sheets are torch-comparison.png, hero-comparison.png, mist-comparison.png, and shoreline-comparison.png.
