# 06 — Public members used only in their own file become private

Status: resolved
Category: dead
Risk: low (compiler)
Audit: hud-views-a #10, #13; hud-views-b §1 ("make private" bullets); main-bridge-core 1c (last bullet); world3d 1.8

## Sites
- ItemsView `ClassWidth` (:23), `BucWidth` (:27), `IconSize` (:30); SpellsView `InfoWidth`, `RowHeight`, `LevelWidth`, `SchoolWidth`, `FailWidth` (:22-26); FavouritesView `Width` (:19); HubView `RoseRadius` (:18), `ChoiceSize` (:20); ItemTile `CornerCol` (:19), `KeycapName` (:16-17, fix its pack-column comment); ItemText `BadgeIcons` (:27), `BadgeIcon` (:39); CharacterSheetView `CloseVerbs` (:180), `OpenSlotVerbs` (:163).
- RadialMenu `INNER/OUTER/GAP/DWELL/STILL` (:31-35), `CommandIcons` (:42); MessageLog `HOLD`/`FADE` (:17-18); TileTip `DELAY`, `OFFSET`; HeroHpBar `Fill`, `GREEN/YELLOW/RED`, `WIDTH/HEIGHT/GAP`, `HpColor`; PadInput `DeadZone`, `Device`, `Dpad`; Minimap palette statics (:16-26), `TileAtLocal` (:63); MessageHistoryWindow `WIDTH` (:16); HudButton `CursorFrame` (:287, and fix docs/design-system.md:101 which names `CursorFrame(x, y)`); KeyCursor `Set` (:22).
- LevelView `Corpses` (:1030), `FeatureBlock` (:1700), `EaseFog` (:2245, inline: it is `Mathf.SmoothStep(0, 1, t)` used once).
- Core, `public` → `internal`/`private` when no test names it: `SkillAdvance.Confident/MoreLeft/Raised/NothingToPick`, `MessageHistory.DefaultCapacity`, `LightLayout.TorchPeriodX/Y`, `HereActions.Max`, `MapConstants.IsGround`.
- `ItemText.BadgeIcons`, `ViewTabs.Names`: `static readonly Dictionary` → expose nothing, or `IReadOnlyDictionary`.

- Added after ticket 03 (its aliases were these members' only outside users): CombatFx `EventStagger`, `LungeTime`,
  `Flash`, `Knock`, `Lunge`, `Fall`, `Blood`, `Dust`; DashTrail `HalfWidth`; ItemMesh `Potion`, `Gem`, `Wand`, `Tool`,
  `Spellbook`, `Ball` (reached only through `Build`). `DeathStage.DEATH_*`: leave to ticket 23's rename. Re-grep each.

## Change
For each: `grep -rnw NAME game dotnet` shows hits only in the declaring file → `private` (a const read by a test or the design doc by name stays public). Tests-only members (hud-views-a #12, world3d 1.9) stay public: they are the tests' probes.

## Proof
Game build, Core tests, fast suites.

## Comments
- Every listed member flipped to `private` (no `InternalsVisibleTo`, no test names them, so not `internal`); both builds prove no
  outside user. `HubView.RoseRadius` stays public: design-system.md:131 names it. `Minimap.CursorColor` stays public (GetposView; ticket 31).
- Made dead by the flip and deleted: `PadInput.DeadZone`. `KeyCursor.Set` folded into the constructor; `LevelView.Corpses` → `_corpses` field.
- design-system.md:100 no longer names `CursorFrame`.
- Left: private SCREAMING_CASE consts (HeroHpBar, RadialMenu, MessageLog, TileTip, MessageHistoryWindow) → ticket 50's rename;
  the `"Keycap"` node name is typed in ItemTile and 4× in HudButton → ticket 17/19; HeroHpBar aliases → noted in ticket 04.
