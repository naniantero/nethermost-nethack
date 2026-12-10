# 38 — Core: the Items view's three-column focus as a pure state machine

Status: ready-for-agent
Category: core (test-first)
Blocked by: 20
Risk: medium: T/HubTest pins the behaviour (class tabs, arrows, focus moves, prompt mode) and is the acceptance test
Audit: hud-views-a #59 (ItemsFocus), #60, #61

## Site
S/ItemsView.cs:345-376 `Move`, :404-427 `Accept`/`Back`: a state machine over `_onClasses`, `_verb`, `_cursor`, `_ask`. `_onClasses` + `_verb` encode one three-valued "which column" (the impossible `_onClasses && _verb >= 0` is representable). `Ask` (:194-204) doesn't reset `_onClasses` (Open :187 and Close :219 do).

## Canonical
`HubNav` (C/HubNav.cs), `GetposCursor` (C/GetposCursor.cs): cursor arithmetic in the Core, unit-tested.

## Change
`ItemsFocus` record in the Core: `Column { Classes, Rows, Verbs }`, `Row`, `Verb`, `Class`; `Move(dx, dy, counts, asking)`, `Accept()`, `Back()` return the next state plus an action (`None`, `SelectClass`, `RunVerb`, `Answer`, `Close`). Write the Core tests from HubTest's sentences first. The view keeps one `ItemsFocus` field and renders it. `Ask` starts from `Column.Rows`.

## Proof
Core facts; `-- hub` same count; `-- favs`, `-- smoke` (item prompt).
