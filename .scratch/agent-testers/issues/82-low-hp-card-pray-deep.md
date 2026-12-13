# 82 — The low-HP card says Pray, but Pray is three presses away

Status: ready-for-agent
Category: clunky
Size: medium
Seen in: 20261212-231038

## What players met
At 3 HP, blind and bitten, the pad newcomer got the "You are badly hurt" card, which says "When HP is very low, Pray can
save you". She found Pray in Ⓐ → More… → Pray, and the prayer healed her ("You feel that Tyr is pleased."). She called it
hard to find in an emergency. Pray left the Hero's ring for More… on purpose (issue 51, developer's choice 5b); the card's
pad text doesn't say where it went (only the touch text names More…).

## Evidence
- dlvl1-pad (turn 138, depth 2, good): "At 3 HP a tip told me to Pray; the Pray wheel entry was findable (Ⓐ, More, Pray) and it fully healed me."; expected: "Pray reachable faster when HP is critical".
- dlvl1-pad final report: "Pray sits three layers deep (Ⓐ, More, Pray) and is hard to find in an emergency."
- screenshots `20261212-231038/dlvl1-pad/screens/011.png` (turn 135, HP 3/18: the More… ring with Pray), `012.png` (NetHack's "Are you sure you want to pray?")

## Fix proposal
Keep the ring as decided (issue 51). Put the action on the card that names it: `NewcomerHint` (`dotnet/NetHack3D.Core/NewcomerHints.cs`)
gets an optional action (a `CommandEntry`), `low_hp` carries Pray (`M-p`, the entry in `TileCommands.More`), and
`game/Scripts/HintView.cs` draws it as a second button beside Got it (Ⓧ on a pad). NetHack's own "Are you sure you want
to pray?" still follows, so a slip costs nothing. Until then, the pad and keys texts say where Pray is ("Ⓐ, More…, Pray";
"#pray"). Hints are a newcomer's and can be off: no press for a veteran (principle 2). Cases in `NewcomerHintsTests`, `HintsTest`.

### Decision (developer, 2026-12-13)
Put Pray on the low-HP card, shown only while HP is low. Pray also stays in More… (issue 51's place for it is kept).
