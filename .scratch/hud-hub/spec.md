# HUD Hub (Skyrim-style)

Status: ready-for-agent

The Hotbar and the inventory column go. A Hub of four full-screen views takes their place, plus
Favourites for quick access. Decided with the developer in a grilling session on 2026-12-09.
Why: ADR 0008. Previous layout: ADR 0007 and `docs/superpowers/specs/2026-12-08-hud-bg3-design.md`.

## Goals / non-goals
- Goal: the 3D view is clear while the player is just moving and fighting. HUD panels show only
  what the moment needs (PRODUCT.md principle 1).
- Goal: newcomers find everything from one input; veterans keep every NetHack key and item letter
  (principle 2).
- Goal: pad, touch, mouse and keys reach every view and row, without hover (principle 3).
- Non-goal: a one-press quick-use bar. Turn-based: an extra press costs no game time.
- Anti-goal: any rule change (ADR 0003). Opening the Hub or a view sends nothing to the Core;
  verbs send the Core's own keys and Menu picks, as the Context list does today.

## Screen layout afterwards
```
┌──────────────────────────────────────────────────────┐
│ ≡  fading message log                 [minimap]  [▣] │  ▣ = Hub button
│                                       Dlvl gold AC T │
│                                                      │
│                       3D view                        │
│                                                      │
│                [status] [HP ███◆███ Pw]              │  vitals: fade when full
│              [★]  [ Here: Fountain     ]             │  ★ = Favourites
│                   [ Quaff · Other…     ]             │
└──────────────────────────────────────────────────────┘
```
- Right edge: only the minimap and LevelInfo. The Hub button takes the pack button's place, shown
  at every width.
- Bottom centre: the Here panel where the Hotbar was, with the vitals right above it. Strip and
  docked modes go; there is one layout at every width. With nothing on the Hero's Tile the Here
  panel hides and the vitals drop to the bottom row.
- The Favourites star button sits `PanelGap` left of the Here panel (or of the vitals when the
  panel hides), bottom-aligned.

## The Hub
- Opens with pad Start, key Tab, or a click/tap on the Hub button. Not while a Core Menu, getpos,
  a text prompt or the Settings menu is open.
- A compass over the dimmed 3D world: ← Items, → Spells, ↑ Character, ↓ Map. Each direction is a
  large framed choice with an icon and its name.
- Pick a view with the stick or D-pad then A, the arrow keys then Enter, or a click/tap. A plain
  direction press only moves the highlight; it does not open the view.
- Esc, B or Tab closes the Hub back to the game.
- Opening the Hub costs no turn and sends nothing to the Core.

## Views (shared)
- Full screen over the dimmed 3D world (the world keeps drawing, dimmed, not paused visually).
- A title bar names the four views as tabs, the open one selected (`Row`, `SetSelected`). LB/RB,
  Tab/Shift-Tab or a click/tap on a tab moves to the next view without going back to the Hub.
  Order is the compass clockwise: Items → Character → Spells → Map.
- Esc / B closes the view back to the game, not to the Hub.
- A verb that sends a Command (Quaff, Cast, Travel…) closes the view first, so the player sees
  what happens.

### ← Items (step 2)
SkyUI's layout, not vanilla Skyrim's.
- Left: item classes as a column of tabs (All, then only the classes the Hero carries: Weapons,
  Armour, Rings, Amulets, Tools, Food, Potions, Scrolls, Spellbooks, Wands, Gems, Other). Pad: LT/RT
  steps the class (LB/RB is taken by the views). Keys: `[` and `]`.
- Middle: items as rows with columns: letter (keycap), glyph, name, BUC, worn/wielded mark.
  Count is part of the name ("3 Daggers"), as in the pick-up menu; the BUC word goes, the BUC column
  shows it (developer's choice, 2026-12-10). The D-pad or stick
  moves the row cursor; the mouse wheel and a touch drag scroll.
- Right: the selected row's info (full name, weight if the Core says it, what it's worn as) and its
  verbs, the Context list as it is today (wear, quaff, drop…). A pick sends the Core's key and
  answers the Core's question with the item's letter.
- Typing a letter selects that item's row (veterans keep their letters). Enter / A on a row moves
  focus to its verbs.
- Star toggle on the selected row (pad Y, key `*`, a star button in the info pane): see
  Favourites.
- Data: the structured inventory the Bridge already sends (`Snapshot` inventory, `ItemQuestion`).

#### Prompt mode (step 2)
When the Core asks for one pack item ("What do you want to quaff? [fgh or ?*]"), the Items view
opens on its own, in prompt mode. This replaces the pack column's question mode and reuses
`ItemQuestion` / `ItemMenuPick`.
- Its title is the Core's question. The offered items are lit and listed first; the rest are
  dimmed but still pickable, as NetHack's `*` allows.
- Extra answers (`-` bare hands, `$` gold…) are rows at the top, with their keycaps.
- Picking a row answers the Core with that letter at once; there's no verbs pane in prompt mode.
- Typing the letter answers directly, as in NetHack.
- Esc / B cancels: Esc to the Core, and the view closes.
- LB/RB and the other views are off while the Core waits.
- Questions that the Core asks with a Menu (multi-drop `D`, pick-up) stay Core Menus, as today.

