# 03 — Delete the snake_case aliases in the 3D world files

Status: resolved
Category: dead
Risk: low
Audit: world3d 1.1, 1.2, 4.14 (last bullet); tests-hygiene D7

The aliases forwarded to PascalCase members for GDScript tests that no longer exist. The only `.gd` left
(T/_restyle_shot.gd) calls PascalCase names; main.tscn names scripts only. Verified 2026-12-10: no caller.

## Sites (regenerate the list, it is longer than any hand-kept one)
```sh
cd /Users/janimatkala/dev/nethack/game/Scripts
grep -nE '^\s*public [^=(;]*\b[a-z][a-z0-9]*(_[a-z0-9]+)* *(\(|=>|\{)' LevelView.cs CombatFx.cs EnvMesh.cs WallMesh.cs ItemMesh.cs DashTrail.cs FogMask.cs FollowCamera.cs DeathStage.cs
```
Counts on 2026-12-10: ItemMesh 17 (+ `_gdItemChars`/`item_chars()` :41-55), CombatFx ~22, LevelView ~14 (incl. the
properties `_hero_body`, `_known`, `fx`), FollowCamera 10, EnvMesh 6, DashTrail 6, FogMask 5, DeathStage 5, WallMesh 1.

## Change
- Delete each alias and the comments that announce them (S/LevelView.cs:88, 1020, 1047).
- S/LevelView.cs:1218 `tile_at` has a body of its own: read it, confirm `TileAt` covers it, then delete.
- `LevelView._known` is used 11 times inside the class: replace with the backing field `_knownField` renamed `_known`
  (private), keep `KnownTerrain` for tests. Same for `_heroBody` / `_hero_body` / `HeroBody`.
- S/DeathStage.cs:24-44: with `start(Variant)` gone, inline `StartVariant` into `Start(FollowCamera, ColorRect, Callable then)`
  and use `_tween.TweenCallback(then)` in place of `_tween.Call("tween_callback", then)`.
- EnvMesh, WallMesh, ItemMesh, FogMask, DashTrail become `static class` without `[GlobalClass]`/`RefCounted` if nothing
  instantiates them (`grep -rnE 'new (EnvMesh|WallMesh|ItemMesh|FogMask|DashTrail)\('` → none on 2026-12-10). Their `.uid` files stay.

## Proof
Game build 0 errors; `-- mesh`, `-- level` same counts; `-- travel`, `-- restart` (the death stage has no test: start a game,
die in debug mode is out of scope, so read `Start` twice).

## Comments
- Deleted 81 aliases plus `CombatFx._meshes` (the grep can't see `_name` members: fixed in ticket 04's grep), `tile_at`,
  `item_chars` and its cache. `_knownField` → `_known`. The five mesh/fog helpers are `static class`.
- Members whose only outside users were the aliases: added to ticket 06.
- `-- travel` is flaky at the parent commit too (2 of 5 runs, different checks, random start room): not this ticket. For ticket 08/51.
