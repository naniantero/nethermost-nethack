# Keyboard cursor: Tab walks buttons, Esc opens the Hub

Decided with the developer 2026-12-10 (grilling session). Goal: keyboard, pad, mouse and touch all
reach every button the same way.

1. **Esc on the map** opens/closes the Hub. Esc still closes whatever is open first (a NetHack prompt,
   Other…, a dialog); only an Esc nothing waits for opens the Hub.
2. **Settings**: a Secondary button under the Hub's rose (variant c of three rendered), reached by ↓ from
   Map (so Esc ↓ ↓ Enter from the map), the ≡ button, pad Select. No F10: a Mac has none (developer, later
   the same day).
3. **Tab on open surfaces** (dialogs, popovers, NetHack menus, text prompts) moves the gold
   `CursorFrame`, which starts on the Primary. Shift-Tab goes back, arrows walk within a row. The Primary
   keeps its own look (the cursor is a frame over it, not the Primary fill moving).
4. **Space** presses what's under the cursor (a menu line toggles). **Enter** presses the button under
   the cursor, or the Primary when the cursor is on a line. With no Tab pressed both work as before.
5. **Tab on the map** moves into the Here panel's buttons; Esc or any game key drops the cursor and goes
   on to the game.
6. **Hub views**: Tab / Shift-Tab still step views; Esc back to the game.
7. **Text prompt**: Tab completes `#` commands; elsewhere it walks field → buttons.
8. **Cursor shows** on open when the last device was keys or pad; with mouse/touch only after Tab.
9. **Pad** unchanged: Start Hub, Select Settings, D-pad/stick cursor, Ⓐ press.
10. Docs, tooltips, hints: ≡ tooltip no longer says Esc; the Hub's hint names Esc.
