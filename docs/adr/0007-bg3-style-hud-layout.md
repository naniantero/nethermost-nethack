---
Status: superseded in part by ADR 0008 (Hotbar, always-on inventory column)
---

# The HUD follows Baldur's Gate 3's layout, not its art

The HUD uses BG3's screen layout. A hotbar with Common/Items/Spells tabs sits at the bottom
centre, with HP/Pw/XP bars and condition icons above it. An always-on inventory column sits on the
right edge, with a minimap in the top-right. A character sheet has a paper doll, and tooltips cover
everything. The top-right status text goes away; there is no hero portrait.

All inputs are equal: mouse and keyboard, gamepad and touch. Every UI action becomes the Core's own
key sequence or Menu pick, so the rules stay unchanged (ADR 0003). NetHack keyboard habits keep
working: hotbar slots are on F1–F12 so the digits stay counts, and `i` still opens the Core's Menu.
The Bridge sends structured inventory, spells, and status colours and percents. That is UI data,
not a rule change. The look comes from rendered variants, not from BG3's art. Full spec:
`docs/superpowers/specs/2026-12-08-hud-bg3-design.md`.

## Considered options

- **Keep the terminal-style HUD** (status text, Menus only): rejected. It gives gamepad and touch
  no quick access, and item picking always goes through a Menu.
- **A BG3-style inventory that opens with a key**: rejected in favour of an always-visible column,
  which keeps inventory state visible without an extra keypress.
- **Hotbar on digits 1–0**: rejected. It would take the count prefix or need `number_pad` changes.
