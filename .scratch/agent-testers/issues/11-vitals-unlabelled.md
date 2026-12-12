# 11 — Vitals: bars and diamond carry no words; no Str/Dex/alignment at a glance

Status: resolved
Category: clunky
Size: medium
Seen in: 20261212-141213

## What players met
Both veterans read the vitals as "a red bar, a blue bar and a diamond with 1" and had to guess HP, Pw and XL. They
missed the terminal status line's Str, Dex and alignment.

## Evidence
- dlvl5-keys (turn 1, depth 5): "the vitals show only bars and \"diamond 1\", no HP/Pw/Dlvl labels as in the terminal status line."
- dlvl5-keys (turn 22, depth 6): "a diamond with 1 (XL, I guess)."
- soko-keys (turn 1, depth 7): "the vitals show no HP/Pw labels, just bars, and no Str/Dex/alignment line like the terminal status."; expected: "the classic status lines visible."

## Fix proposal
`game/Scripts/Vitals.cs`: HP and Pw differ only by colour and side, against PRODUCT.md's "state never carried by
colour alone". Put the word in the bar figures ("HP 18 / 18", "Pw 1 / 1": `Bar` sets `_label.Text`) and a small
"Lvl" caption under or beside the diamond. Str, Dex and alignment stay in the Character view; an optional status row
for veterans is a separate product choice (principle 1 weighs against showing it by default).

## Decision (developer, 2026-12-12)
Labels only: "HP" / "Pw" in the bar figures and "Lvl" on the diamond. No Str/Dex/alignment row on the HUD.

## Comments

2026-12-12: the bars read "HP 16 / 16" and "Pw 2 / 2"; the diamond has a "Lvl" caption over its number (serif, Caption
role; the number down to TextLarge to make room; spaced capitals overran the diamond's edges). Case in
`AgentViewTest`. No Str/Dex row (the developer's decision).

2026-12-12: closed: the fix above shipped (labels in `AgentViewTest`).
