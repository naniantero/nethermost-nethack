# Audit: 3D world views (read-only)

Scope read whole: `game/Scripts/LevelView.cs` (2697), `EnvMesh.cs` (1116), `WallMesh.cs` (288), `ItemMesh.cs` (944),
`CombatFx.cs` (875), `DashTrail.cs`, `FogMask.cs`, `FollowCamera.cs`, `PoolMist.cs`, `DeathStage.cs`, `NetHackPalette.cs`,
all inline shader strings in those files, and Core `FogMaskLogic.cs`, `LightLayout.cs`, `MapConstants.cs`, `LockedDoors.cs`.
`game/Shaders/` holds only `hud_*.gdshader` (8 files): there is no non-hud shader file, every world shader is an inline C# string.

Paths below are relative to `/Users/janimatkala/dev/nethack/`. `LV` = `game/Scripts/LevelView.cs`, `Fx` = `game/Scripts/CombatFx.cs`,
`Env` = `game/Scripts/EnvMesh.cs`, `Wall` = `game/Scripts/WallMesh.cs`, `Item` = `game/Scripts/ItemMesh.cs`.

How usage was verified: word-boundary grep over `game` + `dotnet` (`*.cs *.tscn *.gd *.gdshader`, without `bin/ obj/ .godot/ nethack_data/`).
Facts that drive several findings:
- The only `.gd` in the game is `game/Tests/_restyle_shot.gd`; it calls PascalCase names on `Main`/`Menu`/`Inventory`/`Hotbar` only.
- The only string-dispatched call in C# outside `Bridge/` is `DeathStage.cs:43` (`_tween.Call("tween_callback", then)`).
- `game/main.tscn` references `LevelView.cs`, `FollowCamera.cs`, `DeathStage.cs` as scripts, with no property overrides of the aliases.
So no snake_case alias can be reached by name from anywhere.

Format: `[kind] file:line(s) — what — evidence — smallest fix — risk, test cover`.

---

## 1. Dead code

1. `[dead]` snake_case "GDScript-compatible" aliases, all files — 60+ forwarding members with zero callers.
   Sites:
   - LV: 89 `hero_step`, 1021 `animate_movement`, 1024 `fx`, 1048 `_hero_body`, 1200 `hero_position`, 1203 `hero_drawn_position`,
     1218-1222 `tile_at`, 1269 `apply`, 1295 `collapse_hero`, 1335 `model_at`, 1338 `body_of`, 1341 `corpse_follows`, 1709 `reset`, 2099 `anim_of`.
     Stale comments with them: 88, 1020, 1047 ("for remaining GDScript tests during transition": there are none).
   - Fx: 138-144 (`event_stagger`, `word_time`, `flash_time`, `lunge_time`, `fall_time`, `sink_time`, `corpse_shade`), 271 `camera`, 303 `play`,
     319 `clear`, 456 `hit_stop`, 479-480 `squash_stretch`, 513 `word`, 541 `flash`, 544 `knock`, 547 `lunge`, 597 `fall`, 630 `blood`,
     670 `rig_of`, 715 `dust`, 763 `sparks`, 837 `_meshes`.
   - Env: 42 `floor`, 150 `door`, 229 `stairs_up`, 297 `stairs_down`, 318 `bars`, 327 `feature`.
   - Wall: 79 `build`.
   - Item: 41-55 `_gdItemChars` + `item_chars()`, 77 `build`, 115 `potion`, 223 `scroll`, 253 `gold`, 271 `gem`, 349 `weapon`, 399 `armor`,
     431 `wand`, 453 `ring`, 477 `amulet`, 513 `food`, 547 `tool`, 631 `spellbook`, 647 `rock`, 712 `ball`, 729 `chain`.
   - `DashTrail.cs`: 18-22 (`duration`, `trail_y`, `half_width`, `default_color`), 76-77 `spawn`, 88 `get_shader`.
   - `FogMask.cs`: 19 `res`, 29 `build`, 37 `at_tile`, 49 `build_visibility`, 54 `vis_at_tile`.
   - `FollowCamera.cs`: 26-31 (`offset`, `stiffness`, `zoom`, `shake_strength`, `trauma`), 50 `follow`, 65 `close_in`, 77 `reset_zoom`,
     87 `add_trauma`, 95 `reset_shake`.
   - `DeathStage.cs`: 18-19 `death_stage`, `death_zoom`, 27-28 `start`, 47 `staging`, 66 `reset`.
   Evidence: `grep -rnE '\b(EnvMesh|ItemMesh|WallMesh|FogMask|DashTrail|CombatFx|LevelView|DeathStage|FollowCamera)\.[a-z_]+'` → only the three
   `main.tscn` script paths; `grep -rnE '\.(follow|close_in|reset_zoom|add_trauma|...|apply|reset|tile_at|hero_position)\b'` → no hit;
   `animate_movement` / `model_at` appear only inside test message strings (`LevelViewTests.cs:494`, `TravelAnimTest.cs:125`).
   Fix: delete them all. Risk: low (compile proves it). Tests: `LevelViewTests`, `MeshAndFogTests`, `TravelAnimTest` use PascalCase only.
   Caveat: `[GlobalClass]` members are also reachable from the editor/GDScript by name; none is used that way today.

2. `[dead]` `DeathStage.cs:24-44` — `Start(Callable)` wraps the callable in a `Variant` only so the dead `start(Variant)` alias can share
   `StartVariant`, which then needs the string call `_tween.Call("tween_callback", then)` (43).
   Evidence: `Death.Start` has one caller, `Main.cs:521`, passing a `Callable`. Fix: after deleting `start`, inline `StartVariant` into
   `Start(FollowCamera, ColorRect, Callable then)` and use `_tween.TweenCallback(then)`. Risk: low. Tests: none touch `DeathStage` (grep `Death\.` in `game/Tests` → none).

3. `[dead]` `Env:750-758` `AddDisc` — never called. Evidence: `grep -rnw AddDisc game dotnet` → only its definition (`AddWaterDisc` at 797 is the one in use).
   Fix: delete. Risk: low.

4. `[dead]` `Item:550-573` `AddBarrel(..., bool band)` — parameter discarded with `_ = band;` (572); the doc line 549 says "Banded ones skip their ends",
   which the body does not do (caps are always added at 567-571). Callers pass it at Item:533, 536, 603.
   Fix: drop the parameter and the doc sentence (or implement it; then banded lids lose 2×10 hidden cap triangles). Risk: low. Tests: `MeshAndFogTests` checks item meshes build.

5. `[dead]` `Fx:265, 316, 616, 624` `_blood` — a list that is only added to, removed from and cleared; nothing reads it.
   Evidence: `grep -nw _blood` → those four lines. Fix: delete the field and the three statements (the tween callback keeps `d.QueueFree`). Risk: low.

