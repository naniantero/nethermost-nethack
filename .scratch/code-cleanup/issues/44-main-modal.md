# 44 — Main: one answer to "what has the input"

Status: claimed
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

## Comments

Sites re-found at 8645ad9 (Main.cs is 1621 lines now): `_UnhandledInput` :643-898 (recursion at :749, 759, 807, 828),
`PadButton` :1020-1130, `PadStep` :1158-1243; the four "anything open" lists are `RefreshTip` :924, `OfferHint` :1002-1003,
`PadStep`'s `onMap` :1184-1185, `CanOpenHub` :1522-1523.

**The order** (one list, `Modal`'s declaration order): TextInput > Settings > MainMenu > Favourites > Hub > ItemsAsk >
Items > SpellsAsk > Spells > Map > Sheet > History > Menu > Getpos > HereKeys > HereOther > PromptRing > Ring > Hint > Death.
It is the key chain's order (the keys reach every view; the pad skips History, and Settings/MainMenu reach the pad
through the same branch as their keys). Two changes against the ticket's draft: Sheet ranks over History (the key chain
gives the Sheet a key first: with History opened over the Sheet by Ctrl-P, Esc closes the Sheet underneath), and the
asking Items/Spells sit beside their browsing selves (one view, one or the other). Ring and PromptRing take their input
in `RadialMenu._Input` before Main, so their place only matters to the lists.

**Which can be open together** (read from the open/close paths): Settings/MainMenu (HideForSettings), Hub/Favourites/the
Hub views (OpenHub closes them, OpenFavourites and OpenView refuse or close), Items/Spells/Sheet/Map (CloseViews, one
view at a time), the Sheet's verbs (it closes before Run) are exclusive. Open together: Getpos + Map (pad Back from
getpos, designed); Map over Menu or Sheet (Ctrl-M is a global key above both: `ToggleMap` closes neither); History over
anything below the Items/Spells views (Ctrl-P is global there); HereKeys/HereOther under the Core's questions; Hint under
everything.

**Where the pad order disagrees with the keys** (pad today: Items > Spells > Hub > Favs > Menu > Sheet > Getpos > Map >
HereOther > Hints):
- Hub vs Favourites vs Items/Spells: never open together; no case.
- Getpos + Map: keys go to the map (arrows move its own cursor, Enter travels = a click that getpos takes, Esc closes
  the map); the pad goes to getpos (stick steps getpos's cursor, which the map shows; A confirms; B cancels getpos).
  Designed ("Back shows the full map, its cursor getpos's"). Kept as is: one order (Map over Getpos), and the map's pad
  handler says in a line that while getpos waits, the pad is getpos's.
- Map over Menu (Ctrl-M with a Menu up), Map over Sheet (Ctrl-M with the Sheet open): keys go to the map first, the pad
  to the Menu / the Sheet first. Reachable by keyboard only, then a pad; no test pins either. Kept as is (each pad
  handler of the Map checks the Menu/Sheet under it), noted for 51 as a hazard: Ctrl-M should probably not open the map
  over a Core question or over another view.
- Sheet vs Menu: keys Sheet first, pad Menu first; never open together (the Sheet closes before its verb runs).
Nothing here needs the developer: every case keeps today's routing.
