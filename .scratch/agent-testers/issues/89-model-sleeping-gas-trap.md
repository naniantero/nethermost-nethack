# 89 — Model: sleeping gas trap

Status: done
Category: model
Size: medium
Seen in: 20261212-231038

## What players met
A sleeping gas trap was drawn as a letter card `^`. Glyph 4033, drawn 66 times, first on depth 5 at turn 215.

## Evidence
- dlvl5-keys `tally.json`: glyph 4033, `^`, "sleeping gas trap", count 66, firstDepth 5, firstTurn 215

## Fix proposal
A sleeping gas trap model (a vent grille set in the floor Tile), drawn as `LevelView.TrapBlocks` draws the rolling
boulder trap's plate (issue 19).

## Done (2026-12-13)
`EnvMesh.GasVent()`: a round stone collar with four iron bolts, an iron rim and a grille over a dark throat, drawn as
the `trap_gas_vent` block (`LevelView.TrapBlocks`, `TrapKind.SleepingGas` pinned by `NHB_TRAP_SLEEPING_GAS`).
Developer approved the TrapShowcase renders. LevelViewTests: "gas vent: its block, no Card".
