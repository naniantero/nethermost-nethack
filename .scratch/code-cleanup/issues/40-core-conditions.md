# 40 — Core: what each status condition means

Status: ready-for-agent
Category: core (test-first)
Blocked by: 32
Risk: medium
Audit: hud-views-b §4 (Vitals `IconDefs`, parsing, low-HP threshold, `_icons` as Dictionary); main-bridge-core 4.9 (Pw)

## Sites
- S/Vitals.cs:63-105 `IconDefs` (meaning and urgency per condition), :132-158 `IconNames`, :25-30 `KindColors`, :472 `"Not Hungry"`: three tables keyed by the Core's status words, untested.
- S/Vitals.cs:441-459, 644-648 and S/LevelInfo.cs:97-100, 127-134: parsing "HP:9", "(16)", "AC:-3".
- S/Vitals.cs:527 low-HP threshold 0.30.
- S/Vitals.cs:122 `_icons` as `Array<Dictionary>` {name, kind, tip}, read back as strings in `IconTile` (:553-555); static `IconTile(Dictionary)` (:550) and instance `IconTile(int)` (:628) share a name.

## Change
- Core `Conditions`: `record Condition(string Name, ConditionKind Kind, string Tip)`, `Conditions.Of(Snapshot s)` → the list to show (incl. the hunger rule), `Conditions.LowHp(hp, max)`.
- Core `StatusFields`: typed values out of the status text (HP, Pw, AC, Xp…), used by Vitals, LevelInfo and ticket 32's Pw helper.
- Vitals keeps icon file and colour per `ConditionKind`; `_icons` is `List<Condition>`.

## Proof
Core facts from today's tables (every key of `IconDefs` has a fact); `-- layout` (hovers an icon), `-- smoke`.
