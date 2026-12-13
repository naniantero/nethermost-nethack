# 52 — Product decisions the audit turned up

Status: ready-for-human
Category: product
Audit: main-bridge-core 1a (RequestSave), 1e (hints), 3.2, 4.10; hud-views-a #1, #54, #72; hud-views-b §3 (TileTip, MessageLog, TextPrompt, shader colours)

Each changes what the player sees or what the game does, so the fixing agent leaves it until the developer answers. An answer turns the item into its own ticket.

1. **Newcomer hint texts describe the removed Hotbar and pack column.** C/NewcomerHints.cs:117, 124, 125, 141, 142, 157: "LB/RB step to the hotbar and inventory", "Rest on the hotbar", "pick a food item in the inventory (RB to it, A, Eat)", "pick Go down in the Command ring (A)", "Move with the left stick or the D-pad" (the D-pad no longer walks). Players read these through HintView.
   - 1a rewrite the strings to today's HUD (Here panel, Hub → Items) and move the copy beside HintView, keyed by hint id; 1b rewrite in place; 1c leave.
2. **TileTip sits at the pointer** (+16, +16) with its own popover and one Body label (S/TileTip.cs:23-33, 91-99); the design system says tips are `HudTip.Panel` placed by `HudTip.Place`, never on the thing. Verified: nothing records it as an exception; it comes from the 2026-12-07 tile-names spec, two days older than the tip rule.
   - 2a make it a HudTip like the rest; 2b keep it and write the exception into docs/design-system.md.
3. **Finished plans** (ticket 13): 3a delete the eight GDScript-era plans and mark the statuses; 3b keep everything, fix only the `Status:` lines.
4. **Near-equal values that could become one token** (each shifts a colour or alpha slightly): faded alphas 0.35 (CharacterSheetView `Faded`) and 0.28 (`EmptySlot`) vs `HudTheme.FadedAlpha` 0.4; AC colour (CharacterSheetView `AcColor`) vs LevelInfo's `AcIcon`/`AcText`; Favourites' cursor row in `CursorGold` (FavouritesView.ShowCursor) vs `HoverGold` in Items/Spells; hud_radial/hud_slot shader colours vs `BronzeBright`/`GoldAccent`; the message log's own outlined label (MessageLog `Style`, `LineOutline`/`LineShadow`) vs `Vitals.TextLabel`; the on-screen keyboard's hot key (TextPrompt `KeyFill`/`HotKeyFill`/`HotKeyGlow`) vs the cursor frame; the eight different "remembered" dimming values in the world shaders (world3d 4.7); the radial labels' outline (RadialMenu `LabelOutline` 0.02/0.015/0.01/0.92, size 4) vs `HudTheme.OverViewOutlineColor` (black 0.9).
   - 4a unify, shown first as before/after screenshots per item; 4b leave them, name them as they are (ticket 31 does that).
   - **Answered 2026-12-13: 4a**, all seven HUD items shown before/after and kept (`ArmorSteel` token; FadedAlpha, HoverGold, OverViewOutline/Color; shader colours from HudTheme; keyboard hot key as the cursor frame). The world's eight "remembered" dimming values are not done: they are different things (items, orbs, flames, corpses), a change to the world's look of its own, left for a ticket if wanted.
5. **`RequestSave` is never called**: no save when the app is paused or loses focus (S/Bridge/NetHackBridgeClient.cs:47; the Bridge saves only on window close).
   - 5a wire it to app pause/focus-out now; 5b leave until the mobile step; 5c delete the unused C# wrapper until then.
6. **Message log tints by substring** (S/MessageLog.cs:147-151): "white", "smith", "dismiss", "skill" count as combat. The Core already classifies the line (`MessageHistory.KindOf`, word-bounded, tested) and the history window has colours for the kinds; the log's two colours differ from the history's.
   - 6a `KindOf` + the history's colours; 6b `KindOf` + the log's own colours; 6c leave.
7. **The press punch on an Items prompt pick never plays** (S/ItemsView.cs:289-290 looks the glyph up at the wrong level).
   - 7a delete the dead lines (ticket 05 does this); 7b make it play.
8. **Typing `i` right after another command can lose the key** (ticket 51 #1).
   - 8a diagnose and fix now, before the cleanup; 8b after it.
9. **Keys' rules that differ between views** (audit/hud-cross.md 1.5, 1.8, 1.12):
   - Tab clamps in Favourites and the Main menu but wraps in Settings, the Here panel and Menus. 9a Tab wraps everywhere; 9b leave.
   - Space accepts everywhere except in the Items and Spells views. 9c Space accepts there too; 9d leave.
   - Opening Items puts the cursor on the first row; opening Spells keeps the last one. 9e both remember; 9f both start at the top; 9g leave.
