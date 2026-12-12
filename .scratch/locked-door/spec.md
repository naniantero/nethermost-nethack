# Locked door: the Command ring opens on the door

Decided with the developer 2026-12-10. Goal: a locked door is dealt with the same way on keys, mouse,
touch and pad.

1. **Bump.** When a Snapshot's messages say "This door is locked." (walking into it, or `o`), the Command
   ring opens on that door. The door is the Tile the last move aimed at (direction key, stick, click),
   else the only closed door next to the Hero.
2. **Remembered.** The door stays known as locked on its Level until its Tile is no longer a closed door
   (kicked open, unlocked and opened). Its Tip and ring middle say "locked door"; right-click / long
   press on it gives the locked door's ring.
3. **The locked door's ring**, only NetHack Commands: Kick (Ctrl-D dir); Unlock, when the pack holds an
   unlocking tool (skeleton key, then lock pick, then credit card: NetHack's own order), as Apply → the
   tool → dir → "Unlock it?" y; Check for traps (#untrap dir); Cast (Z), when the Hero knows a spell;
   More….
4. **No autounlock** (`OPTIONS=autounlock:none`): Unlock lives in the ring, not in a y/n after the bump.
   Known gap until boxes get a ring too: #loot on a locked box no longer offers the key.
5. **Again.** Push into the door again: the ring comes back. Same on every device (no pad-only Ⓐ target).
6. **Ring keys.** With a Command ring open, 1…n pick its entries (a keycap number on each segment); a
   digit past n does nothing; a held key's repeat waits; any other key closes the ring and goes on to the
   game (as now). A prompt's ring (y/n, a direction) shows each answer's own key, not numbers (the
   design system's keycap rule; UX review 2026-12-10).
7. **Answers only to their own question.** Unlock answers "direction" and "Unlock it?"; any other question
   (a "Lock it?" on a door knocked open meanwhile) stops them and the player answers. "The door unlocks!"
   forgets the door too.

Tests: Core (detection, entries, keys); Godot ring keys (synthetic keys); real Core end to end (wizard
mode Lua puts a locked door by the Hero: bump → ring; Kick and Unlock reach the Core).

2026-12-12 (agent-tester issue 40, developer's choice 3b): item 1 holds for keys too. A ring the game opens shows no
numbers and takes no digits, so a count typed after the bump (`20s`) stays the game's.
