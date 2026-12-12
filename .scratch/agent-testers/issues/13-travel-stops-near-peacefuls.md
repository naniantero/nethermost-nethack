# 13 — Tap-to-walk stops after a step near townspeople

Status: needs-triage
Category: nethack
Size: medium
Seen in: 20261212-141213

## What players met
In Minetown, tapping a far Tile often moved the Hero one step: peaceful townspeople nearby and "You hear a door
open." stopped the walk, and the phone player re-tapped many times.

## Evidence
- minetown-phone (turn 38, depth 5): "Tap-to-walk far away keeps stopping after 1 step when townspeople are near or doors open. Have to re-tap many times."; expected: "Keep walking unless something hostile shows up."

## Fix proposal
None: a tap is the Core's own travel (`game/Scripts/Main.cs` `ClickTile` → `Bridge.SendClick`), and NetHack stops
travel when a non-tame monster moves next to the Hero. The Core is unchanged on purpose (ADR 0003).
