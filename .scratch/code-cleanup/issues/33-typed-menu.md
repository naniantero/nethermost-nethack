# 33 — MenuOverlay takes MenuData

Status: ready-for-agent
Category: pattern
Blocked by: 04, 32
Risk: medium: T/MenuKeysTest builds raw dictionaries; the ux-reviewer agent's recipe shows a menu with `main.Menu.Apply({...})` from GDScript
Audit: hud-views-b §2 (`_items[i].AsGodotDictionary()["selectable"]` ×13), §3; main-bridge-core 2.7 (menu "how")

## Sites
S/MenuOverlay.cs:178-237 `Apply(Dictionary)`, and `_items[i].AsGodotDictionary()[…]` at :102, 255, 262, 301, 329, 439, 498, 510, 543, 546, 598, 724, 795. `PICK_NONE/ONE/ANY` (:29-31), `PickOne = 1` again at C/ItemQuestion.cs:13 and C/SpellQuestion.cs:11; `MenuData.How` is a bare int (C/Snapshot.cs:40).

## Canonical
`MenuData`/`MenuLine` (C/Snapshot.cs:31-40).

## Change
- `enum MenuHow { None, One, Any }` in C/Snapshot.cs; `MenuData.How` uses it; ItemQuestion and SpellQuestion use it.
- `MenuOverlay.Apply(MenuData? menu)`; `_items` is `IReadOnlyList<MenuLine>`.
- T/MenuKeysTest builds `MenuData`. Keep a thin `Apply(Dictionary)` that parses via `SnapshotParser` only if `.claude/agents/ux-reviewer.md`'s screenshot recipe still needs it; otherwise update that recipe line.

## Proof
`-- menu` 16, `-- smoke`, `-- hub` (item prompts), Core tests.
