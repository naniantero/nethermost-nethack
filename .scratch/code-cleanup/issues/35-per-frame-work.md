# 35 — Work done every frame or every Snapshot that could wait for a change

Status: resolved
Category: pattern (read `.agents/skills/performance-optimization/SKILL.md` first)
Risk: low-medium. The costs were read from code, not profiled: measure before and after (Godot's monitors, or a frame-time print in a debug build) and drop any step that shows no gain.
Audit: hud-views-a #62; hud-views-b §4 (per-frame work, Vitals rebuild); world3d 4.4, 4.5, 4.11, 4.13

## Canonical
`_Process` is switched off when idle: S/MessageLog.cs:104, 189; S/TileTip.cs:32.

## Sites and change
- S/HintView.cs:186-190: `Place()` every frame while a card shows, allocating the arrow's `Vector2[]` (:223) → place on Show, resize and target move; `SetProcess(false)` when closed.
- S/GetposView.cs:159-173: `QueueRedraw` every frame, two arrays and a closure per draw, also while hidden → `SetProcess` from Open/Close; reuse the arrays.
- S/PadInput.cs:13-17: `Input.GetConnectedJoypads()` allocates per call (S/Main.cs:1265-1284 polls each frame) → cache on `Input.JoyConnectionChanged`.
- S/Vitals.cs:538-544: every status icon tile rebuilt on every Snapshot (new TipPanel, ShaderMaterial, Resized closure; the deadly pulse tween restarts each turn) → rebuild when the list of names changes.
- Views rebuilt on every Snapshot while open: S/ItemsView.cs:174-179, S/SpellsView.cs:173-178, S/CharacterSheetView.cs:267-314 → skip when the pack/spells/slots equal the last ones (records compare by value). Second `Layout()` calls S/ItemsView.cs:190, 203; S/SpellsView.cs:196, 207 go.
- S/LevelView.cs `BuildBlocks` (:1554-1650) on every Snapshot incl. travel steps → skip when the known map and the Stone tiles' Seen/CanSee bits are unchanged; `System.Random` per tile (:1490, 1516) → a struct hash RNG with the same sequence, or leave if the debris would move.
- S/LevelView.cs:2273-2296 `HeroLightTarget` walks a grid ray to every torch per frame → cache per (hero tile, light).
- S/LevelView.cs:2105, S/CombatFx.cs:864, 870: `LoopMode` set on a shared `Animation` per play → once when the species loads (:2003).
- S/WindowFit.cs:41 `GD.Print` on every scale change → debug builds only.

## Proof
`-- level`, `-- layout`, `-- hints`, `-- getpos`, `-- pad`, `-- hub`, `-- spells`, `-- sheet`; before/after numbers under Comments.

## Comments

Measured with a throwaway suite (a booted game, headless; managed bytes from `GC.GetAllocatedBytesForCurrentThread`, times from a Stopwatch around N calls; Godot's TimeProcess monitor read nonsense headless and was not used). Removed before each commit.

- 35a: `PadInput` keeps the first pad's id and asks `Input.GetConnectedJoypads()` again only after `Input.JoyConnectionChanged` (the query allocated an Array on every stick/D-pad read). `PadInput.Stick`: 120 → 0 B per call; an idle frame: 408 → 288 B managed. `WindowFit`'s scale print: debug builds only.
  - Dropped, no gain to show: HintView's `Place` each frame (+40 B/frame, only while a card shows; the card follows the camera, so it must place each frame anyway); GetposView's TileFrame `QueueRedraw` while hidden (a call on a hidden node, ~0); `HeroLightTarget` (LevelView._Process 0.004 ms/call on the first level).
  - Not covered by a check: clearing the cached pad when one connects (headless has no pad to connect).
- 35b: Vitals keeps its status icon tiles while the list of status words is unchanged, and builds the row again only when it changes (it was rebuilt on every Snapshot). `Vitals.Apply` with three icons: 0.19 ms / 14 KB → 0.003 ms / 2 KB managed per Snapshot. Visible, as the ticket names: a deadly icon's pulse no longer restarts each turn, and a hovered icon's tip stays open across turns. The "Not Hungry" test went: the Core sends blanks for it (eat.c), stripped to "". Proof: build 0 errors, layout 77, smoke 26, mesh 205, level 160, parser 26, menu 29, ring 8.
- 35c: the open Items and Spells views build their rows again only when the pack/spell list changed (records compare by value); the open Character sheet keeps its tiles when `CharacterSheet.SameAs` (Core, tested) says it would show the same. The second `Layout()` after `Build` in Open/Ask went (Build lays out when Visible). Per Snapshot while open, managed: Items 4.7 ms / 253 KB → 0, Sheet 1.9 ms / 87 KB → 0.003 ms / 3 KB, Spells 3.5 KB → 0. Side effect: the Items info pane's verb cursor and its scroll no longer reset on a Snapshot that leaves the pack unchanged (e.g. a verb the Core refuses). Star toggles call Build themselves; Favourites changes stars only when the pack/spells change. Proof: core 240, build 0 errors, mesh 205, level 160, parser 26, menu 29, ring 8, hub 71, spells 20, sheet 31, favs 29, layout 77, smoke 26, pickup 8.
- 35d: dropped, no gain to show. `LevelView.Apply` costs 1.6 ms / 74 KB managed per Snapshot on the first level, of which `BuildBlocks` is 0.15 ms / 2.5 KB: a cache keyed on the known map, the Stone tiles' Known bits and the feature chars would save under a tenth of it. `System.Random` per tile stays (the ticket allows it). `LoopMode` set per play (LevelView.PlayAnim, CombatFx.PlayOnce): a property set when an animation starts, not per frame, and one animation name can be played both looped and once; left as is. Ticket resolved.
