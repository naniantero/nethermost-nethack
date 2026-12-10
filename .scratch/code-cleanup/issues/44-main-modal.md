# 44 — Main: one answer to "what has the input"

Status: ready-for-agent
Category: split
Blocked by: 09, 26, 28
Risk: medium-high. The key order and the pad order disagree today (below): the one order has to reproduce every case a test or the developer relies on. Where they disagree and no test decides, stop and ask (ticket goes `ready-for-human` with the case).
Audit: main-bridge-core 2.14, 4.2, 4.4, 4.5, 4.10 (naming at the view seam)

## Sites
- S/Main.cs:715-985 `_UnhandledInput`: 271 lines, 28 branches, order = priority; four branches close a view and call `_UnhandledInput(e)` again (:836, 846, 894, 915).
- S/Main.cs:1086-1219 `PadButton` (134 lines, 12 blocks), :1256-1343 `PadStep` (88 lines, per frame).
- "Is anything open" by hand ×4: :989, 1079-1080, 1282-1283, 1655-1656.
- Orders: keys Settings > MainMenu > Favs > Hub > Items/Spells > Map > History > Sheet > Menu > Getpos > Here; pad Items > Spells > Hub > Favs > Menu > Sheet > Getpos > Map > Here.Other > Hints; Settings/MainMenu/History reach the pad only through :742-759.

## Change
1. `enum Modal { None, TextInput, Settings, MainMenu, Favourites, Hub, ItemsAsk, SpellsAsk, Items, Spells, Map, History, Sheet, Menu, Getpos, HereOther, HereKeys, PromptRing, Ring, Hint, Death }` and `Modal Top()` in one priority order; write the order and each disagreement found under Comments first.
2. The four "anything open" lists use `Top()`.
3. `interface IModal { bool Key(InputEventKey); bool PadButton(JoyButton); void Stick(int dx, int dy); }` on the views; the names line up as a side effect (`HandleKey` → `Key` in SettingsView, MenuOverlay, MessageHistoryWindow; `MoveCursor`/`Step`/`Stick` → `Move`).
4. `_UnhandledInput` split by device (`OnKey`, `OnPadButton`, `OnPadMotion`, `OnMouse`, `OnTouch`), each switching on `Top()`; "close, then let the key go on" becomes a loop or a `handled` return, no recursion.

## Proof
Every live suite, one by one, then `-- all`; play five minutes with keys, pad and mouse: open and close every view from every other.

## Added from audit/hud-cross.md §2 (routing table per view there)
- Views that take input themselves: S/RadialMenu.cs:238-380 (own `_Input`, polls `PadInput` in `HandlePad`), S/HintView.cs:174-184. Under `IModal` both are routed by Main: `Ring.PadButton(JoyButton)` + `Ring.Stick(Vector2)`. S/TextPrompt.cs:130 (needed while its LineEdit has focus) and S/HudTip.cs:97 stay, written down as the exceptions.
- Who owns Start and B is split between Main and the views (2.13); the D-pad reaches views three ways, with repeat in lists and none in Hub, Main menu, Settings (2.11): `IModal` settles both; a held D-pad repeating where it didn't is a behaviour change → Comments, ask.
- Who hears a close: guarded event (S/SettingsView.cs:90-96, S/MainMenuView.cs:159-166, S/MessageHistoryWindow.cs:92-98), silent (most), unguarded event (S/GetposView.cs:105-110 fires `Moved(null)` on every `Close()`) → silent idempotent `Close()`; an event only for a close the player made.
