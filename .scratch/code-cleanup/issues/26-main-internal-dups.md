# 26 — Main.cs: repeated blocks become one method each

Status: resolved
Category: dup
Risk: low each, but Main has no fast test: run the live suites named below after every step
Audit: main-bridge-core 2.10, 2.11, 2.14, 3.5, 3.6, 4.6

## Sites and change
- Ring opening ×3: S/Main.cs:535-538, 1250-1253, 1428-1431; `TileCommands.ForTile(_snap, t, _doors, _skills.Ready)` again at :1004, :1237 → `OpenRingAt(TilePos, Vector2 at, bool held)` and `CommandsAt(TilePos)`.
- Items and Spells pad blocks S/Main.cs:1088-1104 ≈ :1105-1120 → one method taking the view (both expose `PadButton`, `Move`, `Asking`).
- "This modal has the keys" ×4: :742-750, :751-759, :760-766, :767-773 → one helper taking the view's `Key`/`PadButton`.
- Dominant-axis stick → step ×5: :1295-1296, 1300-1303, 1307-1308, 1312-1314, 1321-1322 (`>` in some, `>=` in others); threshold `0.38f` at :1326, :1331 → Core `PadDirection.Step4(x, y)` / `Step8(x, y)` returning `(dx, dy)`, test-first, pinning today's `>`/`>=` per call site; name `0.38f`.
- `if (IsStepping()) FlushSteps();` ×5: :1381, 1421, 1437, 1550, 1579 → inside one `BeforeSend()`.
- "Close ring, hide tip" ×3: :1032-1035, 1627-1629, 1674-1676 → `CloseRing()`.
- `CancelAsk` :1526-1531 ≡ `CancelSpell` :1541-1546 → one.
- `OnItemVerb` :1477-1481 vs `OnRingChosen` :1441-1442 (`_pick` set twice) → `OnRingChosen` always assigns `_pick = entry.pick ?? ""`; `OnItemVerb` goes. Confirm by reading that no caller relies on `_pick` surviving a ring pick without one.
- `new TilePos(v.X, v.Y)` ×6: :727, 1000, 1371, 1426, 1458, 1465 → `LevelView.TileAt` returns `TilePos?`.
- Tab/LB/RB view cycling ×3: :778-781, 793-797, 1091-1094/1107-1110/1146-1149 → `TryCycleView(int step)` that checks `Asking()` itself.
- "Is anything open" lists ×4: :989, 1079-1080, 1282-1283, 1655-1656: leave for ticket 44 (`Modal Top()`), which replaces them.
- Fields declared mid-file (`_lt`, `_rt` :1728-1729; `_stackTop` :1616) move to the field block.

## Proof
`-- smoke`, `-- hub`, `-- pad`, `-- ring`, `-- door`, `-- spells`, `-- favs`, `-- getpos`, `-- sheet`; new Core facts for `Step4`/`Step8`.

## Added from audit/hud-cross.md 2.4, 2.5, 2.7
- Trigger "once per pull" edge detection twice: S/Main.cs:1728-1741 (`_lt`, `_rt`, `ItemsTrigger`) and S/TextPrompt.cs:35, 212-221 → one `PadInput.TriggerPulled(InputEventJoypadMotion)` fed from `Main._Input` for every event (Main's copy is fed only while the Items view is open, :717, so a pull can be dropped: that fix comes with the merge; say so in the commit).
- Stick "one step per push", third copy: S/TextPrompt.cs:36, 222-231 → the `Step4` helper.
- S/RadialMenu.cs:339-346 "letting go of RB while held picks": no pad path opens a held ring (`grep RightShoulder game/Scripts/Main.cs`) → delete the branch and the sentence in the summary (:333).

## Comments
- 26a: `OpenRingAt(TilePos, Vector2 at, bool held)` + `CommandsAt(TilePos)` for the tile ring, the Hero's ring, the
  held ring (right-click, long press) and Other…; `CloseRing()` ×3 (Favourites, Hub, New game: `Ring.Close` on a
  hidden ring does nothing, so the dropped `_promptRing ||` arm did nothing); `if (IsStepping()) FlushSteps();` ×6
  (one more in the AnimateMovement setter) → `FlushSteps()`, which already does nothing while not stepping (no
  `BeforeSend()` needed); CancelSpell folded into CancelAsk (the two views never ask at once); `OnItemVerb` gone,
  `OnRingChosen` always sets `_pick` (only `PickItem` reads it, cleared on every Snapshot: an entry without a pick now
  also clears a stale letter); `LevelView.TileAt` returns `TilePos?` (the Tip still keys on a `Vector2I` Variant).
- Proof 26a: build 0 errors, fast suites green, smoke 26, hub 69, pad 23, spells 20, favs 26, getpos 17, sheet 28,
  travel 13; door flaked on its pet check ("You swap places with your little dog").
- 26b: Core `PadDirection.Step8` + `AxisTilt` (0.38) and `TriggerPulls` (C/TriggerPulls.cs), test-first;
  `PadInput.Step4/Step8(Vector2)` and `PadInput.Pulled(this TriggerPulls, JoyAxis, float)`. PadStep: Favs and Spells
  (`>=`, a tie to Y) read `Step4(v).Dy`, Items, Menu and Sheet `Step4(v)`, Getpos and MapScreen `Step8(v)`.
  `TriggerPulls` in Main (Items' LT/RT) and TextPrompt; Main now follows the pulls for every joypad motion, not only
  while the Items view is open, so a pull is no longer dropped after a trigger was let go elsewhere (the fix the
  ticket names; still not while the Ring is open, which takes the pad's motion). `ToModal(e, key, pad?)` for the
  Settings, Main menu, Favourites and Hub key branches; `ListViewPadButton(b, view)` for the Items and Spells pad
  blocks. Their own `!Asking()` checks are gone: CycleView (via OpenViewTab) and OpenHub (via CanOpenHub) already
  refuse while the Core asks. RadialMenu's "letting go of RB while held picks" branch and its doc mentions deleted
  (only the mouse's right button and a long press open a held ring). `_stackTop` and the trigger state in the field
  block.
- Left: TextPrompt's stick steps on each axis's own motion events (edge detection per axis), not a dominant-axis
  step; HubView and MainMenuView call `PadDirection.Step4` directly (MainMenuView with `tieToY: false`). "Is anything
  open" lists: ticket 44. `OnRingChosen` now runs entries from Items, Spells, Favourites, Sheet and Here too: a
  rename (`RunEntry`?) is for 45. The Tip keys on a `Vector2I` Variant; `TileTip.Hover(TilePos?)` would drop a
  conversion.
- Proof 26b: core 218 → 225 (Step8 5, TriggerPulls 2), build 0 errors, fast suites green, smoke 26, hub 69, pad 23,
  spells 20, favs 26, text 33, settings 55, sheet 28, getpos 17 (smoke and favs flaked once while another session's
  Godot ran beside them, green alone).

