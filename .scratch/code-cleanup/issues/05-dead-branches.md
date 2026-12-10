# 05 — Remove branches, parameters and statements that can't run

Status: resolved
Category: dead
Risk: low; one commit, but verify each site by reading it first and skip (with a note under Comments) any that no longer holds
Audit: hud-views-a #1, #3-5, #14-15; hud-views-b §1; main-bridge-core 1a; world3d 1.4, 1.6, 1.10-1.12, 1.14

## Sites and change
HUD
- S/ItemsView.cs:289-290 `_rows[i].GetNodeOrNull<Control>("Glyph")` is always null ("Glyph" at :603 is a child of the row's
  HBox, not of the row). Delete both lines: the punch never played, so deleting keeps what the player sees.
- S/ItemText.cs:106-108: `entry.Keys ?? System.Array.Empty<int>()` (Keys is `int[]?`, the middle arm is unreachable). Moot if ticket 14 lands first.
- S/ContextList.cs:33 `Open(..., right, bottom)`: the one caller (S/CharacterSheetView.cs:169) passes `right: true` and no `bottom`. Drop both parameters and the left-side arm (:68) and the `Min(..., bottom)` (:71).
- S/MainMenuView.cs:95 `col.MoveChild(_ask, …)`: already at that index. Delete.
- S/HudTip.cs:34, 47-48 `Place(..., Rect2 under)` and the `Under` half of `Rule` (:70): the only Rule (S/Main.cs:229) returns `new Rect2()`. Drop it and the stale comment :31-32.
- S/GetposView.cs:71-72 null check on constructor-set properties; S/HintView.cs:82 second `SetAnchorsPreset`; S/HerePanel.cs:260 `MouseFilter = Ignore` on a `HudText.Make` label; S/MessageHistoryWindow.cs:42 `Position = Vector2.Zero`.
- S/Vitals.cs:35-57 `Glyphs`: every key has an icon in `IconNames` (:132-158) and the svg exists; check with
  `for each key: ls game/Assets/Icons/cond_<name>.svg`, then delete the table and keep the two-letter fallback (:579).
- S/Vitals.cs:175, 632 `!c.IsQueuedForDeletion()`: children are removed before QueueFree (:540).
- S/CharacterSheetView.cs:400 `MakeDivider()` → `HudTheme.Divider()` at :92, :106. S/HubView.cs:99-101 `rose` local = `_roseRect`.
- S/HudButton.cs:370-371 `Compass` loads an icon and sets `Icon = null`; S/HudButton.cs:162-182 `SetSelected(false)` runs `ShowMark`/`KeyRoom` twice.
Main
- S/Main.cs:473, 486, 492, 498 `raw.ContainsKey("hp"|"invent"|"spells")`: the Bridge sets all three on every Snapshot
  (gdext/src/nethack_bridge.cpp:800, 860, 888). Remove the four `if`s; then `_pack`/`_spells` (:124-125) are `_snap.Invent`/`_snap.Spells`: delete the fields (:612 already uses `snap.Invent`, :623 uses `_spells`).
- S/Main.cs:46 `BridgeNode` → a local in `_Ready`.
World
- S/ItemMesh.cs:550-573 `AddBarrel(..., bool band)`: `_ = band;`. Drop the parameter (callers :533, :536, :603) and the doc sentence :549.
- S/CombatFx.cs:51-56, 411-425 `FeedbackTier.Large`: no user. `Medium` is tests-only (T/LevelViewTests.cs:595): keep Medium, delete Large.
- S/LevelView.cs:1052 `_itemShader` → a local (:2620). S/LevelView.cs:1858 unnecessary assignment to `t` (IDE0059).
- S/LevelView.cs:504-521 shader `cutaway_dist(vec2 p, bool front_only)`: only called with `true` (:549). Drop the parameter and the false arms.
- S/LevelView.cs:886-908, 943-946: flame shader's unused varying `lp` moves to the stream shader.
- S/LevelView.cs:1138-1145, 2573-2577: `AddBlock` takes an optional material, so five materials are no longer built and dropped.

## Proof
Game build; `-- mesh`, `-- level`, `-- menu`, `-- ring`; `-- hub`, `-- sheet`, `-- layout`, `-- favs`, `-- spells`.
Shader edits: `-- level` compiles the block shader; look at one screenshot of a room with a front wall (cutaway) before and after.

## Comments
- All sites held on re-reading. Notes per site:
  - HudButton.SetSelected: only the repeated `ShowMark` went (Style hides the mark). The second `KeyRoom` stays: `CopyMargins`
    runs between and can overwrite the left margin.
  - Compass: `HudButton.Icon` takes `string? icon` (null = none).
  - Main: `_pack`/`_spells` → computed `Pack`/`KnownSpells` from `_snap` (the latest Snapshot's, as before).
  - HoverTip `Rule` → `Sideways` (`Func<Control, bool>`).
- Also removed, made dead here (per the conventions-reviewer): `BuildCards`' `terrain` copy and `CombatFx.Feedback`'s `sparkColor`.
- Shader proof: ItemShowcase `items_game.png` shows the room's south (front) wall cutaway. Before → after mean pixel
  difference is within the run-to-run noise of two identical builds (e.g. items_game 1.35 vs 2.72), and it looks the same by eye.
- Left for later: `AddFxBlock` compiles a new Shader per call (StreamShaderCode twice) → ticket 36; an `AddBlock(name, mesh, material, y)`
  overload would drop the dummy colours.
- Flaky suites (random start map): `-- favs` ("D-pad ↑ opens it", also at the parent commit), `-- smoke` (a different check each
  failing run: "s searches", "click travels", ", picks up"; 0/4 at the parent, 3/10 here, then 7/7 green). For ticket 08/51.