### → Spells (step 3)
- Same row layout: letter (keycap), name, level, school, failure %. The info pane on the right has
  the spell's description, if the Core gives one, and one Primary: Cast. Cast sends `Z` and picks
  the spell in the Core's Menu; a direction prompt follows as usual.
  The Core gives no description: the pane shows level, school, Pw cost, failure % and retention.
  Enter / A on a row casts at once (one verb, nothing to move into).
- Typing a letter selects that spell's row.
- Star toggle, as in Items (step 4, with Favourites).
- Prompt mode: the Core's own `Z` Menu opens the view (Answered question 4); a pick or a typed
  letter answers, Esc / B cancels, no view tabs.
- Data: the spell list the Bridge already sends for the Hotbar's Spells tab.

### ↑ Character (step 2, reframe only)
`CharacterSheetView` reframed as a full-screen view: Paper doll, stats, the Core's attributes text.
Opening it sends Ctrl-X as today; the Ctrl-X key still opens it directly.

### ↓ Map (step 2, reframe only)
`MapScreen` reframed as a full-screen view. A travels to its cursor (and closes the view), as today.
Pad Back stops opening it (Back opens Settings); it is reached through the Hub (↓).

## Favourites (step 4)
- A short list of starred items and spells. Every learned spell is starred automatically; items
  are starred by hand (Items view). Unstarring an auto-starred spell sticks.
- Opens with one input: pad D-pad ↑ on the map, the ★ button, or the keys `~` and F1.
- A popover above the ★ button, not full screen: rows with the letter as a keycap, glyph or spell
  icon, and name; items first, then spells.
- Picking an item row opens its verbs (the Context list); picking a spell casts it. Typing the
  letter picks the row. Esc / B closes.
- A star belongs to the item at that letter. When the letter empties or comes to hold a different
  kind of item, the star goes. Stars are saved per game, beside the save file.
- Empty list: one line saying how to star something ("Star items in the Items view: Y").

## Vitals (step 5)
- The HP/Pw bars, Lvl diamond and status icons fade out a few seconds after HP and Pw are both
  full with no status icon showing.
- They come back on any HP or Pw change or when a status icon appears, and stay while anything is
  short.
- Developer's choice: a slow drain is noticed later. Accepted.

## Removed (steps 2 and 4)
- Step 2: the Inventory column (and its collapsed pack Icon), Tab's collapse, the pack's question
  mode.
- Step 4: the Hotbar and its Common/Items/Spells tabs, Hotbar Chords (LT/RT + face buttons), Pins,
  F1–F12 slots, the Hotbar edit menu, drag and drop onto the Hotbar.
- Pad focus areas (`PadFocus`, `HudArea`): Hotbar and Inventory go in steps 2 and 4. Without them
  only Map and Minimap remain; the Map view covers the minimap's pad use, so `PadFocus` goes with
  the Hotbar in step 4. LB/RB and LT/RT on the map are then free, with no new binding here.
- On the map the D-pad stops moving the Hero in step 4 (D-pad ↑ opens Favourites); the left stick
  moves. ←, → and ↓ on the D-pad are free.
- GLOSSARY: Hotbar, Hotbar Chord, Pin, Inventory column and Gamepad focus are removed by the step
  that removes them. Hub, Hub view and Favourites are already in.
- `docs/design-system.md`: each step updates its sections (bottom row, Here panel, vitals, pack).

## Testing
Each step keeps the headless suites green (`game/Tests/TestRunner.cs`: layout, focus, smoke,
settings, getpos, dnd, minimap, hints) and replaces the checks of what it removes with checks of
what it adds:
- Hub: each input opens it; each direction opens its view; Esc/B/Tab closes; nothing is sent to the
  Core.
- Items view: rows match the inventory; a letter selects; a verb sends the Core's keys; prompt
  mode lights the offered letters, answers with a pick or a letter, cancels with Esc.
- Spells view: rows match the spell list; Cast sends `Z` and the pick.
- Favourites: star/unstar, auto-starred spells, star dropped when the letter changes kind.
- Vitals: fade when full, return on a change.
- Screenshots at 1280×800 and 1600×900 for each new view (hud-shot states).

## Answered questions (developer, 2026-12-09)
1. Favourites key. Unbound in our NetHack fork: `~`, `{`, `}`; F1–F12 free up in step 4. `` ` `` is
   taken (#knownclass), Q is quiver.
   - 1a `~`: free in NetHack, but a dead key on Nordic layouts (Option-¨ on a Finnish Mac).
   - 1b F1: one key on every layout, but Mac laptops need fn.
   - 1c both.
   Answer: 1c, `~` and F1.
2. Settings menu on the pad. Start opens Settings today (not inventory, as the grilling assumed);
   the Hub takes Start.
   - 2a Pad Back (View) opens Settings; the Map is reached through the Hub (↓). Answer: 2a.
   - 2b Back keeps the Map; Settings becomes a fifth entry in the Hub (centre).
   Esc on the map and the ≡ button keep opening Settings either way.
3. Items class step on keys: `[` / `]` (default) or Ctrl-Tab. `[` is NetHack's "show armour",
   but inside the view keys don't go to the Core. Answer: `[` / `]`.
4. Should the Core's own `Z` spell Menu open the Spells view in prompt mode, like getobj opens the
   Items view? Answer: yes, in step 3.
