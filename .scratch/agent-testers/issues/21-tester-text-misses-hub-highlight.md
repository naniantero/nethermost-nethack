# 21 — Tester text screen: the Hub's lit point and its compass places are missing

Status: resolved
Category: bug
Size: low
Seen in: 20261212-172124

## What players met
The pad newcomer opened the Hub to reach Items, pressed D-pad Down and Ⓐ, and got the Map. In the Hub that is right:
it is a compass rose (Character north, Spells east, Map south, Items west), and Down lights Map. The tester reads the
HUD as text, though. There the Hub is a plain list of names with no place and no mark on the lit one, so they could
not tell what Down would light, or that Items was already lit. A player on the Deck sees the gold-lit point and the
rose. This is the tester tool (like issue 04 for the ring), but it misleads every pad tester in the Hub.

The same note's "Selected verbs like Wear can't be tapped, only A twice" is as intended. The pad persona has no
touch (`dotnet/NetHack3D.Testers/Personas.cs` `PadOnly`), and in Items Ⓐ goes into an item's verbs and a second Ⓐ
picks one.

## Evidence
- dlvl9-pad (turn 2, depth 9, confused): "Hub: Down+A opened Map, not Items; I had to guess LB/RB to reach Items. Selected verbs like Wear can't be tapped, only A twice."; expected: "Hub highlight clearly shown"
- dlvl9-pad final report: "Hub: Down then A opened Map instead of Items, so I had to guess LB/RB to reach Items."
- screenshot `20261212-172124/dlvl9-pad/screens/003.png` (the Map view the Hub opened)

## Fix proposal
`game/Testers/HudWalker.cs` `AddButton` marks a button only through `HudButton.Marked`, `HasCursor` or focus.
`HubView.Highlight` lights a point with `HudButton.SetBareLit` (`game/Scripts/HudButton.cs`), which only recolours,
so nothing reads it. Make `SetBareLit` set a meta flag the way `SetCursor` sets `CursorMeta`, and have `AddButton`
read it as `ItemState.Focused`. Then give each Hub choice its compass place in the text ("Items (west)"), from
`HubView`'s `Looks` point (a read-only `PlaceOf(HubTab)`). Add a case to `game/Tests/AgentViewTest.cs`: open the Hub,
D-pad Down, and the text shows Map (south) as focused.

## Comments

2026-12-12: `HudButton.SetBareLit` sets a meta flag (`HudButton.BareLit`), and `HudWalker` reads a lit Bare choice
as focused. Each Hub choice carries its place on the rose (`HubView.PlaceOf`): `"Map (south)" (focused)`. Case in
`AgentViewTest` (Hub open, D-pad Down).
