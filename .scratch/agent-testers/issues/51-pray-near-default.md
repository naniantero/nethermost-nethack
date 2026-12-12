# 51 — Pray sits one step from the everyday entries in the Hero's ring

Status: done
Category: taste
Size: low
Seen in: 20261212-193558

## What players met
The pad newcomer found Pray "one step from the default" in the Ⓐ ring on the Hero (Pick up, Search, Look here,
Inventory, Pray, More…; `TileCommands.ForTile`) and called it scary. Issue 01's newcomer opened Pray by accident. A
mistaken Pray still meets NetHack's own "Are you sure you want to pray? [yn]" (`paranoid_confirmation:pray`, on by
default), so nothing is lost without a second answer.

## Evidence
- dlvl9-pad (turn 42, depth 9, confused): "Also the A ring opens with Pray one step from the default, scary."
- dlvl9-pad final report: "The A ring has Pray one step from the default."

## Fix proposal
Developer's choice. Moving Pray into More… costs every player a press each prayer; keeping it is defensible since the
Core confirms. If moved: `dotnet/NetHack3D.Core/TileCommands.cs`, and the `low_hp` card's texts in `NewcomerHints.cs`
("Pray in the same ring").

## Comments

2026-12-12: developer's choice 5b: Pray moved from the Hero's ring into More… (its own entry: Actions is full at 8); the `low_hp` card's touch text says so.
