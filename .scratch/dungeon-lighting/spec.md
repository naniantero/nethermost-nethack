# Dungeon lighting implementation plan

**Goal** — From the gameplay camera, the player should see flame motion reflected in nearby torchlight, see that light move across the hero when walking past it, and recognize a pool by the shallow mist catching light above it.

**Approach** — Implement three independently reviewable changes in the Godot 4.7 .NET Forward+ renderer. Use the existing snapshot, torch pool and visibility flags. All effects are presentation only. The numeric values below are starting points for visual tuning.

## 1. Establish a repeatable comparison

- [ ] Read `AGENTS.md`, the Godot C#, 3D and shader skills, then `game/Scripts/LevelView.cs` (`Apply`, `BuildLights`, `SetLight`, `GetTorch`, `_Process`) and the environment in `game/main.tscn`.
- [ ] Use the snapshot setup in `game/Tests/LevelViewTests.cs` and capture pattern in `game/Tests/ItemShowcase.cs` to stage one repeatable view. Use a temporary preview harness with its own runtime directory. Pick a wall torch returned by `LightLayout.Torches`, put two adjacent water tiles on its lit side, and leave a dry walking route past it. Include a dark stretch beyond the torch's 4.5-tile range.
- [ ] Capture the baseline from the gameplay camera with fixed resolution, camera position and exposure. Record a short sequence with the hero far away, alongside the torch and past it. Use the same snapshot, positions and elapsed times after each change. Save comparisons under a temporary output directory.

## 2. Give the wall torch a moving flame

**Where** — `game/Scripts/LevelView.cs` constructs the bracket, cone and embers in `GetTorch`. The altar's `FlameShaderCode` already demonstrates a height-weighted bend and a hot core. `dotnet/NetHack3D.Core/LightLayout.cs` owns the flicker waveform.

- [ ] Replace the cone with a shared upright teardrop mesh. Give it a narrow base at the bracket, a wider lower third and a tapered tip. Encode normalized height from 0 to 1 per vertex. Build the mesh and shader material once for the torch pool.
- [ ] Anchor the wick. Weight lateral displacement by height squared, tint the lower core pale yellow and soften the amber tip. Begin with a tip excursion of 0.03 tile sideways and a height change of roughly 15%. Judge the silhouette at gameplay zoom.
- [ ] In the existing light update, sample `m = LightLayout.Flicker(time, phase)` once. Pass `(m - 1) / LightLayout.FlickerAmplitude` to the associated flame through an instance shader parameter. For wall-torch energy start with `baseEnergy * fade * (1 + 0.4 * (m - 1))`. The present waveform then gives at most ±6% brightness variation. Keep the existing fade on discovery.
- [ ] Associate each flame with its actual light slot during `BuildLights`. Snapshot light sources occupy the first slots and altar lights follow torches. Clear the association when reassigning a slot. Exercise a snapshot with a changing source count to catch a pooled flame following the wrong light.
- [ ] Verify two torches move out of phase, the base stays attached from both wall orientations, embers follow torch visibility, and newly revealed torches brighten smoothly. Preserve the existing two-shadowed-torch budget.

## 3. Let nearby torchlight model the hero

**Where** — `LevelView.cs` creates a warm hero-child omni light with energy 0.8 and range 2. Store that node in a field. `BuildLights` runs on snapshot updates and `PlaceHero` can animate movement between snapshots.

- [ ] During snapshot processing, retain active torch positions and enough terrain/visibility information to reject a torch across a solid wall or closed door. Use the torch's room-facing light position for this check. A remembered torch around a corner must not darken the hero.
- [ ] During movement, use the hero's drawn X/Z position. For each eligible torch, start with influence 1 within one tile, falling smoothly to 0 at `TorchRange`. Weight by the torch's discovery fade and use the strongest influence. Exclude source lights, altar candles and inactive pool entries.
- [ ] Interpolate the fill target from 0.8 in darkness to about 0.25 beside a fully lit torch. Smooth energy changes with a time-based weight such as `1 - exp(-delta / 0.12)`. Initialize the fill on level changes so the previous floor's lighting cannot carry over.
- [ ] Extend the room fixture in `game/Tests/LevelViewTests.cs`. Check the far and near endpoints, an intervening closed door, overlapping torches, removal of the final torch and a depth change. Walk in both directions for visual review. The illuminated side should switch as the hero passes the bracket, with the face and silhouette still legible at the darkest point.

## 4. Concentrate mist at visible pools

**Where** — `game/main.tscn` sets global volumetric density to 0.012. `LevelView.Apply` merges remembered terrain before updating geometry and fog of war. Fountain and sink materials also use the water shader, so select pools by `TerrainKind.Water` and current `TileFlags.CanSee`.

- [ ] Begin with global density 0.006. Compare the dry corridor at this stage to isolate the effect of reducing haze. Keep the existing tonemapping and glow settings for this comparison.
- [ ] On snapshot updates, group contiguous visible water into horizontal runs and merge matching runs on adjacent rows into rectangles. This covers L-shaped shores and holes accurately. Reuse box-shaped `FogVolume` nodes with a shared fog material. Position each volume above the rendered water surface and start with a 0.3-tile height.
- [ ] Fade density vertically and near the outer shoreline. For adjoining rectangles, avoid fading both sides of an internal seam. Use neutral, low-emission mist so the nearby light supplies its warm colour. Tune density from the ordinary camera until water highlights remain visible through it.
- [ ] Hide surplus volumes on each rebuild and clear previous depth assignments. Check a single pool tile, an L-shaped pool with a dry inside corner, water leaving sight, and a water-to-dry depth transition. Repeat the same snapshot and confirm the volume count stabilizes. A fountain or remembered pool alone should produce zero active volumes.

## 5. Verify in the next session

Run the build before launching the C# runner. The existing suites cover torch counts, fade-in, embers and fog memory.

```sh
dotnet build /Users/janimatkala/dev/nethack/game/NetHack3D.csproj
dotnet test /Users/janimatkala/dev/nethack/dotnet/NetHack3D.Core.Tests
godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- level
godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- mesh
```

- [ ] Expect a successful build, passing .NET tests and `ALL PASSED` from each Godot suite. Check the Godot output for shader and script errors.
- [ ] Render the baseline fixture again in Forward+. Inspect successive frames for anchored flame motion, continuous hero lighting and pool mist with a readable shoreline. Inspect the dry side and an unseen tile for light or mist leaking through geometry.
- [ ] Compare frame time on the same camera path with several torches and a large pool after warm-up. If mist is costly, inspect the active volume count and coverage first. Record the final tuning values, test results and comparison captures. Mark any unavailable GPU checks as skipped.
