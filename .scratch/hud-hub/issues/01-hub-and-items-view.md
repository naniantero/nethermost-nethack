# Hub + Items view (with prompt mode); pack column removed

Status: resolved
Spec: `.scratch/hud-hub/spec.md` (The Hub, Views, Items, Prompt mode, Character, Map, Removed: step 2)
ADR: `docs/adr/0008-hud-hub-replaces-hotbar-and-pack.md`

Build the Hub (pad Start, Tab, top-right Hub button) with its four directions. Items is new; Character
and Map open the existing `CharacterSheetView` and `MapScreen`, reframed full screen over the dimmed
world; Spells shows "coming" until issue 02 (or is hidden: pick whichever keeps the compass readable).
LB/RB / Tab / Shift-Tab between views; Esc / B closes.

Items view as in the spec, including prompt mode for the Core's one-item questions (reuses
`ItemQuestion` / `ItemMenuPick`).

Remove: `InventoryColumn` (column, collapsed pack Icon, question mode), Tab's collapse, the
`HudArea.Inventory` focus area. The Hotbar stays until issue 03.

Pad Start moves from Settings to the Hub; pad Back moves from the Map to Settings (answer 2a).
Update GLOSSARY (remove Inventory column; Gamepad focus loses Inventory; Settings menu's pad
button), `docs/design-system.md` (pack, bottom row), and the tests listed in the spec.

Note: the `hud-design-system` handoff's item 3 (collapsed pack Icon "i") and the
`InventoryColumn.TipPanel` nit die here.

## Answer

Done 2026-12-09. Core: `ItemsList` (class tabs, rows, prompt-mode order), `HubNav` (compass, view order);
`HudArea.Inventory` gone. Godot: `HubView`, `ItemsView` (with prompt mode), `ViewTabs`, `ItemText`
(helpers from the column); `CharacterSheetView` and `MapScreen` full screen under the tabs; `InventoryColumn`
deleted. Pad Start → Hub, Back → Settings (in getpos Back still toggles the full map: getpos has no
Settings). `i` opens the Items view. Suite `hub` replaces `itemq`; `dnd` pins items with `Hotbar.PinItem`
until the Hotbar goes (issue 03). Spells shows greyed "(soon)" in the compass and tabs.