6. `[dead]` `Fx:51-56, 411-425` `FeedbackTier.Medium` / `Large` and their `Feedback` branches — production code only fires `FeedbackTier.Small` (Fx:376).
   Evidence: `grep FeedbackTier` → Fx only + `LevelViewTests.cs:595` (`Medium`). Used only by tests (Medium); `Large` by nothing.
   Fix: either route `hit`/`kill`/`hero_die` through the tiers (they hand-roll their own numbers at Fx:356-363, 381-388, 396-403) or delete the enum
   and call `ApplyFeedback` for the miss. Risk: low.

7. `[dead]` `LV:1042` `LevelKey` — no reader anywhere (own=1, non-test=0, test=0). Fix: delete. Risk: low.

8. `[dead]` `LV:1030` `Corpses` is public with no outside reader; `LV:1700` `FeatureBlock` and `LV:2245` `EaseFog` are `public static` with no outside caller
   (`EaseFog` is `Mathf.SmoothStep(0, 1, t)`, used once at 2256). Fix: make private / inline. Risk: low.

9. `[dead]` used only by tests — thin public surface kept for tests:
   - `LV:2247` `Flicker` (forwards to `LightLayout.Flicker`; tests could call Core directly), `LV:1780` `IsFrontWall` (forwards to `MapConstants.IsFrontWall`;
     4 internal callers at 1572, 1799, 1818 could call Core directly; tests call `MapConstants`).
   - `LV:1037-1045` `HeroBody`, `HeroAnim`, `HeroTile`, `FogBlend`, `KnownTerrain`, `GetLightBaseEnergy`, `GetLightUp`; `LV:1026-1036` `Blocks`, `Cards`,
     `ModelScenes`, `Models`, `Items`, `ItemOrbs`, `Lights`, `Torches`, `AmbientDust` (mutable collections exposed; tests even write `ModelScenes[id]`,
     `LevelViewTests.cs:407, 466`).
   - `Env:325` `Feature()` (alias of `Altar()`; only `MeshAndFogTests.cs:56`). Its doc comment (320-324) describes the altar and sits on the alias; `Altar()` (345) has none.
   - `FogMask.cs:34` `AtTile`, `:51` `VisAtTile`, `:14` `Res`; `Fx:155-156` `GetRimShader`/`GetDissolveShader` as public; `DashTrail.GetShader`.
   - `LV:1782` `RockKind`, `LV:1711` `MergeTerrain`, `LV:2662` `ItemCustomData` are public static for tests (see 4.1: they belong in Core).
   Fix: no deletion needed; when extracting modules (4.2) give tests a narrow read-only probe instead of the raw collections. Risk: med (test rewrites).

10. `[dead]` `LV:1052` `_itemShader` — a field written at 2620 and read only on the next line. Fix: make it a local. Risk: low.

11. `[dead]` shader: `LV:504-521` `cutaway_dist(vec2 p, bool front_only)` — its only call passes `true` (LV:549), so the `front_only ? ... :` false arms
    (510, 513-515) never run. `is_solid_cutaway` stays (used by `is_front_cutaway`). Fix: drop the parameter and the false arms. Risk: low; visual, no test.

12. `[dead]` shader: `LV:886-908` `FxCommonCode` is concatenated into `FlameShaderCode` (LV:943) where only `fx_vis` is used: `fx_hash`, `fx_noise` are
    unused there, and varying `lp` is written (946) and never read in the flame fragment. Fix: move `lp` into the stream shader; harmless otherwise. Risk: low.

