# 16 — One helper to clear a container's children

Status: ready-for-agent
Category: dup
Risk: low. One site changes behaviour slightly: see MenuOverlay below.
Audit: hud-views-a #29; hud-views-b §2 (clear), §4 (MenuOverlay.cs:207)

## Sites
`foreach (var c in x.GetChildren()) { x.RemoveChild(c); c.QueueFree(); }` at S/ItemsView.cs:487-491, 511-515, 686-690; S/SpellsView.cs:393-397; S/FavouritesView.cs:257-261; S/ContextList.cs:39-43; S/CharacterSheetView.cs:427-434 (already a helper `Clear`); S/HudText.cs:131-135; S/TextPrompt.cs:239-243, 328-332; S/MessageHistoryWindow.cs:145-149; S/HerePanel.cs:84-88, 239-243, 278-282; S/Vitals.cs:538-542.

## Canonical
`CharacterSheetView.Clear`, moved to `HudTheme.Clear(Node)`. Removing before QueueFree is the house rule (S/HerePanel.cs:241 says why: layout must not measure the old rows).

## Change
Add `HudTheme.Clear(Node)`, use it at every site, delete `CharacterSheetView.Clear`.
S/MenuOverlay.cs:207-208 frees without removing, so `Section()` (:321) can count stale rows and add a `GroupGap` that isn't there. Using the helper fixes that: a behaviour change in the right direction (a grid menu opened right after another menu loses a stray gap). Say so in the commit message.

## Proof
`-- menu`, `-- hub`, `-- spells`, `-- favs`, `-- sheet`, `-- text`, `-- layout`; `grep -rn 'QueueFree' game/Scripts | grep -B2 RemoveChild` leaves only the helper.
