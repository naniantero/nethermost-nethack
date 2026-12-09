# Touch drag and drop on a real device

Status: ready-for-human
Blocked by: a Linux (Steam Deck) or Android export of the game, with the NetHack bridge built for it. There is no `game/export_presets.cfg` yet.

Drag and drop by touch passes headless (`dnd` suite, "dnd touch: …" checks, fda75ea). Those checks send real touch events through `Input`, which turns them into mouse events the way a device does. Still unchecked: real hardware.

When an export exists, check on the Steam Deck touchscreen (Desktop Mode, or Game Mode with Steam Input's touchscreen set to native touch):
- inventory tile → hotbar slot pins it
- slot → slot moves or swaps
- slot dropped off the bar unpins it (Common: empties it)
- a finger that rests (the edit list opens) and then drags
- a tap uses the slot once; a drag never does

Known edge case: a snapshot that rebuilds the inventory while a finger is down frees the tile under it, and the drag is lost. This affects the mouse too. Nothing is sent while a finger is down, so this should be rare.
