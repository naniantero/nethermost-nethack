# Product

<!-- impeccable:product-schema 1 -->

## Platform

game: a Godot 4 (C#) app whose HUD is drawn by the game itself (Controls, canvas_item shaders), not a native OS design language. Targets macOS, Steam Deck, then iOS and Android.

## Users
Both NetHack veterans and newcomers, newcomer-first: newcomers drawn in by the lit 3D dungeon learn from the HUD and its hints; veterans who know the keys must never be slowed by it (keys, F-keys and item letters stay first-class).

## Product Purpose
NetHack's unchanged rules, shown as a lit 3D dungeon. The Core (pinned NetHack fork) decides everything; the app only shows its state and turns touch, mouse, keys and pad into NetHack Commands. Success: a newcomer can learn and play from the HUD, and a veteran loses no speed.

## Positioning
Real NetHack (not a roguelike inspired by it) running in-process, with light in the 3D view coming only from NetHack's own Light sources. The HUD translates the Core's text-mode surfaces (status line, menus, inventory, prompts) into native panels without changing a rule.

## Operating Context
Judged first on a handheld with a pad at arm's length (Steam Deck, 1280x800); desktop (mouse + keys, 1600+ wide) and phone touch follow. One input model across devices: every action reachable by pad, touch and keys; no hover-only affordances. Long sessions, turn-based, mostly in dark scenes lit by torches.

## Capabilities and Constraints
- HUD surfaces: game menu button, LevelInfo (turn, gold, armor), message log, minimap and full map, pack (inventory column), Hotbar (12 slots, tabs Common / Items / Spells), vitals (HP/Pw bars, Lvl diamond, XP, status icons), Here panel / strip, Command ring, NetHack menus, Character sheet, settings, text prompts, tips, hints.
- Vocabulary in GLOSSARY.md (Core, Hero, Level, Tile, Glyph, Snapshot, Command, ...).
- All visual decisions are open for the 2026-12 restyle: layout, type, palette may all change (developer, 2026-12-09).
- License: NetHack General Public License; release ships its source link (ADR 0005).

## Brand Commitments
None binding beyond the name "NetHack" and its rules. The current "Forged Bronze & Obsidian" HUD look is incumbent, not committed.

## Evidence on Hand
Real game screenshots via the HUD test harness (game/Tests). No player testimonials, reviews or metrics exist; do not invent any.

## Product Principles
1. The dungeon is the subject: the HUD never hides the lit 3D view more than the task needs.
2. Teach without slowing: newcomer guidance never costs a veteran a keypress.
3. One input model: anything shown is reachable and readable by pad, touch and keys alike, without hover.
4. The Core is the authority: the HUD shows what NetHack says, never invents state.

## Accessibility & Inclusion
Readable at arm's length on a 7" 1280x800 screen; state never carried by colour alone (BUC, conditions also have shape or text).
