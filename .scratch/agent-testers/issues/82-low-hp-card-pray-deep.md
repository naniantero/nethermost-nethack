# 82 — The low-HP card says Pray, but Pray is three presses away

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261212-231038, 20261213-175338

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

## Comments

2026-12-13: done. `NewcomerHint` has an optional `Action`; `low_hp` carries `Commands.Pray` (also in More…), and
`NewcomerHints.Follow` drops it once HP is back over a third. `HintView` draws it as a Secondary between Got it and No more
hints (Ⓧ on the pad; No more hints has no pad key on that card); it does nothing while the Core asks, so it never answers
a question. The pad text names the ring's path too ("Pray (Ⓐ, More…)"), the keys text `#pray`. Cases in
`NewcomerHintsTests`, `HintsTest`; `docs/design-system.md` button row.

2026-12-13, run 20261213-175338: returned. The Dlvl 9 pad newcomer died at 6/50 HP, blind, unable to find Pray or a
quick drink. The card's Pray button worked once (turn 39), but the card is one-time, so at turn 321 nothing offered
Pray. Her way to it, Ⓐ → Other… → More…, was dead: the Here panel's More… row runs nothing (issue 102), so "Ⓐ, More…"
from the card's text led nowhere while she stood on gold. A drink took about seven presses through the Hub's Items,
and in the panic Ⓐ Ⓐ on her gold row dropped it (Drop is gold's verb).
- dlvl9-pad (turn 321, depth 11, broken): "At HP 6/50, blind, giant spider and raven on me, I wanted to pray but could not find how. The tile menu (A on my square) has Pick up/Search/Look here/Inventory/More... and pressing A on \"More...\" just closes it back to the first panel, no Pray. The Pray button only appeared once in a one-time tip earlier. Also the Items list opened on the wrong tab (not Potions) and I accidentally dropped my 14 gold in the panic, because there was no potion left and A hit Drop."; expected: "A visible Pray option when HP is critical, and More... that actually opens something."
- dlvl9-pad (turn 81, depth 9, clunky): "Drinking a potion mid-fight took about 7 presses (Start, A, RT x4 to the potions tab, A, A). Panic situation, HP 7. Wish there was a quick-quaff shortcut. Haven't tried the Star/favourites yet."; expected: "One or two presses to drink when low."
- dlvl9-pad final report: "emergency actions (drink, pray) are too many presses or hidden"
- `20261213-175338/dlvl9-pad/setup.log`: "hint: low_hp" 17:57:00, gone 17:57:03 (the only one). `end.json`: "You drop 14 gold pieces." before "You die..."
- screenshots `20261213-175338/dlvl9-pad/screens/016.png` (turn 320: Other… with Pick up, Search, Look here, Inventory, More…), `017.png` (the panel back to Ⓧ Pick up · Ⓐ Other… after Ⓐ on More…)

Fix proposal (after issue 102, which gives back Ⓐ → Other… → More… → Pray):
- `dotnet/NetHack3D.Core/NewcomerHints.cs`: let `low_hp` come back while hints are on, once HP has been over half
  since it last showed (not once a game), and give it a second action, Quaff (`Commands.Quaff`: the Core's own "What do
  you want to drink?" list). Newcomer-only, hints can be off (principle 2). Cases in `NewcomerHintsTests`.
- Or teach the Favourites (D-pad ↑) for potions: the `hungry`-style card for a first potion in the pack ("Star it in
  Items, and D-pad ↑ reaches it from the map"). Developer's choice which.
