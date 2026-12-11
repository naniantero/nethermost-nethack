# 33 — MenuOverlay takes MenuData

Status: resolved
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

## Comments

- `enum MenuHow { None, One, Any }` (values of include/wintype.h's PICK_*) in C/Snapshot.cs; `MenuData.How` uses it; ItemQuestion's and SpellQuestion's `PickOne` and MenuOverlay's `PICK_*` are gone. Core tests build `MenuData` with it.
- `MenuOverlay.Apply(MenuData?)`; `_items` is `IReadOnlyList<MenuLine>`, `_how` is `MenuHow?` (null while closed: every comparison gives what -1 gave). Main passes `snap.Menu`; `ShowQuestions` lost its `raw` parameter.
- The thin `Apply(Dictionary)` stays: the ux-reviewer's screenshot recipe calls `main.Menu.Apply({...})` from GDScript (probed headless: it opens the menu). It parses through `SnapshotParser`; a new `-- menu` check feeds it the recipe's Dictionary (checked by breaking it once).
- SnapshotParser: a "menu" without "how" is no menu (was cast from a -1 default); the Bridge sends "how" with every menu (gdext nethack_bridge.cpp), and an empty "menu" was none already.
- A menu line without "glyph_color" was Gray in MenuOverlay, 0 in the parser: the Bridge sends it on every line, MenuKeysTest's lines say Gray.
- Proof: core 239, build 0 errors, mesh 205, level 160, parser 26, menu 28 → 29 (the new check), ring 8, smoke 26, hub 69, pickup 8, spells 20, sheet 31.
