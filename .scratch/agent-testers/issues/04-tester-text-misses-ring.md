# 04 — Tester text screen: the Command ring's entries and the aimed one are missing

Status: resolved
Category: bug
Size: medium
Seen in: 20261212-141213

## What players met
The agent testers read the HUD as text (`HudWalker`). With the Ⓐ ring open the text showed nothing of it: no
entries, no aimed entry. Only a screenshot showed the ring. This hid the aiming problem of issue 01 from the tester
and will blind every pad tester to the ring. Not player-facing: it is the tester tool.

## Evidence
- dlvl9-pad (turn 19, depth 9): "Radial menu appears on Ⓐ but the text screen description shows nothing about it (no ring listed); only the screenshot shows it."
- dlvl5-keys final report: "The pick-up menu's selected state is visible in the screenshot but not in the text screen." (final report only; no diary note)

## Fix proposal
`game/Testers/HudWalker.cs`: `RadialMenu` draws its labels with `DrawString` in `Paint`, so `Visit` finds no Label
nodes and the "ring" section stays empty. In `Visit`, when the node is a `RadialMenu` that `IsOpen()`, add one item
per `Labels()` entry, its title (the centre text) as the section title, and mark the aimed entry `ItemState.Selected`
(add a read-only `Hovered` index to `game/Scripts/RadialMenu.cs`). Check the pick-up menu's rows
(`MenuOverlay`): a picked row should carry `ItemState.Selected` the way `HudButton.Marked` does.

## Comments

2026-12-12: `HudWalker` lists an open ring (`RadialMenu.Drawn()`): its centre text as the section title, each entry
with its keycap, the aimed one `(selected)`. Case in `AgentViewTest`. Picked pick-any menu rows already read as
selected (`MenuOverlay.MarkPicked` shows the mark `HudButton.Marked` reads); nothing to change there.
