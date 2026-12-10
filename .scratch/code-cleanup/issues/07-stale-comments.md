# 07 — Comments and doc lines that describe removed things

Status: resolved
Category: dead
Risk: none (comments and docs only; no code line changes)
Audit: hud-views-a #16-20; hud-views-b "Stale comments"; main-bridge-core 1e; world3d 1.13; hud-cross §4

## Sites
- The pack column and Hotbar are gone (ADR 0008; GLOSSARY.md:89 lists "pack column" under Avoid): S/ItemTile.cs:7-9; S/ContextList.cs:10; C/ItemQuestion.cs:8-9, 66-67; S/MenuOverlay.cs:38, 409; S/HudTheme.cs:57, 63, 80, 88, 93; S/HudText.cs:20; S/HudTip.cs:69; S/HudButton.cs:331; S/Minimap.cs:170; S/Main.cs:1618.
- "dim" where the view blurs: S/CharacterSheetView.cs:9, 69; S/ViewTabs.cs:70; S/MapScreen.cs:8; S/HudTheme.cs:100.
- S/HudTheme.cs:67 "game menu", :103 orphan trailing comment; S/LevelInfo.cs:7 "beside the Menu button".
- Two `<summary>` on one member: S/SpellsView.cs:234 (belongs to `RowStarred` :240); S/FavouritesView.cs:134 (belongs to `RowKeys` :140); S/HudButton.cs:776-777 (first belongs to `Box` :780).
- S/HintView.cs:173; S/GetposView.cs:8, 147 ("bronze": it draws `CursorGold`); S/Vitals.cs:12; S/HudText.cs:8, 24.
- S/Main.cs:15, :60, :124-125; S/MainMenuView.cs:180 `HideForSettings` summary.
- World: S/NetHackPalette.cs:6 "LevelView.PALETTE"; S/LevelView.cs:104-123 shader comments naming `COLD_FILL`, `SURF_*`, `WALL_H`; S/FogMask.cs:8 "F_CANSEE…"; S/EnvMesh.cs:15 floor size; S/EnvMesh.cs:320-324 the altar's doc sits on the alias `Feature()`: move it to `Altar()` (:345).
- Bridge: bridge/nhbridge.h:1-3 threading rule (reword: "Core thread only unless a function says otherwise"; mark the five game-thread-safe functions); gdext/src/nethack_bridge.h:22-24 and host/nh_host.c:240 "NETHACKOPTIONS" (the app uses nethackrc).
- docs/design-system.md: every identifier listed in audit/hud-cross.md §4.
- S/PadInput.cs:6: the one class without a `<summary>`.

## Change
Reword in the GLOSSARY's terms; say what the code does now. `git diff` must show comment and Markdown lines only.

## Proof
Game build; `git diff --stat` touches no code token (`git diff | grep '^[+-]' | grep -v '^[+-]\s*\(//\|\*\|///\)'` shows only doc files).

## Added from audit/hud-cross.md §4 (docs/design-system.md)
:34 "the dragged item" and :56 "the drag ghost's '✕ Unpin'" (no drag exists); :56 "One font" (three faces: `SerifFont`, `DisplayFont`, `KeyFont`); :73 Hub views listed under the Dialog frame (they use `ApplyViewFrame`; same stale list at S/HudTheme.cs:162); :74 the Bare row has four cells in a three-column table and lacks the Main menu; :91, :111 "Resume" as a Primary; :93 "page arrows", :53 "page numbers"; :95, :114 `Icon` as a `ButtonKind` (it is the factory `HudButton.Icon`); :135 `SetSelected`'s "bar" → "mark"; :18 `PopoverPad` users (also S/HudTheme.cs:58); :99 `RowHoverFill` is a private field of HudButton, not a HudTheme token.

## Comments

Commit: see `git log --grep 'cleanup 07'`.

- Skipped, already right: S/HudTip.cs:69 (ticket 05 rewrote it); S/Main.cs:124-125 (already "every Snapshot carries both");
  gdext/src/nethack_bridge.h:22-24 (already says nethackrc); host/nh_host.c:240 is true (the host sets NETHACKOPTIONS to an
  option string, nh_host.c:300). design-system.md:34 "the dragged item" was already gone. 4.11 / 3.3 (`HudTip.Place` and
  TileTip's pointer placement) is a product decision, left for ticket 52.
- nethack_bridge.cpp:575 now says role/race come from nethackrc (which NETHACKOPTIONS names in start_game).
- Found while there and fixed: Main.cs `SaveAndQuit` "game menu" → Main menu; `OpenHub` and GLOSSARY Hub "dimmed" → blurred;
  GLOSSARY Main menu: no ≡ button, New game added; HudTheme/design-system Slot rows (item tiles show picked, not BUC);
  Caption's users; PanelPad's users (LevelInfo has margin 0).
- Not touched (player-visible text, ticket 52): NewcomerHints strings naming the hotbar.
- Proof: the grep flags only lines whose sole change is a trailing `//` comment (HudTheme tokens, Minimap.WIDTH,
  MenuOverlay.TILE, `Layer = 6` ×2) and comments inside LevelView's shader source string; the rest is .md.
- Gate: Core 152, build 0 errors, mesh 209, level 160, menu 16, ring 8 (same as before). conventions-reviewer: no blockers;
  its five shoulds and most nits applied.
