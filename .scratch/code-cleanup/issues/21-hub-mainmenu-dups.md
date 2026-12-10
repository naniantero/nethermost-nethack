# 21 — Hub and Main menu: shared blur-in, choice wiring, stick step

Status: ready-for-agent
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