13. `[dead]` stale comments naming things that no longer exist:
    - `NetHackPalette.cs:6` "matching LevelView.PALETTE" (grep `PALETTE` → only this line).
    - LV shader comments 104 `LevelView.COLD_FILL * COLD_FILL_STRENGTH`, 105 `LevelView.SURF_*`, 106 `LevelView.WALL_H`, 113/116 `SURF_FLAT`, 123 `SURF_WATER`
      (the C# names are `ColdFill`, `Surf*`, `WallH`).
    - `FogMask.cs:8` "F_CANSEE", "F_LIT and F_SEEN" (now `TileFlags.CanSee/Lit/Seen`); `DeathStage.cs:7` "DEATH_STAGE seconds" is still true but see 4.14.
    - `Env:15` says the floor is "1x0.1x1"; the mesh spans y -0.05..~0.058.
    Fix: reword. Risk: none.

14. `[dead]` wasted work at setup: `LV:1138-1145` builds a block `ShaderMaterial` for `arrow_up`/`arrow_down` via `AddBlock` and replaces it at once;
    `LV:2573-2577` `AddFxBlock` does the same for three fx blocks. Five materials built and dropped. Fix: let `AddBlock` take an optional material. Risk: low.

---

## 2. Duplicate code

1. `[dup]` SurfaceTool primitives copied across the three mesh files (Env's versions are supersets: canonical).
   - `AddTriCols`: `Env:1086-1108` ≡ `Wall:258-280` (byte-identical); single-colour variant `Item:922-943` (`AddTri`), `Wall:254-256`.
   - `AddQuad`: `Env:1079-1084`, `Wall:247-252`, `Item:915-920`.
   - `AddBevel` / `AddBevelCols`: `Env:1068-1077` ≡ `Wall:236-245`.
   - `Hash3`: `Env:1110-1115` ≡ `Wall:282-287`. (Same primes again in `LV:1565` and Core `LightLayout.cs:93-94`.)
   - Axis box: `Env:1040-1050` `AddBox`, `Env:704-714` `AddBoxXf` (xf second, no bottom), `Item:863-873` `AddBoxXf` (xf last, with bottom),
     `Wall:81-90` `AddCore` (= `AddBox(..., includeBottom: false)` with ±0.5).
   - Smooth quad: `Env:910-934` `AddSmoothQuadCols` (handles collapsed edges) vs `Item:895-913` `AddSmoothQuad` (does not).
   - Lathe: `Env:858-908` `AddLatheXf` vs `Item:735-824` `AddLatheXf`; the crease rule `RingN` is copied verbatim (`Env:875-882`, `Item:761-768`), as is the
     `segN` build (`Env:868-874`, `Item:754-760`). Env transforms normals by the inverse transpose (861), Item by `xf.Basis` (793): wrong under non-uniform scale,
     harmless today since no item lathe is scaled. `Env:818-843` `AddSheetLathe` is a third lathe.
   - Stone with bevel + apex fan + optional chipped corner: `Env:936-1015` `AddFlagstone`, `Wall:180-231` `AddCapStone` (same minus the chip),
     `Wall:92-178` `AddSideStone` (same on a side plane; chip switch `Wall:140-146` ≈ `Env:977-983`). The 2×2 split lines are copied too: `Env:28-37` ≈ `Wall:66-74`.
   - Boilerplate `var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); … return st.Commit();` ×34 (Env 17 builders, Item 15, Wall 1, DashTrail 1).
   Fix (smallest): one `internal static class MeshKit` (`Tri`, `Quad`, `Bevel`, `Box`, `SmoothQuad`, `Lathe`, `Hash3`) taken from Env; Wall and Item call it.
   Risk: med (winding/normals decide what is visible; one wrong `outHint` shows as a hole). Tests: `MeshAndFogTests` checks vertex counts/bounds/colour ranges of
   wall, env and item meshes, not winding: compare vertex+normal arrays before/after.

2. `[dup]` GLSL value noise + hash copied between shader strings.
   - `LV:137-148` `hash`/`noise` ≡ `LV:892-902` `fx_hash`/`fx_noise` (same body).
   - 3D value noise: `LV:772-785` `hash3`/`vnoise` vs `Fx:89-114` `hash3`/`noise3` (same trilinear structure, different hash).
   - Fog visibility lookup `clamp((p.xz + 0.5) / vec2(80.0, 21.0), …)` → `mix(fog_was, fog_now, fog_blend)` → `smoothstep(0.15, 0.85, .r)`:
     `LV:684-686` (block), `LV:872-874` (arrow), `LV:903-907` (`fx_vis`). The arrow shader could concatenate `FxCommonCode` like the two fx shaders do.
   - Flame fragment: `LV:956-964` (altar) and `LV:980-986` (torch) share core/teardrop maths with different constants.
   - HUD has its own `hash21` twice (`game/Shaders/hud_radial.gdshader:22`, `hud_panel.gdshader:14`), outside this area.
   Canonical: one shared chunk. With inline strings that is a `const string NoiseCode`; with files it is a `.gdshaderinc` (see 3.2). Risk: low; no test renders shaders
   beyond "compiles" (`LevelViewTests.cs:61-62` for rim/dissolve only).

3. `[dup]` Tile → world position `new Vector3(x, 0, y)` hand-written at every site; no helper exists (grep `TileToWorld|ToWorld|WorldOf` → none).
   Sites: LV 1014, 1199, 1277, 1374, 1442, 1564, 1774, 1935, 1949, 2028, 2683, 2693; Fx 330, 331; outside the area `Main.cs:237, 535`.
   The inverse (world → tile, `RoundToInt` / `FloorToInt(+0.5)`) is at LV 1212 and 2301-2302, and in GLSL `floor(p + 0.5)`.
   `LV:1199` `HeroPosition()` already is "hero tile → world" and is bypassed inside its own class at 1014, 1277, 1442, 1949.
   Canonical: `public static Vector3 TileCentre(int x, int y)` (+ `Vector2I`/`TilePos` overloads) next to the doc line LV:13 that states the rule.
   Risk: low. Tests: `LevelViewTests` asserts positions.

4. `[dup]` "kill the tween kept in node meta" — five copies of `if (n.HasMeta(k) && n.GetMeta(k).AsGodotObject() is Tween t && IsInstanceValid(t)) t.Kill();`
   - key `"tween"`: `LV:1991-1995` `KillMetaTween` (the helper), bypassed at `LV:1371-1372` and `Fx:555-559`.
   - key `"reveal"`: `LV:1431-1436` (`HideCorpse`) ≡ `LV:2052-2057` (`PlaceCorpse`).
   - key `"fx_tween"`: `Fx:561-565`, `Fx:805-809`. key `"scale_tween"`: `Fx:466-470`, `Fx:567-571`.
   Canonical: `KillMetaTween(Node node, StringName key)` (move to `CombatFx` as public static, or a small `Tweens` helper). Risk: low. Tests: combat section of `LevelViewTests`.

5. `[dup]` "kill `_heroTween`" block ×3: `LV:1008-1012`, `LV:1283-1288`, `LV:1444-1449`. Same shape again in `FollowCamera.cs:57-58, 69-73` and
   `DeathStage.cs:37-38, 54-58`. Fix: private `StopHeroTween()`. Risk: low.

6. `[dup]` `FindChild("AnimationPlayer", true, false) as AnimationPlayer` ×6: LV 1167, 1948, 2068, 2097; Fx 245, 574. `LV:2096` `AnimOf` is the helper;
   `LV:1948` runs the recursive search for every visible monster on every snapshot. Fix: a static `AnimPlayerOf(Node3D)` used by all, cached per model
   (a `Dictionary<Node3D, AnimationPlayer?>` beside `_tileModels`, or in the pool entry). Risk: low.

7. `[dup]` `LV:1953-1975` `PlaceModel` walk and dash branches differ only in duration (0.25 vs 0.12), easing and the trail; both end with the same
   `LookAt` / `PlayAnim("walk")` / `KillMetaTween` / `CreateTween` / `SetMeta("tween")` / idle callback. `model.LookAt(from + (to - from), …)` (1955, 1965) is `LookAt(to, …)`.
   Fix: one `MoveModel(model, to, secs, dash)`. Risk: low. Tests: `LevelViewTests` dash/walk checks.

8. `[dup]` `LV:1345-1350` (`TakeDying`) and `LV:1842-1847` (`BuildCards`) both scan `events` for `kind == "kill"` and build the tile; the snapshot arrays are
   re-marshalled out of the dictionary per method: `terrain` at 1226, 1690, 1830; `flags` at 1227, 1829; `monsters` at 1240, 1831; `gclass` 1691, 1827;
   `chars` 1692, 1826 (`AsByteArray`/`AsInt32Array` copy each time). Fix: parse once in `Apply` (or take the typed `Snapshot`, 3.1). Risk: low.

9. `[dup]` MultiMesh + instance setup: `LV:2535-2551` (`AddBlock`), `LV:2624-2637` (items), `LV:2640-2659` (orbs); fill loops `LV:1642-1649`, `2670-2686`, `2688-2695`.
   Fix: `NewInstances(mesh, material, y, customData)` + `Fill(mm, list, …)`. Risk: low.

10. `[dup]` particle material recipes: `LV:2410-2465` (embers) and `LV:2470-2517` (dust) build Gradient → GradientTexture1D → ParticleProcessMaterial →
    StandardMaterial3D → QuadMesh with the same property set; one-shot `CpuParticles3D` + "free after lifetime + 0.2" tween: `Fx:692-712` (dust) ≡ `Fx:735-759` (sparks).
    Soft radial alpha texture built per pixel twice: `LV:2385-2403`, `Fx:632-654`. Fix: optional; a `Burst(mesh, at, lifetime, config)` in Fx is the cheap half. Risk: low.

11. `[dup]` feature symbol → kind is decided in three places: `LV:1700-1707` `FeatureBlock` (`{ \ # |`, else altar), Core `MinimapModel.cs:96-101`
    (`_` altar, `{` fountain, else Feature), Core `NewcomerHints.cs:187-190` (by glyph name). The altar test `GetValueOrDefault(i, '_') == '_'` is repeated at
    `LV:1601`, `1613`, `2191`. Canonical: a Core `enum FeatureKind { Altar, Fountain, Throne, Sink, Grave, Other }` + `FeatureKinds.Of(int ch)`; views map the enum.
    Risk: low. Tests: `MinimapModelTests`, `ItemShowcase.cs:67`.

12. `[dup]` door axis: `LV:1771` (`inRowWall`) ≡ Core `FogMaskLogic.cs:58` (`inRow`): the mesh orientation and the mask's door axis must agree and are derived twice.
    Canonical: `MapConstants.DoorInRow(terrain, x, y)`. Risk: low. Tests: `DoorTest`, `FogAndLightTests`.

13. `[dup]` `(flags[i] & (byte)TileFlags.CanSee) != 0` ×5 in views (LV 1873, 1881, 1897, 2176; `PoolMist.cs:25`) and ×5 in Core; "seen or in view" mask at
    `LV:1786` ≡ `FogMaskLogic.cs:49`. No helper exists. Canonical: `MapConstants.CanSee(flags, i)` / `Known(flags, i)` (or extension on `TileFlags`). Risk: low.

14. `[dup]` identical colour literals: wall tint `LV:1099` = `1100`; rock via `RockColor` (good); door `1117` = `1118`; water `1125` = `1149`; outline colour
    `new Color(0, 0, 0, 0.8f)` at `LV:2120` and `Fx:501`. Fix: name them beside `RockColor` (LV:26). Risk: none.

---

## 3. A pattern already exists elsewhere

1. `[existing-pattern]` typed `Snapshot` — `dotnet/NetHack3D.Core/Snapshot.cs:48-65` (`Terrain`, `Flags`, `GClass`, `Color`, `Chars`, `Monsters`, `Glyphs`,
   `Lights: LightSource`, `Hero: TilePos`, `Depth`, `Dnum`, `Hp`, `Events: CombatEvent`, `Vanishes: MonsterVanish`), built once by
   `game/Scripts/Bridge/SnapshotParser.cs:13`; `Main.ApplySnapshot` has it in hand (`Main.cs:464`). `MapScreen.Apply(Snapshot)`, `HerePanel.Apply(Snapshot)`,
   `CharacterSheetView.Apply(Snapshot)`, `Minimap.Apply(Snapshot)` take it.
   Bypassed by `LV:1224` `Apply(Godot.Collections.Dictionary s, …)` (called with `raw` at `Main.cs:471`) and everything under it, with string keys:
   LV 1226-1228, 1232, 1240, 1256, 1262, 1273, 1301-1305, 1313, 1348-1351, 1690-1692, 1726-1727, 1826-1832, 1845-1846, 2140; and `Fx:285-332`
   (`Play(Godot.Collections.Array events, …)`, `Fire` reading `"x" "y" "from_x" "from_y" "kind"`).
   Fix: `Apply(Snapshot s, float stepTime)`, `Fx.Play(IReadOnlyList<CombatEvent>, …)`; event kinds become constants or an enum in Core.
   Two behaviours to keep: `ShowHpDrop` skips snapshots without an `"hp"` key (LV:1273) and `PlayVanishes` runs only if `"vanishes"` is present (1262);
   the typed object has `Hp = 0` / empty list instead, so presence must be modelled (`int? Hp`) or checked as `Main.cs:473` does.
   Risk: med (42 `view.Apply(TestContext.MakeSnap(...))` calls in tests pass dictionaries; give `MakeSnap` a typed twin or parse in the test helper).

2. `[existing-pattern]` shaders as `.gdshader` resources loaded once — `game/Scripts/HudTheme.cs:197-204` (`_panelShader ??= GD.Load<Shader>("res://Shaders/hud_panel.gdshader")`),
   `HubView.cs:36`, `HudButton.cs:151`. Bypassed by ~1000 lines of GLSL in C# strings: LV 97-764 (block), 766-830 (item), 832-851 (orb), 856-883 (arrow),
   886-908 (fx common), 914-937 (stream), 940-965 (flame), 967-987 (torch flame); `Fx:58-71` (rim), `Fx:73-135` (dissolve); `DashTrail.cs:24-42`; `PoolMist.cs:115-161`.
   Fix: move to `game/Shaders/world_*.gdshader` (+ a `world_common.gdshaderinc` for hash/noise/fog visibility, which also closes 2.2); keep the constants the
   strings cannot see as uniforms. Costs: the Tile grid size `80.0, 21.0` (3.3) then needs a uniform or a generated include. Risk: med (shader compile errors show only at
   run time; `LevelViewTests.cs:61-62` checks two of the twelve compile). Saves 37% of LevelView.cs.

3. `[existing-pattern]` `MapConstants.Cols` / `Rows` (`MapConstants.cs:56-57`) — bypassed by GLSL literals `80.0` / `21.0` at LV 341, 342, 684, 872, 904.
   Fix while inline: interpolate (`$$"""… vec2({{Cols}}.0, {{Rows}}.0) …"""`) or a `const vec2 GRID` in the shared chunk. Risk: low.
   Related triple re-export of the same two numbers: `LV:18-19`, `FogMask.cs:15-16`, `FogMaskLogic.cs:11-12`; `LevelView.Cols`/`FogMask.Cols` have no outside users.

4. `[existing-pattern]` `Surf*` ids (`LV:69-76`) — bypassed in the block shader by bare integers in 40 comparisons (`surface == 2` … LV 459-753, list via
   `grep -n "surface == [0-9]" LevelView.cs`). Fix: emit `const int SURF_WALL = 2;` … into the shader from the C# constants. Risk: low.
   Same for the defaults `wall_height = 1.6` / `rock_height = 1.6` (LV 106, 109) that restate `WallH` (LV:20).

5. `[existing-pattern]` cached `StringName` for names used at run time — `LV:40-41` (`TorchMotionParameter`, `TorchFadeParameter`). Bypassed where a C# `string`
   is converted on each call: `LV:2256` (`"fog_blend"`, every frame while the fog blends), `LV:1763-1766` (4 globals per snapshot), `PoolMist.cs:34`
   (`"world_to_level"` per snapshot), `DashTrail.cs:71` (`"progress"` every tween step), and the meta keys `"tween" "reveal" "mon" "shade" "rest" "fx_tween"
   "scale_tween" "hit_h" "word_h"` (36 `*Meta("…")` calls in LV + Fx). Fix: `static readonly StringName` per name. Risk: low.

6. `[existing-pattern]` `TilePos.InBounds` / `MapConstants.TerrainAt` (`MapConstants.cs:8, 63`) — hand-rolled bounds checks at `LV:1213` and `LV:1655`.
   Fix: `new TilePos(x, y).InBounds`. Risk: low.

7. `[existing-pattern]` `MapConstants.IsFrontWall` (`MapConstants.cs:90`) — wrapped by `LV:1780`; see 1.9. `LightLayout.Flicker` wrapped by `LV:2247`.

8. `[existing-pattern]` item class symbols — Core `MapConstants.InventoryOrder` (`MapConstants.cs:61`, `"$\")[%?+!=/(*`0_"`) and `ItemsList.cs:44` (class → tab).
   `Item:22-39` `ItemChars` re-lists the same 15 symbols as bare ASCII codes (33, 63, 36 … with the char in a comment) mapped to mesh names, and `LV:1860`
   tests a trap as `chars[i] == 94`. Fix: char literals (`['!'] = "potion"`, `'^'`), and a Core test that `ItemChars.Keys` equals `InventoryOrder`. Risk: low.
   Tests: `MeshAndFogTests` iterates `ItemChars`.

9. `[existing-pattern]` per-instance shader values via `instance uniform` — `LV:971-972` + `SetInstanceShaderParameter` (LV:2236-2237) let all torch flames share one
   material (`_torchFlameMaterial`, LV:2349). Bypassed by `DashTrail.cs:59-62` (a new `ShaderMaterial` per trail for `color`/`progress`) and `Fx:520-525`
   (a new `StandardMaterial3D` per hit flash). Fix for DashTrail: `instance uniform` + `mi.SetInstanceShaderParameter`. Risk: low. Tests: `LevelViewTests.cs:424`
   finds the trail by `MaterialOverride.Shader == DashTrail.GetShader()` and would still pass with a shared material.

10. `[existing-pattern]` one shared `Shader` per source — `LV:2599` (`_blockShader ??=`), `Fx:155-156`, `DashTrail.cs:79-86`. Bypassed by `LV:2576` (`AddFxBlock`
    builds a new `Shader` per call, so `StreamShaderCode` is compiled twice: 1135, 1136), `LV:1140`, `LV:2650`, `PoolMist.cs:45`. Fix: cache by source. Risk: low.

11. `[existing-pattern]` named mesh placement constants in EnvMesh — `Env:329` `FeatureBase = -0.27f` (private), `Env:161` stairs `y0 = -0.21f`,
    `Env:547` `SinkNozzle`, `Env:481` spout landing radius `0.335`. LevelView restates them as literals that must stay equal: `0.27f` at LV 1122, 1124, 1127, 1129,
    1133, 1137; `0.21f` at 1120; `new Vector2(0.0f, -0.19f)` at 1132; `0.335f` at 1126 (the comments in Env say "where LevelView places it").
    Fix: make them `internal const` in EnvMesh and use them in `_Ready`. Risk: low.

12. `[existing-pattern]` water constants `LV:23-24` (`WaterCenterY`, `WaterThickness`) — the lava block at `LV:1150` writes `0.05f` and `-0.15f` again.

---

## 4. Bad patterns

1. `[bad]` rules and classification living in the view (pure functions over `byte[]`/`int[]`, no Godot type needed; Core already hosts their siblings
   `LightLayout`, `FogMaskLogic`, `MapConstants.IsFrontWall`):
   - `LV:1711-1722` `MergeTerrain`, `LV:1652-1657` `ClearHeroTile`, `LV:1724-1732` `LevelChanged`, `LV:1675-1698` `RememberFeatures` + the per-Level stores
     `_knownByLevel`, `_featureCharsByLevel` (1077-1079): the Hero's memory of each Level.
   - `LV:1782-1812` `RockKind`, `LV:1814-1822` `IsFrontDoor`, door axis in `LV:1769-1778`, `LV:1700-1707` `FeatureBlock`.
   - `LV:1859-1860` "what gets a Card" (monster/object/effect, or a trap `^`), `LV:1384-1405` `DyingModel` (which monster an event's kill belongs to; `DyingReach`).
   - `LV:2298-2322` `HasTorchSight` + `BlocksTorch` (grid line of sight, what blocks light), `LV:2273-2296` falloff maths.
   - `LV:1479-1550` debris scatter (deterministic placement from a tile hash) and the tile hash `LV:1565`.
   - `Item:22-39` symbol → item kind.
   Fix: `NetHack3D.Core.LevelMemory` (`Update(Snapshot) → known terrain, feature chars, changed`), `TerrainShapes` (`RockKind`, `IsFrontDoor`, `DoorInRow`,
   `FeatureKind`), `LightLayout.HasSight(known, from, to)`. Return enums, not block-name strings (`"front_rock"`, `""`).
   Risk: med. Tests today: `LevelViewTests.cs:103-114` (merge/known via the view), `MeshAndFogTests` (`RockKind` ×4, `MergeTerrain` ×3) need a Godot run;
   in Core they become xUnit tests like `FogAndLightTests`. `HasTorchSight`, `DyingModel`, debris and `IsFrontDoor` have no direct test.

2. `[bad]` `LevelView` is a god class: 2697 lines, 40 fields, 60 methods. Map of responsibilities and what could leave:
   | Lines | Responsibility | Extract as |
   |---|---|---|
   | 18-95 | tuning constants: walls, torch/candle/hero/source lights, glow, hero step, surfaces, items, dash | stay, or `LevelLook` static |
   | 97-987 | eight shader sources (block shader alone 667 lines) | `game/Shaders/world_*.gdshader` (3.2) or `LevelShaders` static class |
   | 989-1091 | state: light states, item spots, public probes, pools, scratch lists | splits with the modules below |
   | 1093-1158, 2535-2616 | block registry: name → mesh, tint, y, surface, accents (`_Ready` first 66 lines, `AddBlock`, `SetAccent`, `SetWaterRings`, `AddFxBlock`, `MakeBlockMaterial`, `MakeBox`, `MakeCylinder`) | `TerrainBlocks : Node3D` with `Rebuild(known, flags, featureKinds)`; owns `Blocks`, `_blockTransforms` |
   | 1476-1650 | terrain → instance transforms (`BuildBlocks`, debris) | same `TerrainBlocks`; debris placement to Core (4.1) |
   | 1652-1732 | Level memory (known terrain, feature chars, level key, `Reset`) | Core `LevelMemory` (4.1) |
   | 1734-1767 | fog textures + global shader parameters (`ApplyFog`) and their fade in `_Process` 2253-2257 | `FogOfWar` (non-node): `Apply(terrain, flags, changed)`, `Tick(dt)`, `Blend`; `FogMask` already half of it |
   | 1769-1822 | terrain classification | Core `TerrainShapes` (4.1) |
   | 1161-1182, 1199-1203, 1281-1295, 1440-1474 | Hero model, tween, animation | `HeroActor : Node3D` with `Place(tile, changed, stepTime)`, `Collapse()`, `Body`, `Anim` |
   | 1326-1438, 1925-2108 | monster models, dying, corpses (pools, tweens, meta) | `Creatures : Node3D` with `Place(monsters, glyphs, flags, events)`, `ModelAt`, `Dying`, `CorpseFollows` (what CombatFx needs) |
   | 1824-1923, 2110-2127 | per-tile classification into card / model / corpse / item (`BuildCards`) + Card pool | orchestration stays; `Cards` pool small enough to stay |
   | 2618-2696 | item MultiMeshes + orbs | `FloorItems : Node3D` with `Fill(IReadOnlyList<ItemSpot>)` |
   | 2129-2243, 2259-2333 | light pool, torch placement, flicker, hero-light dimming | `LevelLights : Node3D` with `Rebuild(known, flags, sources, featureKinds, hero)`, `Tick(dt, heroPos)` |
   | 2335-2533 | torch node, ember/dust particle recipes, soft dot texture | with `LevelLights` (torch, embers) and `HeroActor` or own `Dust` |
   | 1205-1222 | screen → tile picking | stays (or static with 2.3's helper) |
   | 1224-1279, 1297-1324 | `Apply` orchestration, HP-drop word, vanish trails | stays: this is LevelView |
   Order that keeps each step small: shaders out (mechanical) → Core `LevelMemory` + `TerrainShapes` (unit-testable) → `LevelLights` → `Creatures`.
   Risk: med-high in total, low per step; `LevelViewTests` (600 lines) reaches into `Blocks`, `Lights`, `Torches`, `Models`, `Cards` and pins the current shape.

3. `[bad]` god methods (> 80 lines): `LV:1093-1197` `_Ready` (105), `LV:1554-1650` `BuildBlocks` (97), `LV:1824-1923` `BuildCards` (100),
   `Fx:321-406` `Fire` (86), `Wall:92-178` `AddSideStone` (87), `Item:117-212` `Scroll` (96), `Item:735-824` `AddLatheXf` (90), `Env:936-1015` `AddFlagstone` (80).
   Near: `LV:2129-2202` `BuildLights` (74), `LV:1925-1989` `PlaceModel` (65). Fix for `_Ready`: a data table
   `(name, mesh, tint, y, surface, accents?)[]` instead of 45 statements + 9 post-hoc `((ShaderMaterial)Blocks[..].MaterialOverride).SetShaderParameter` casts
   (LV 1101, 1108-1109, 1114-1116, 1119, 1154-1158). Risk: low.

4. `[bad]` everything is rebuilt on every snapshot, including each travel step: `BuildBlocks` walks 1680 tiles and re-uploads every MultiMesh (LV:1642-1649) though
   terrain rarely changes between turns; `PlaceCorridorDebris` allocates a `System.Random` per corridor tile (LV:1516) and `PlaceFloorDebris` per debris tile (1490);
   `MergeTerrain` clones the map (1713); `FogMaskLogic.BuildBaseRgba8` allocates nine 1680-element arrays (FogMaskLogic.cs:17-29, 72, 101, 113) + two `Image`s
   (FogMask.cs:24, 46); `BuildLights` allocates `order`, a comparison closure and a `HashSet<int>` (LV:2148-2162), `LightLayout.Torches` a new list.
   Fix (smallest): skip `BuildBlocks` when `_known` equals the previous known map and the Seen/CanSee bits of Stone tiles did not change (only `RockKind`,
   LV:1786, reads flags); replace `System.Random` by a small struct hash RNG. Risk: low-med. Unverified: the cost was read from the code, not profiled.
   Tests: `LevelViewTests` block counts.

5. `[bad]` per-frame work in `_Process` (LV:2249-2271): no managed allocation except the `string → StringName` at 2256 (3.5), but `HeroLightTarget` (2273-2296) walks a
   grid ray to every torch that `AffectsHero` each frame though its inputs change only when the Hero's drawn position or the lights change; `UpdateLight` sets two
   instance shader parameters and two light properties per visible light per frame (needed for flicker). Fix: cache `HasTorchSight` per (hero tile, light) and
   recompute when `Mathf.RoundToInt(_hero.Position)` changes. Risk: low. Tests: `LevelViewTests` hero-light checks.
   `FollowCamera._Process` (97-133) allocates nothing.

6. `[bad]` state duplicated between fields:
   - `_sameLevel` (LV:1080) is `!changed` (1230); `PlaceHero`/`RememberFeatures`/`ApplyFog` take `changed` as a parameter while `ShowHpDrop`, `PlaceModel`,
     `BuildLights`, `Apply` read the field. One of the two.
   - one array, three names: `_knownField` (1076), `_known` (1049, a public snake_case alias that the class itself uses 11 times), `KnownTerrain` (1043).
     Same for `_heroBody` / `_hero_body` / `HeroBody`.
   - parallel lists indexed together: `Lights` + `_lightStates` (1034, 1059), `Torches` + `_torchEmbers` (1035, 1058), and the flame mesh found by name each
     snapshot (`t.GetNode<MeshInstance3D>("Flame")`, LV:2179). Fix: `record struct Torch(Node3D Root, MeshInstance3D Flame, GpuParticles3D Embers)`;
     `LightState` gains the `OmniLight3D`.
   - `_tileModels` (1081) is rebuilt from the `Models` pools each snapshot, and `TakeDying` scans it by value to remove one entry (1359-1369).
   - per-node state in string-keyed metadata instead of fields: `"mon"` (LV:1386, 1395, 1986), `"tween"`, `"reveal"`, `"shade"` (LV:2032, 2092), `"rest"`,
     `"fx_tween"`, `"scale_tween"`, `"hit_h"`, `"word_h"` (Fx). Untyped, boxed through `Variant`, invisible to the compiler. Fix: a `Creature` class
     (model, rig, anim, mon, walk tween, shade material, hit/word height) held in the pools. Risk: med.
   - `LevelChanged` (LV:1724) is named as a query and assigns `_level`.

7. `[bad]` magic numbers repeated or unnamed (the file otherwise names its tuning values at LV:18-86):
   - monster step timing `0.25f` (LV:1960), dash `0.12f` (1970), walk/dash threshold `2.0f` (1953, 1963) next to the Hero's named `HeroStep`/`HeroWalkMax = 1.5`.
   - debris radii `0.19f` / `0.105f` at LV 1501 and 1548, again as mesh sizes at `Env:56`; `0.49f` (1508).
   - door `1.3f` + `0.65f` (LV:1117), `FrontWallH + 0.05f` twice (1118), open-door offset `0.42f` twice (1776), torch offsets `0.5f`/`0.8f`/`0.1f` (2155-2156, 2171,
     2177), card heights `0.6f`/`0.9f` (1898), arrow heights `1.08f`/`0.42f` (1138-1139), source light `1.0f`, `+ 2.0f`, `0.8f` (2143), candle `1.4f`, `- 0.1f` (2195).
   - "remembered" dimming has eight unrelated values: `RememberedShade` 0.55 (LV:65), item 0.45 (793), orb 0.35 (849), arrow 0.35 (878), stream 0.25 (934),
     flame 0.2 (962), Card `Darkened(0.6f)` (1897), corpse alpha 0.65 (2033) vs `Fx:37` `CorpseShade` 0.45.
   - `Fx:346-363, 373, 383-388, 398-403, 416-422`: squash scales, trauma, hit-stop and spark counts as literals per event kind, beside the named constants at Fx:15-49.
   - `FollowCamera.cs:120-125` shake frequencies (fine as a block, but `32.0f` is the tunable).
   Fix: name the ones that appear twice or pair with an existing constant. Risk: none.

8. `[bad]` two-way coupling `LevelView` ↔ `CombatFx`: LevelView owns and drives Fx (`Fx.Play(events, this)` LV:1265, `Fx.Word` 1277, `Fx.SpawnDissolveEcho` 1320, 1457,
   `Fx.Clear` 1415) and uses its statics for model plumbing that is not combat (`CombatFx.ApplyRim` LV:1180, 1940; `RigOf` 1337, 2071; `Meshes` 2076; `BoundsOf` 2077;
   `CorpseShade` 2033, 2088; `FallTime` 1290, 2041), while Fx calls back into the view (`view.ModelAt`, `BodyOf`, `AnimOf`, `Dying`, `CorpseFollows`, `CollapseHero`,
   Fx:328-393). Fix: the model helpers (`RigOf`, `Meshes`, `BoundsOf`, `ApplyRim`, `PlayOnce`/`PlayAnim`) move to a `ModelKit`; Fx takes an
   `ICombatStage { Node3D? ModelAt(tile); Node3D BodyOf(m); AnimationPlayer? AnimOf(m); Node3D? TakeDying(tile); bool CorpseFollows(tile); void CollapseHero(); }`.
   Risk: med. Tests: `LevelViewTests.cs:538-600` builds a bare `CombatFx`.

9. `[bad]` static mutable state that outlives the scene: `Fx:146-153` (`_bloodTex`, `_dustMesh`, `_sparkMesh`, `_rimShader`, `_dissolveShader`, `_heroRimMat`,
   `_monsterRimMat`, `_rimmedCache`), `DashTrail.cs:44-45`, `Item:41`. `_rimmedCache` (Fx:153) is keyed by `Material` instances and never cleared: it pins every
   source material and its duplicate for the process lifetime (bounded by distinct monster materials, so a leak only in the "restart many times in one process"
   sense that `RestartTest` exercises). `Engine.TimeScale` is global state written at Fx:278, 313, 447, 452; `Clear()` (313) resets it to 1.0 unconditionally,
   which would also undo a time scale set by anyone else. Fix: acceptable as caches; clear `_rimmedCache` in `Clear()`/`_ExitTree`, or make the caches instance
   fields of the one `CombatFx`. Risk: low.

10. `[bad]` signal/lambda lifetime: `LV:1380` `m.TreeExiting += () => ForgetDying(capturedTile, capturedM)` is a capturing lambda that cannot be removed with `-=`
    (godot-csharp skill, Gotchas: lambdas that capture are not auto-disconnected). It is safe only because the emitter `m` is freed right after; if the view is freed
    first the callback runs on a disposed `LevelView` (it touches the managed `Dying` dictionary only, so no exception today). Same shape: `Fx:298`
    (`CreateTimer(...).Timeout += () => Fire(captured, view, gen)`, guarded by `gen` and `IsInstanceValid(view)` at 323, but not by `IsInstanceValid(this)`: after the
    `CombatFx` is freed, `Fire` would call `AddChild` on a disposed node if `_gen` still matches) and `Fx:449`. Fix: guard `Fire` with `IsInstanceValid(this)`
    / `IsInsideTree()`, or bump `_gen` in `_ExitTree` (Fx:273-280 already handles the hit-stop id there). Risk: low. Unverified: no crash was reproduced.

11. `[bad]` shared resources mutated per call: `LV:2105` sets `anim.GetAnimation(name).LoopMode = Linear` on every `PlayAnim` (several per snapshot per model) and
    `Fx:864, 870` set it on every `PlayOnce`; the `Animation` is a resource shared by every instance of that model. Fix: set loop modes once when the scene is first
    loaded (`SpeciesId`, LV:2003). Risk: low.

12. `[bad]` errors swallowed into silent fallbacks:
    - `Item:74` `Build` returns an empty `ArrayMesh` for an unknown kind (an invisible item, no log).
    - `LV:1711-1715` `MergeTerrain` drops the Hero's memory when lengths differ; `LV:1786` `RockKind` ignores `flags` of the wrong length.
    - `LV:1726-1727` missing `dnum`/`depth` become 0, `LV:1232, 1256` missing `events`/`lights` become empty arrays; but `s["terrain"]`, `s["flags"]`, `s["hero"]`,
      `s["monsters"]`, `s["gclass"]`, `s["chars"]`, `s["color"]`, `e["kind"]`, `e["x"]`, `e["from_x"]` throw `KeyNotFoundException` when absent. Mixed policy.
    - `LV:1163-1179` a missing Hero model silently becomes a capsule; `LV:2003` a missing monster model silently becomes a Card (intended, ADR 0006: fine, but no log
      for the Hero's).
    - `LV:2101-2108` `PlayAnim` and `Fx:860-863` `PlayOnce` no-op on a missing clip (intended; `PlayOnce` returns the fact, `PlayAnim` does not).
    Fix: `GD.PushWarning` once for the unknown item kind and the missing Hero model; a typed `Snapshot` (3.1) removes the mixed key policy. Risk: low.

13. `[bad]` blocking loads in the snapshot path: `LV:2003` `GD.Load<PackedScene>` and `LV:1939` `Instantiate` run inside `Apply` the first time a species is seen
    (also `ResourceLoader.Exists` per new species). `SpeciesId` (LV:1997) is named as a getter and loads a scene and creates a pool. Fix: rename (`EnsureSpecies`);
    preload is optional. Risk: low. Unverified: hitch size not measured.

14. `[bad]` inconsistent naming inside the area:
    - `DeathStage.cs:14-16` `DEATH_STAGE`, `DEATH_ZOOM`, `DEATH_FADE` are SCREAMING_CASE; every other constant here is PascalCase (`HeroStep`, `FallTime`, `TrailY`).
    - Shader source constants: `…ShaderCode` in LV and Fx, `StreakShader` (`DashTrail.cs:24`), `MistShader` (`PoolMist.cs:115`).
    - `PoolMist.cs` is the only file of the eleven that is `internal sealed class` with a primary constructor and no `[GlobalClass]`, names the row axis `z`
      (21-31, 85-113) where the rest say `y`, and declares its shader at the bottom; it also has no explicit `using System…` (the project has
      `ImplicitUsings`, `game/NetHack3D.csproj:8`), while LV, Fx and Item spell out `using System.Collections.Generic`, and Env writes
      `System.Collections.Generic.List<Vector2>` in full (Env:529, 627, 685).
    - Lazy shader getters come in three styles: `??=` (LV:2599, Fx:155), `if (x == null) { x = … }` (`DashTrail.cs:81-85`), eager field (`LV:2620`).
    - `EnvMesh`, `WallMesh`, `ItemMesh`, `FogMask`, `DashTrail` are `[GlobalClass] partial class … : RefCounted` with static members only: never instantiated
      (grep `new (EnvMesh|WallMesh|ItemMesh|FogMask|DashTrail)\(` → none). With the GDScript aliases gone (1.1) they can be `static class`, like `NetHackPalette`.
    Risk: none-low.

15. `[bad]` `LV:1026-1036` public mutable collections (`Blocks`, `Cards`, `ModelScenes`, `Models`, `Corpses`, `Dying`, `Items`, `Lights`, `Torches`) expose the pools;
    `Fx:392` reads `view.Dying` directly. Fix with 4.2/4.8: `IReadOnly…` views or accessor methods. Risk: med (tests).

16. `[bad]` `LV:1069` `_previousLightFade` keys a dictionary by exact `Vector3` light position (float equality) to carry a light's fade across rebuilds; it works
    because positions are recomputed from the same integers, and breaks silently if any offset becomes non-deterministic. Fix: key by `(TilePos, kind)`. Risk: low.

17. `[bad]` `LV:1659-1673` `Reset()` clears memory, HP and effects but leaves `_heroTween`, `_heroTile`, `_tileModels`, `_corpseTiles`, the model pools' visibility,
    `_fogBlend` and the light fades as they were; the next `Apply` repairs most of it because the level key is reset to (-1,-1). Unverified as a bug (`RestartTest`
    passes by report of its existence only; not run here). Fix: stop the hero tween in `Reset` via the helper from 2.5. Risk: low.

---

## Conventions observed

Things these files do consistently; a reviewer should hold new code to them.

1. Tile (x, y) is world (x, 0, y), one unit per Tile, Tile centres on integers; blocks are built around their own centre and lifted by the instance's y.
   `LevelView.cs:13`, `LevelView.cs:2546`.
2. Grid size, terrain kinds, glyph classes and tile flags come from Core enums/constants, cast from the snapshot bytes: `(TerrainKind)terrain[i]`,
   `(byte)TileFlags.CanSee`, `MapConstants.Cols`. `LevelView.cs:1563`, `PoolMist.cs:9-10`.
3. Pure grid logic sits in a Core static class and the Godot file is a thin adapter that only wraps the result in an engine type. `FogMask.cs:21-27` over
   `FogMaskLogic.cs:14`; `LevelView.cs:2146` over `LightLayout.cs:32`.
4. Tuning values are `public const` / `public static readonly Color` in PascalCase at the top of the class, read by tests by name. `LevelView.cs:18-86`,
   `CombatFx.cs:15-49`, `DashTrail.cs:13-16`.
5. Procedural mesh builders are `public static ArrayMesh Name()` on a static-only class, use `SurfaceTool` with `Triangles`, and carry material roles in vertex
   `COLOR`, documented in the class summary; triangle winding is fixed by an `outHint` normal instead of by vertex order. `EnvMesh.cs:9`, `ItemMesh.cs:10-15`,
   `WallMesh.cs:8`, `EnvMesh.cs:1086-1097`.
6. Variation is deterministic: integer hashes of tile or part indices, never unseeded randomness, so a Level looks the same every time it is drawn.
   `EnvMesh.cs:1110`, `LevelView.cs:1565`, `LevelView.cs:1490`, `LightLayout.cs:93`.
7. Many-of-a-kind geometry is one `MultiMeshInstance3D` per kind, keyed by a string name, refilled from a reused scratch list per snapshot; per-instance data goes
   in `INSTANCE_CUSTOM`. `LevelView.cs:2535-2551`, `LevelView.cs:1086`, `LevelView.cs:2684`.
8. Nodes that come and go are pooled and hidden, not freed: grow on demand with `GetX(i)` / `EnsureX(i)`, hide the tail after the fill.
   `LevelView.cs:2110-2127` (Cards), `2324-2333` (lights), `2335-2383` (torches), `PoolMist.cs:55-71`.
9. Shared GPU resources are created once and cached in a nullable field with `??=`. `LevelView.cs:2599`, `LevelView.cs:2348-2349`, `CombatFx.cs:155-156`.
10. One-shot effects are a node + a tween bound to that node (`node.CreateTween()`), ending in `TweenCallback(Callable.From(node.QueueFree))`; never `Free()`,
    never a tween on the scene tree for a node that may die. `CombatFx.cs:506-509`, `DashTrail.cs:70-72`, `CombatFx.cs:710-712`.
11. A tween that can be superseded is kept (field or node meta) and killed behind `IsInstanceValid` before its replacement starts.
    `LevelView.cs:1444-1449`, `FollowCamera.cs:57-58`, `CombatFx.cs:466-470`.
12. Fog of war reaches every world shader through the global uniforms `fog_now`, `fog_was`, `fog_blend`, `vis_mask`, sampled by world xz; materials are not
    updated per Tile. `LevelView.cs:128-131`, `LevelView.cs:1763-1766`, `game/project.godot` `[shader_globals]`.
13. The view only shows: effects are scheduled and return at once, nothing waits on an animation before the next Command (ADR 0003 cited in the class doc).
    `CombatFx.cs:9-10`, `CombatFx.cs:285-301`.
14. Scheduled callbacks carry a generation counter and drop themselves when it has moved on. `CombatFx.cs:287`, `CombatFx.cs:323`, `CombatFx.cs:446-452`.
15. Smoothing is frame-rate independent: `1 - exp(-k * dt)`. `FollowCamera.cs:99`, `LevelView.cs:2270`.
16. Every type has an XML `<summary>` that says what it draws in the domain's words (Tile, Level, Hero, Snapshot, Card, Command capitalised as glossary terms);
    comments explain why, in the game's terms. `LevelView.cs:9-14`, `CombatFx.cs:6-11`.
17. Nullable reference types are on; engine objects that exist after `_Ready` are declared `= null!`, optional ones `?`. `LevelView.cs:1061-1066`.
18. Tests reach view state through read-only PascalCase members, not reflection. `LevelView.cs:1037-1045`.

---

## Not yet audited

All eleven view files, their inline shaders and the four Core modules were read whole. What was not finished:

- Nothing was built or run: no `dotnet build`, no test run, no profiling. Every perf claim (4.4, 4.5, 4.13) is read from the code; `RestartTest` vs `Reset()` (4.17) and the freed-`CombatFx` timer case (4.10) are unverified.
- Tests were only grepped for names, not read: `game/Tests/LevelViewTests.cs`, `MeshAndFogTests.cs`, `TravelAnimTest.cs`, `SmokeTest.cs`, `dotnet/NetHack3D.Core.Tests/FogAndLightTests.cs`, `MapConstantsTests.cs`. "Test covers it" in the items means "a test references the member", not that the assertion would catch a regression.
- Callers outside the area were only grepped: `game/Scripts/Main.cs` (how it drives `Level`, `Cam`, `Death`), `game/Scripts/Bridge/SnapshotParser.cs` and `NetHackBridgeClient.cs` (only the head of the parser was read; the presence semantics of `hp` / `vanishes` in 3.1 need checking there), `GetposView.cs`, `TileTip.cs`, `Minimap.cs`, `MapScreen.cs` (possible further tile-to-world sites and palette users).
- Skills were skimmed by heading and grep only: `.agents/skills/godot-csharp/SKILL.md` (Gotchas read), `.agents/skills/performance-optimization/SKILL.md` (not read), `godot-shaders`, `godot-3d-essentials` (not opened).
- Shader checks done: unused uniforms/varyings/functions by identifier count per shader string. Not done: unused locals inside shader functions, unused `out` parameters, and whether each `render_mode` flag is needed.
- Not checked: unused locals and unused private-method parameters in the C# files beyond the ones listed (no compiler warnings were collected; a build with `-warnaserror` off and IDE0051/IDE0052/IDE0060 on would list them).
- `game/main.tscn` and `game/project.godot` were grepped for script paths and `[shader_globals]` only (the `vis_mask` global was not confirmed to be declared there: the grep showed `fog_now`, `fog_was`, `fog_blend`).
- `LockedDoors.cs` was read; no view in this area uses it, so no finding refers to it.
