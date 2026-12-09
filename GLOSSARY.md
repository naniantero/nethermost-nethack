# NetHack 3D

NetHack's unchanged rules, shown as a lit 3D dungeon on macOS, iOS and Android. The game decides everything; this project only shows it and turns touch, mouse and keys into NetHack commands.

## Language

### The game

**Core**:
The NetHack game itself (our pinned fork), the only authority on rules, map, monsters and items.
_Avoid_: engine, backend, server

**Hero**:
The player's character in the Core.
_Avoid_: player, avatar, character

**Level**:
One dungeon floor, 80×21 Tiles, as the Core describes it.
_Avoid_: map, floor, scene

**Tile**:
One cell of a Level.
_Avoid_: cell, square, grid point

**Glyph**:
What the Core says is shown on a Tile: a letter and colour such as a red `D`.
_Avoid_: symbol, char, sprite

**Light source**:
Anything the Core treats as giving light: a lamp, a lit room, a glowing monster. Light in the 3D view comes only from these, plus the Hero's faint light (reach 2), which shows the adjacent Tiles NetHack lets the Hero see in the dark.
_Avoid_: lamp, light (alone)

### What the Hero sees

**In view**:
A Tile the Hero sees right now.
_Avoid_: visible, lit

**Remembered**:
A Tile the Hero has seen before but is not in view now; shown dimly.
_Avoid_: explored, fogged, seen

**Dark**:
A Tile that is in the Hero's line of sight but not lit.
_Avoid_: shadowed

### Between the game and the view

**Bridge**:
The link that runs the Core inside the app and passes its state out and the player's commands in.
_Avoid_: plugin, wrapper, adapter

**Snapshot**:
An immutable copy of everything the Core shows at one moment: Glyphs, In view and Remembered Tiles, Light sources, the Hero's position, messages.
_Avoid_: frame, state, update

**Command**:
One NetHack input (a key such as `h` or `s`) that a tap, click or key turns into.
_Avoid_: action, input, move

**Event**:
A record in a Snapshot of something that happened in a fight the Hero could see (a hit, a miss, a kill, the Hero hit or killed); the view plays it, it never decides anything.
_Avoid_: combat log, hit message

**Menu**:
A list the Core asks the player to pick from or read (inventory, pick-up, item actions), shown over the 3D view; the pick goes back to the Core as a Command.
_Avoid_: dialog, popup, window

### Presentation

**Command ring**:
A ring of Commands round the cursor (right button) or finger (long press), for the Tile under it first and every other Command one ring further; picked by direction.
_Avoid_: radial menu (in docs), pie menu, action wheel

**Hub**:
The 4-way choice that one input opens over the dimmed 3D world: ← Items, → Spells, ↑ Character, ↓ Map; it leads to a Hub view and costs no turn.
_Avoid_: pause menu, inventory screen, wheel

**Hub view**:
One of the Hub's four full-screen pages (Items view, Spells view, Character sheet, full map), stepped through with LB/RB or Tab without going back to the Hub.
_Avoid_: tab, screen, panel

**Favourites**:
The short list of starred items and spells that opens with one input from the map; every learned spell is starred on its own, items by hand.
_Avoid_: quick slots, hotbar, pins

**Items view**:
The Hub view of the Hero's pack: class tabs on the left, the items as rows (letter, glyph, name, BUC, worn mark) in the middle, the selected item's info and Context list on the right; `i` opens it too. When the Core asks for one pack item it opens in prompt mode, the question as its title and the offered items lit.
_Avoid_: inventory panel, bag, backpack screen, pack column

**Gamepad focus**:
The HUD area the gamepad works in (map, Hotbar or minimap), stepped through with LB/RB; the D-pad moves inside it and A acts on what is focused.
_Avoid_: selection, cursor (that is getpos)

**Context list**:
The verbs that fit one inventory item (wear, quaff, drop…), beside its row in the Items view or opened from its filled Paper doll slot; a pick sends the Core's key and picks the item in the Menu it opens.
_Avoid_: action menu, item menu (that is the Core's Menu)

**Hotbar**:
The bar of 12 slots under the vitals, F1–F12, with the tabs Common (the player's Commands), Items (filled from the usable items) and Spells (filled from the spell list); a slot sends the Core's keys. Unlike the Command ring it is tied to no Tile.
_Avoid_: action bar, quickbar, skill bar

**Hotbar Chord**:
A held gamepad trigger and a face button using a Hotbar slot on the page shown: LT reaches F1–F4, RT F5–F8, both F9–F12, with A, B, X, Y left to right; trigger + D-pad turns the page.
_Avoid_: combo, shortcut

**Pad keyboard**:
The on-screen keyboard in the text prompt (getlin and the `#` list) that the gamepad types with; it shows at the first pad input there. Core model: `PadKeyboard`.
_Avoid_: virtual keyboard, OSK

**Pin**:
A Hotbar slot held for one item or spell letter, so auto-fill fills around it; it shows faded while the letter is gone.
_Avoid_: lock, favourite

**Character sheet**:
The window Ctrl-X opens: the Paper doll, the Hero's stats and the Core's attributes text. A fixed UI name; elsewhere say Hero.

**Paper doll**:
The Character sheet's slots for what the Hero wields and wears (weapon, off-hand, alt weapon, quiver, armour pieces, amulet, rings, eyewear), filled from the inventory's worn slots; empty slots show faded.
_Avoid_: equipment screen, loadout

**Card**:
A flat standing tile that shows a monster's Glyph, used until that monster has a 3D model.
_Avoid_: placeholder, billboard, sprite

**Corpse model**:
A dead monster's model lying darkened on its side where the Core shows its corpse, instead of the `%` Card; it goes when the corpse does.
_Avoid_: body, ragdoll

**Newcomer hint**:
A short one-time explainer the first time something happens (game start, a monster in view, low HP, stairs…), beside the Tile it is about or at the top centre; one about a Tile closes when the Hero stands on it. On by default; "No more hints" turns them off and says in a small modal that the Settings menu turns them back on.
_Avoid_: tutorial popup, hint card (a Card is a monster's tile)

**Here panel**:
The bottom-left panel naming what lies on the Hero's own Tile (its feature and objects, as `:` would show them by sight) over up to two quick actions (Go down, Pick up, Loot, Quaff…) and "Other…", which swaps them for the Tile's other commands and a Back button. It shows each action's key, or its pad button while a pad is connected: X does the first action, A shows the other commands, B goes back. Core model: `HereActions`.
_Avoid_: tile info, floor panel

**Settings menu**:
The game's own settings (not NetHack's `O` options), opened with Esc on the map, pad Back or the game menu button ≡ at the top left; first holds the Newcomer hints switch and "Show seen hints again".
_Avoid_: options, pause menu

**Background save**:
The save the app forces when it goes to the background, so the OS killing it loses nothing.
_Avoid_: autosave, suspend

**Tip**:
A voluntary in-app purchase that supports development and unlocks nothing.
_Avoid_: donation (in the app), purchase
