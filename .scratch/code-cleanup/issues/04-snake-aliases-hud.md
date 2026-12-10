# 04 — Delete the snake_case aliases in the older HUD nodes

Status: resolved
Category: dead
Blocked by: 12 (T/_restyle_shot.gd reads `MenuOverlay._rows`; its fate is decided there)
Risk: low
Audit: hud-views-b §1 (MenuOverlay … Vitals bullets); tests-hygiene D7

## Sites
```sh
cd /Users/janimatkala/dev/nethack/game/Scripts
grep -nE '^\s*public [^=(;]*(\b[a-z]|\b_[a-z])[a-z0-9]*(_[a-z0-9]+)* *(\(|=>|\{)' MenuOverlay.cs RadialMenu.cs MessageLog.cs TileTip.cs HeroHpBar.cs LevelInfo.cs Vitals.cs
```
2026-12-10: MenuOverlay :33-35 `pick_none/one/any`, :239 `apply`, :414 `is_open`, :417-418 `IsGrid`/`is_grid`, :421-422
`Columns`/`columns`, :433 `lines`, :519 `handle_key`, :551 `move_cursor`, :706 `press_cursor`, :709 `confirm`, :712 `cancel`;
RadialMenu :137, :160-161 `open` (drops its `numbers` argument), :171, :182, :184-185 `Hovered`/`hovered`, :225;
MessageLog :20, :122, :138, :141; TileTip :60, :70, :76; HeroHpBar :20, :52, :53, :62, :72; LevelInfo :113, :119;
Vitals :381-392 (`KindColorsDict` feeds only `kind_color`), :409, :485, :602-620, :625/636.

(The grep matches `_name` members too: ticket 03's grep missed `CombatFx._meshes`.)

## Change
- Delete the aliases. Keep the PascalCase member when anything uses it (`Vitals.HpText`: T/SmokeTest; `RadialMenu.Labels()`,
  `EntryPoint()`: tests). `IsGrid`, `Columns`, `Hovered`, `Level`, `XpFraction`, `Icons`: delete only if the PascalCase one has no user either.
- Public `_underscore` properties: S/MenuOverlay.cs:41-42 `_how`, `_items` → private fields. `_selected`, `_cursor` (:43, :45)
  are read by T/MenuKeysTest: replace with `CursorLine()` and `IsMarked(int)` queries "for tests" and update the test.
  S/RadialMenu.cs:71 `_center`, S/TileTip.cs `_panel` → private.

- After ticket 06: HeroHpBar's `Fill` and `HpColor` are private; the aliases `fill`/`hp_color` still expose them. Delete them, then `Fill` becomes a `_fill` field.

## Proof
Game build; `-- menu` 16, `-- ring` 8; `-- smoke`, `-- door`.

## Comments
- Deleted every snake_case alias in MenuOverlay, RadialMenu, MessageLog, TileTip, HeroHpBar, LevelInfo, Vitals, plus
  `Vitals.KindColorsDict` and the five static aliases above it.
- PascalCase members left without a user, deleted too: `MenuOverlay.IsGrid/Columns/Lines` (and `LineText`, used only by
  `Lines`), `RadialMenu.Hovered`, `MessageLog.PromptText`, `TileTip.Shown`, `Vitals.Level/XpFraction/Icons`. Kept:
  `LevelInfo.Values` (SmokeTest), `Vitals.HpText`, `RadialMenu.Labels/EntryPoint`, `MessageLog.Lines` (tests).
- `MenuOverlay._how/_items/_rows/_selected/_cursor`, `RadialMenu._center`, `TileTip._panel` are private fields; MenuKeysTest
  reads `CursorLine()` / `IsMarked(int)` ("for tests"). HeroHpBar's `Fill` property is the `_fill` field.
- MenuOverlay.cs and RadialMenu.cs also hold the iOS session's uncommitted `HudButton.KeysShown` hunks: only this ticket's
  hunks are committed; the committed tree was built on its own (0 errors).
- `-- menu` 16, `-- ring` 8, `-- smoke` 24, `-- door` 10, `-- hub` 69: green.
