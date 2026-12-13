# 56 — Sokoban's first Level shows stairs up and down and holes at the start

Status: needs-triage
Category: nethack
Size: low
Seen in: 20261212-193558, 20261213-175338

## What players met
The veteran found the Sokoban start odd: stairs up and down both in view, and a row of holes right away.

## Evidence
- soko-keys (turn 2, depth 7, odd): "Sokoban start has stairs down and up both visible, and holes right at the start." Text screen `[view]`: stairs down 4 W 2 S, stairs up 4 W 4 S, a trap ×10.
- soko-keys final report: "The first level showed stairs up and down plus traps at the start, which looked odd for Sokoban."
- screenshot `20261212-193558/soko-keys/screens/001.png`

## Fix proposal
None: that is Sokoban's first Level by design (the stairs down back to the Dungeons, the stairs up past the puzzle,
the holes to fill with boulders). The testers' `[view]` line calls the holes "a trap"; the 3D view draws them.

## Comments

2026-12-13, run 20261213-175338: the veteran again found Sokoban's first Level not the one she knows. All of it is
NetHack 3.7's own:
- Rolling boulder traps: `third_party/NetHack/dat/soko4-1.lua` places two ("rolling boulder", 02,09 and 07,10) among
  the pits, and `soko4-2.lua` two more. "Click! You trigger a rolling boulder trap! No boulder was released." is trap.c.
- Pits, not holes, on this Level (`des.trap("pit", …)`): a pit can be walked into and climbed out of, so the puzzle can
  be walked past at a cost in turns; "Air currents pull you down into a pit!" is Sokoban's no-skirting rule.
- "Really step into that pit?" on every step, the climb-out steps too: 3.7's `paranoid_confirmation:trap` is on by
  default (options.c `flags.paranoia_bits = PARANOID_PRAY | PARANOID_SWIM | PARANOID_TRAP`), and hack.c asks
  (`avoid_trap_andor_region`) before it tries the climb (`trapmove`). Not in `game/nethackrc`. Turning the option off
  would be a player's option, not a rule change, but the Dlvl 1 pad newcomer praised the same question this run
  ("the trap confirmation [was] clear and good"), so nothing is proposed.
The Map's boulders and traps (issue 90) worked for her: "Ctrl-M opens the map view with the whole level pre-revealed and boulders/traps marked".
- soko-keys (turn 28, depth 7, odd): "Pushing a boulder east on the bottom row gave 'The boulder suddenly rolls away from you!' then 'You hear a boulder fall', and the following step 'Click! You trigger a rolling boulder trap! No boulder was released.' Rolling boulder traps in Sokoban are not something I know from the terminal game, and the Sokoban layout has 11 traps for fewer boulders than that, so I can't fill them all."; expected: "Standard Sokoban: pits only, enough boulders to fill them."
- soko-keys (turn 78, depth 6, odd): "Every pit step asks 'Really step into that pit?' and the climb-out needs about 5 repeated presses, each with its own y prompt. Walking through pits was cheaper than solving the puzzle, which the terminal game doesn't allow in Sokoban (boulders must fill them)."; expected: "Standard Sokoban rules and a single confirmation." Text screen log: "Air currents pull you down into a pit!" "You are still in a pit." ×2 "You crawl to the edge of the pit." "You climb up the stairs."
- screenshots `20261213-175338/soko-keys/screens/002.png`, `004.png`–`006.png` (the Map: 10 boulders, 11 `^`, as soko4-1.lua places them: 9 pits and 2 rolling boulder traps)
