# HUD redesign in the BG3 direction

> Partly superseded (2026-12-09): the Hotbar and the inventory column give way to the Hub
> (ADR 0008, `.scratch/hud-hub/spec.md`).

Plan step 5 (README). The HUD moves toward Baldur's Gate 3's layout: a hotbar at the bottom, vitals
above it, an always-on inventory column, a minimap, a character sheet, and tooltips everywhere. We
take the layout and interaction model only, not BG3's art. The look is settled from rendered
variants before phase 2. Decided in a grilling session on 2026-12-08; ADR 0007 records the layout.

## Why
Today the HUD is a terminal copy. It has two lines of status text in the top-right, a fading
6-line log with no history, and the item grid only while a Menu is open. There is no quick access
for gamepad or touch. `getlin`, `#` commands and getpos have no UI, so naming, engraving, wishing,
`;` and `_` don't work.

## Goals / non-goals
- Goal: all inputs are equal (mouse+keyboard, gamepad, touch). Every hover has a held-cursor and a
  long-press equivalent.
- Goal: NetHack keyboard habits keep working unchanged (`i`, verb-then-item, digit counts).
- Non-goal: a hero portrait or party frames. Drag and drop is phase 8.
- Anti-goal: any rule change (ADR 0003). Every UI action becomes the Core's own key sequence or
  Menu pick.

## Screen layout
```
┌───────────────────────────────────────────────┬──────────┐
│ fading message log (as today)                 │ minimap  │
│                                               │ Dlvl gold│
│                                               │ turn  AC │
│                    3D view                    ├──────────┤
│                                               │ inventory│
│                                               │  column  │
│        [condition icons]                      │ (2-col   │
│   [HP ███████][Lvl 5 ▬▬ XP][Pw █████]         │  tiles)  │
│   [Common|Items|Spells] [F1][F2]…[F12]        │          │
└───────────────────────────────────────────────┴──────────┘
```
- The top-right status text (`status_panel.gd`) is removed. The HP bar over the hero's head stays.
  The Command ring stays.
- Narrow screens (Steam Deck, mobile): the inventory column collapses automatically and the
  minimap shrinks to an icon.

## Elements

### Vitals (bottom centre, above the hotbar)
- HP bar on the left, Pw bar on the right, a thin XP bar between them with the Lvl number.
- Above them, a row of condition icons (Hungry, Weak, Conf, Stun, Blind, Burdened, Stoned…), each
  with a tooltip saying what it means and how to fix it ("Weak: eat").
- Next to the minimap: Dlvl, gold, turn, AC.
- Colours and percents come from `status_update` (the Bridge sends them; see Bridge below).

### Hotbar (bottom centre)
- Three tabs:
  - Common: defaults are search, pray, kick, #force, #loot, #enhance, look, pick up, rest, travel.
    Editable.
  - Items: filled automatically from the usable items in inventory (potions, scrolls, wands,
    tools, food).
  - Spells: filled automatically from the spell list.
  - Any slot can be pinned.
- Keys F1–F12, so the digits stay NetHack's count prefix. Gamepad: Hotbar Chords, a held trigger
  and a face button: LT + A/B/X/Y = F1–F4, RT + A/B/X/Y = F5–F8, LT+RT + A/B/X/Y = F9–F12. A held
  trigger shows coloured A/B/X/Y badges on the slots it reaches, and its D-pad left/right turns the
  page (it does not walk). Core: `HotbarChord`. Touch: tap.
- A slot sends the Core's key sequence (for example `q` + item letter). Commands use `#` (see Text
  input) or a Meta mapping.
- Look (phase 4 variants, picked B): one bronze-framed bar under the vitals, the three tabs
  stacked inside its left end, square slots with the F-key, glyph, item letter, quantity and verb.
- Pins: a pinned slot keeps its F-key place; auto-fill fills the free slots in pack order around
  the pins. An item pin follows the item letter; while the letter is gone the slot shows faded.
