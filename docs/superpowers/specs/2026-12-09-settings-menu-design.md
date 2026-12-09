# Settings menu (first: Newcomer hints)

Short design, approved from a rendered preview on 2026-12-09.

## Why

"No more hints" turns the Newcomer hints off for good and nothing turns them back on. A Settings
menu fixes that and is the home for later settings.

## Goals / non-goals

- Goal: turn Newcomer hints on and off; show seen hints again (clear the seen list).
- Goal: open from keyboard, pad, and mouse/touch.
- Non-goal: other settings (audio, graphics, keybinds) — later rows in the same menu.
- Non-goal: NetHack's own options (`O`); untouched.

## Approaches

- **Esc + Start + ⚙ (picked, 1a).** Matches the usual pause-menu habit; Esc on the map did nothing
  (NetHack ignores it there); Start's old job (NetHack inventory `i`) is covered by RB and the inventory column.
- Esc + ⚙ only, Start keeps `i`: the pad reaches Settings only by pointer. Rejected.

## Design

- **Opens:** Esc on the map when nothing else is open (Menu, getpos, text prompt, sheet, history,
  full map, Command ring, verbs, hotbar edit all keep Esc first); pad Start on the map; a ⚙ button
  (40px, same style as the map button) at the right end of the minimap's info row.
- **Look:** centred panel (ObsidianDeep, bronze frame) over a dim; title "Settings";
  rows "Newcomer hints [On|Off]" and "Show seen hints again [Reset]"; a "N of 9 hints seen" line;
  "Resume (Esc · Ⓑ)".
- **Pad:** D-pad up/down moves between rows (gold frame on the focused one), A presses, B or Start closes.
- **Keys:** Esc closes; arrows/Enter work like the pad.
- **Hints:** On/Off is saved in `user://hints.cfg` (`on=`). Reset clears `seen=`. Turning on does not
  clear seen hints. The "No more hints" card adds: "Turn them back on in Settings (Esc · Start)".
- While open the game takes no input (the menu has it).

## Left to the builder

Seam names, file split, exact focus frame style (reuse the context list's gold frame).
