# 85 — Falling through a dug hole costs HP with no message

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-231038

## What players met
Two testers dug down (pick-axe on the phone, wand of digging on keys) and lost HP on each fall with nothing in the log
but "You fall through...". NetHack 3.7 deals fall damage on a hole or trapdoor, d(levels fallen, 6), silently
(`third_party/NetHack/src/do.c` `goto_level`: `do_fall_dmg`, `losehp(dmg, "falling down a mine shaft", KILLED_BY)`).

## Evidence
- minetown-phone (turn 26, depth 8, good): "HP dropped 18 to 10 on falls with no message saying why."
- dlvl5-keys (turn 279, depth 8, odd): "HP fell 13 to 9 to 7 over two quick wand zaps, and the message log showed no hit messages at all, only the dig/fall lines. I could not tell what was hurting me."; expected: "Every damage message visible in the log, or a way to scroll back (Ctrl-P)."
- `minetown-phone/end.json`, `dlvl5-keys/end.json` lastMessages: "You dig a hole through the floor." "You fall through..."

## Fix proposal
None for the rule (ADR 0003). The log shows all the Core said; Ctrl-P already opens the message history
(`MessageHistoryWindow`), which the veteran asked for and didn't try. A HUD choice for the developer: show the HP lost on
arrival as the fights' damage number over the Hero (the HP is the Core's, so principle 4 holds).