- More than 12 entries: the tab pages (▴ ▾ and "1/2" at the bar's end, PgUp/PgDn); F1–F12 act on the page
  shown.
- Items auto-fills potions, scrolls, spellbooks, wands, tools, food, rings and amulets; a slot's
  action is the item's first ItemVerbs verb. Weapons and armour only by pinning.
- Editing: right-click a slot (gamepad Y, touch long press) opens a list: Pin / Unpin and, in
  Common, "Change to…" with the Command ring's "More…" commands. One command list for both.
- Pins and Common edits are saved in `user://hotbar.cfg`, pins per character name; Common is
  shared by all characters.
- Drag and drop (mouse and touch; the pad keeps the edit list): an inventory tile dropped on a slot
  pins it in Items (the bar switches there; weapons and armour too). A slot dropped on another
  slot moves its pin, and swaps with a pin already there (Common swaps Commands). A slot dropped off
  the bar unpins it (Common: empties it); dropped on the bar's frame, nothing changes. The drag
  copy is slot-sized with a gold border, the slot under it lights gold, and off the bar it shows a
  red "✕ Unpin" / "✕ Empty" tag. Slots and inventory tiles act on release, so a drag never uses
  them. The paper doll takes no drops: the sheet covers the inventory.

### Hotbar and the Command ring
- The ring is "what can I do here, now" (a Tile); the hotbar is "always at hand", tied to no
  place. Both stay.
- The Tile Tip gets a hint line: the first two entries of that Tile's ring (not More…/Travel),
  with the button for the last input used ("🖱 right", "Ⓐ", "hold").
- A far Tile with an object gets "Go and pick up" in its ring: travel, then `,` only if the next
  Snapshot has the Hero on that Tile (an interrupted travel picks up nothing).
- The inventory column keeps its context list (a ring would go off the screen's edge), in the
  ring's look.

### Inventory column (right edge, always visible)
- A 2-column grid of item tiles grouped by class with headings.
- Each tile shows:
  - the item letter
  - the quantity
  - a BUC-coloured border, only when BUC is known
  - a worn/wielded badge
- The Burdened state shows at the bottom.
- Tab collapses the column. `i` still opens the Core's own Menu (today's grid).
- Clicking a tile, pressing A on a gamepad, or tapping it opens a context list. The list has only
  the verbs that fit the item's class (wear, take off, quaff, read, zap, apply, eat, drop, throw…).
  A pick sends the key sequence.
- Hovering shows the full name.

### Message log
- The fading log stays as today.
- Ctrl-P (Cmd-P on a Mac) opens a history window: scrollable, lines coloured by type (combat,
  item, system). On a gamepad it's in the Command ring's "More…". The Core never gets Ctrl-P.
- History is kept in C# (`MessageHistory`) from the messages in each Snapshot; `getmsghistory`
  stays stubbed. The type comes from the text (`f - …` and "You see here" are items; hit, miss,
  bite, kill are combat).
- Look (phase 5 variants, picked B): a column down the left edge, newest line at the bottom, a
  colour marker per line, tabs All / Combat / Items / System. The fading log hides while it's open.

### Minimap (top-right)
- Shows the whole level (80×21): explored areas, hero, stairs, altars, fountains.
- Clicking it, or pointing at it and confirming, travels there using the getpos mechanism.
- A key opens it full screen (like BG3's M).
- Look (phase 6 variants, picked A + C): the whole level at the inventory column's width in a
  bronze frame, with Dlvl, turn, gold and AC in a row under it (replaces the LevelInfo box); the
  inventory column starts under it. Ctrl-M (or the pad's Back button) opens the same map large over
  a dimmed view, with a legend: plain M is a NetHack command and Cmd-M minimises on macOS.
- A click on either map is the same click as on the 3D view: in normal play the Core travels there,
  in getpos it picks the spot. Pointing at a map tile in getpos moves the cursor.
- Narrow screens (under `InventoryColumn.NARROW`, as for the column): the map hides and a 40×40
  map button sits left of the LevelInfo row; the frame shrinks and the inventory column moves up
  under it. Click, tap or the pad's A on the button opens the full map. The width alone decides;
  no manual toggle.
- The full map on the pad: opened by the pad (Back, or A on the map button) it has a gold-glow
  cursor (`PadFocus.DrawGlow`) on the minimap's focus cursor, else on the Hero; opened by mouse or
  key, the first D-pad or stick press puts it on the Hero. D-pad or stick move it, A travels there
  (closing the map), B or Back closes; LB/RB do nothing while it is open. A cursor at rest shows the
  tile's tip, as on the minimap's pad focus. In getpos the pad moves
  getpos's own cursor on the map instead.
- Open: the Steam Deck (1280 wide) is above the 1100 limit, so it shows the full layout.

### Character sheet
- A paper doll with these slots: weapon, off-hand/shield, alt weapon, quiver, helmet, cloak, body
  armour, shirt, gloves, boots, amulet, left ring, right ring, blindfold/lenses. Empty slots show
  faded. Filled from the worn/wielded flags in `invent`.
- A click, tap or pad A on a filled slot opens the item's Context list beside it; a pick closes
  the sheet and sends the keys. On the pad the D-pad moves a gold-framed cursor over the slots
  (starting on the weapon), B closes the list, then the sheet.
- Stats: Str..Cha, AC, Lvl, XP, alignment, hunger, conditions.
- The Ctrl-X attributes text: role, race, deity and luck hints. It already arrives as Menu text.
- Look (phase 7 variants, picked A): a centred bronze box over a dimmed view. The doll is a 3-wide
  grid shaped like a body (eyewear, helmet, amulet / cloak, body armour, shirt / rings and gloves /
  boots) with the weapons row (weapon, off-hand, alt weapon, quiver) under it; Str..Cha boxes, the
  info line and the attributes text on the right.
- Ctrl-X opens it (gamepad in phase 8). Main answers the Core's Ctrl-X window at once, so the Core
  does not wait while the sheet is open; a newer Snapshot refreshes the doll and stats. Esc, Ctrl-X
  or pad B closes; any other key closes it and goes on.

### Tooltips
- On map tiles (today's), items (full name, BUC, enchantment if known, the verbs), hotbar slots and
  condition icons.
- Mouse uses hover, gamepad holds the cursor still, touch uses long-press.
- Newcomer hints (a NetHack tutorial layer) are on by default and can be turned off.

### Text input and `#` commands
- `getlin` gets a text field, with an on-screen keyboard for gamepad and touch. This enables
  naming, engraving, wishing and #-typed text.
- `get_ext_cmd` gets a `#` command list with autocomplete. Names that start with the typed text
  come first, then names that contain it. Tab completes to what the names starting with the text
  share. Enter runs the highlighted command.
- Look (phase 5 variants, picked A): a centred bronze box over a dimmed view, with the question
  (or "Extended command"), the field and the matching commands with their descriptions.
- The Bridge publishes `text_input` (kind, prompt, and for `#` the Core's command list) and waits
  for `send_text` or ESC. No fork change: `extcmds_match()` turns the name into the Core's index.
- Pad keyboard (decided 2026-12-09): an on-screen keyboard in the same box, between the field and
  the `#` list, shown at the first pad input in the prompt (that input, a button, stick or trigger, only shows it; B and Start
  act too). QWERTY with a digit row, a `#+=` sign page, and wide bottom keys ⇧ Aa / #+= / space /
  ⌫ / OK (Run for `#`), each over two columns. D-pad or left stick move the gold-glow key (wrapping),
  A types, X deletes, Y spaces, LT shifts the next letter, Start answers, B cancels. For `#`, LB/RB
  move the list's highlight and RT completes. Core model: `PadKeyboard`. Touch gets the OS keyboard
  from the field.

### getpos
- A cursor mode on the map, moved by mouse hover, the gamepad stick or the keys.
- An info line shows what's under the cursor, with confirm and cancel buttons.
- It serves `;`, `_`, jump, spell targets and minimap travel.
- Look (phase 6 variants, picked A): a bronze frame on the tile under the cursor, and a bottom-centre
  info line with "Travel here / Select" and "Cancel" buttons.
- No fork change: getpos reads keys through `readchar_poskey()`, which sets
  `program_state.input_state = getposInp`; the cursor is in `gg.getposx/y`. The Bridge publishes
  `getpos {x, y}` while the Core waits there. The UI keeps its own cursor and confirms with a click
  on that tile (getpos picks a clicked spot), cancels with ESC.

### Gamepad focus
- RB steps focus forward, LB back, round the ring: map → hotbar → inventory → minimap. An area not
  shown (collapsed or empty inventory) is skipped. B goes back to the map (closing an open list
  first). Core model: `HudFocus`; Godot: `PadFocus`.
- The D-pad moves within the focused area: hotbar slot (left/right, past F12 or F1 onto the next or
  previous page) and tab (up/down), an inventory tile in its grid, a cursor on the minimap. The left
  stick still walks.
- A acts on what is focused: map opens the Command ring, hotbar uses the slot, inventory opens the
  Context list (then the D-pad and A pick in it), minimap travels to the cursor. Y edits a hotbar
  slot.
- Look (phase 8 variants, picked B): a gold glow frame on the focused thing and the whole area
  faintly lit. Nothing is drawn while the map has the focus.
- RB no longer opens the Command ring while held; A opens it. The Character sheet is on the pad
  through the Command ring's More… › Info › Attributes (Ctrl-X).

## Bridge
- `invent` is sent in every Snapshot. Per item:
  - letter, object class, glyph (ch, colour, index), quantity
  - BUC, only if known
  - worn/wielded slot
  - the full name
- Spells are sent: letter, name, level, school, Pw cost, fail %, retention.
- `status_update` colour, percent and change arguments are kept, not dropped. Conditions are sent
  as a list or bitmask.
- getpos publishes a prompt state. `getlin` and `get_ext_cmd` wait for an answer from the UI.

## Phases (each one playable on its own)
1. Bridge: `invent`, spells, status colours and percents.
2. Vitals and condition icons, status text removed. The look is settled from rendered variants
   first.
3. Inventory column, item context list, tooltips.
4. Hotbar: tabs, F-keys, auto-fill, pins; then the Tip hint line and "Go and pick up".
5. Message history, text input, `#` commands.
6. Minimap and getpos.
7. Character sheet and paper doll.
8. Gamepad focus cycling, newcomer hints, drag and drop.

## Decisions (grilling Q-codes)
1a (no portrait) · 2c · 3 yes · 4 yes · 6a · 7a · 8a · 9b · 10a · 11a · 12b · 13a · 14a · 15a ·
16a · 17 yes · 18a · 19a · 20 yes · 21a · 22 order · 23 yes
Hotbar grilling (phase 4): ring and hotbar both stay · floor objects get the hint · hint line, not a
hover strip · inventory keeps its list · "Go and pick up" with guard · look B · pins by letter ·
pages over 12 · `user://hotbar.cfg` · Items classes as above.
Phase 5: history look B · text input look A · Ctrl-P and Cmd-P open our window.
Phase 8: LB/RB cycle focus, no focus ring · D-pad inside the area · focus look B · sheet via More….
Hotbar Chords: LT, RT, LT+RT each reach four slots (A B X Y left to right) · badges while held ·
trigger + D-pad turns the page · the focused D-pad runs on past F12 / F1 onto the next page.
Phase 8 tooltips: a resting pad focus (0.5 s) shows the focused thing's own tip beside the frame.
Newcomer hints: one hint the first time (start, low HP, hostile monster, item underfoot, hunger,
stairs down, altar, fountain/sink, closed door) · look 1a: callout beside the Tile, banner at the
top centre when about no Tile · a Tile card follows its thing and goes once it is gone (door opened,
monster left) · words follow the last device · pad A on the map = Got it, X = No
more hints · `user://hints.cfg`; the Settings menu turns them back on.
Settings menu: Esc on the map (nothing else waiting for it) · pad Start (was NetHack's `i`) · ⚙ at
the right end of the minimap row · rows Newcomer hints On/Off, Show seen hints again · up/down,
Enter/A, Esc/B/Start close · see `2026-12-09-settings-menu-design.md`.
