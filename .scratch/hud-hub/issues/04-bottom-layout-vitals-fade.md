# Bottom layout: Here panel centred, vitals fade

Status: resolved
Blocked by: 03
Spec: `.scratch/hud-hub/spec.md` (Screen layout afterwards, Vitals)

Here panel centred at the bottom where the Hotbar was, vitals right above it, ★ button beside it.
One layout at every width: remove the Here strip and docked modes (`HerePanel.SetStrip`,
`Main.ShowVitals` hiding, commit fdd946f's behaviour). Vitals fade after HP and Pw are full with no
status icon, and come back on any change.

Update `docs/design-system.md` (Layout rules: bottom row, vitals, Here panel) and the layout suite.
Screenshots at 1024×640, 1280×800, 1600×900.

Afterwards (developer, 2026-12-10): the vitals fade was taken out (they always show); ★ moved under ≡
(top left), the minimap to the bottom left, the Hub button and the messages to the top right.
