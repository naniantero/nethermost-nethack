# 21 — Hub and Main menu: shared blur-in, choice wiring, stick step

Status: resolved
Category: dup
Risk: low
Audit: hud-views-a #37-39, #47, #55

## Sites and change
- Blur-in tween S/HubView.cs:237-239 = S/MainMenuView.cs:150-152, each with `OpenTime = 0.22f` (S/HubView.cs:25, S/MainMenuView.cs:33) and its own `(ShaderMaterial)backdrop.Material` cast → `HudTheme.FadeBlur(ColorRect blur, Tween t, float from)` and `HudTheme.BlurInTime`.
- Bare-choice pointer wiring S/HubView.cs:205-211 = S/MainMenuView.cs:108-114 → `HudButton.OnPoint(Button, Action highlight, Action pick)`.
- "Dominant stick axis, one step per push" S/HubView.cs:268-275 = S/MainMenuView.cs:212-219 → the Core helper from ticket 26 (`PadDirection.Step4`); if 26 hasn't landed, add it here test-first.
- Outlined label by hand S/MainMenuView.cs:87-90 and S/HudButton.cs:313-314 → `HudText.Outline(Label)` (two overrides: `OverViewOutline`, `OverViewOutlineColor`).
- S/HubView.cs:36 eager `GD.Load<Shader>` → lazy, as S/HudTheme.cs:197-204 (falls out of ticket 19's `MakeCompassMaterial`).

## Proof
`-- hub`, `-- settings` (covers the Main menu); `HUB_SHOTS` of the Hub and Main menu before/after.

## Comments
- Done: `HudTheme.BlurInTime` (0.22) and `HudTheme.FadeBlur(blur, tween, from)`; the views keep the backdrop ColorRect
  and `OpenTime = HudTheme.BlurInTime`. `HudButton.OnPoint(b, point, pick)` at the Hub's and Main menu's choices.
  `HudText.Outline(Control)` at the Main menu's question, `HudButton.Bare` and Vitals' labels.
- `PadDirection.Step4(x, y, tieToY = true)` in the Core, test-first (PadDirectionTests; the old DirKey/dead-zone fact
  moved there from ItemVerbsAndPromptsTests). The Hub uses the default; the Main menu `tieToY: false` and only `Dy`
  (its exact 45° push stays no step). Fits Main's five sites for ticket 26 (Favs/Spells `>=`: `.Dy`; Items, Menu,
  Sheet: default); Getpos and MapScreen (0.38 per axis, diagonals) are not Step4.
- The lazy compass shader was already done in 19a (`HudTheme.MakeCompassMaterial`).
- Seen, not done: MessageLog's own `outline_size` 4 (text on a panel, not `OverViewOutline` by name): ticket 31's tokens.
- Proof: core 162 (+7 inline cases), build 0 errors, mesh 204, level 160, parser 26, menu 16, ring 8, hub 69,
  settings 55, pad 23, smoke 24.
