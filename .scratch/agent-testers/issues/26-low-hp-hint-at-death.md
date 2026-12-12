# 26 — The "You are badly hurt" hint comes only with the death

Status: resolved
Category: bug
Size: medium
Seen in: 20261212-181310

## What players met
On Dlvl 10 the pad newcomer fought a quasit. At turn 266 they were at 13/38 HP, and no hint came. At turn 271 a
poisoned sting killed them ("The poison was deadly..."). The low-HP card "You are badly hurt" came up only then, on
the death's own Snapshot. It sat beside the Core's "Do you want your possessions identified?" ring, and both claimed Ⓐ
(the card's Got it [Ⓐ] and the ring's Yes). The vitals on that screen still read HP 17/38. The tester read it as
"the tip text came too late".

Two causes in our code:
- `game/Scripts/Main.cs` calls `OfferHint(snap)` (around line 499) before it handles the Snapshot's
  `CombatEvent.HeroDie`, so a card can be offered on the dying Snapshot. The `low_hp` test in
  `dotnet/NetHack3D.Core/NewcomerHints.cs` `Candidates` (`s.Hp * 3 < s.HpMax`) has no `s.Hp > 0`. It fired at the
  death, so the Snapshot's HP must have been under a third there, while the vitals still showed 17/38.
- The threshold is a third of max HP (12.7 of 38 here), so 13/38 (34 %) fell just above it. `Conditions.LowHp`
  (the bar's pulse) uses 30 %.

## Evidence
- dlvl9-pad (turn 271, depth 10, clunky): "I never saw it coming; the \"badly hurt\" tip only showed up as I died. ... the tip text came too late."; expected: "Warning about dangerous monsters, and the low-HP tip earlier." The text screen holds `[ring "?"] "Yes" "No" "Quit"` and `[tip] "You are badly hurt" ... #3 "Got it" [key Ⓐ]` with `HP 17 / 38`.
- dlvl9-pad (turn 266, depth 10, clunky): "I dropped from 34 to 13 HP in one push before I could react. No warning about low HP or interruption."; the text screen shows `HP 13 / 38` and no `[tip]`.
- `dlvl9-pad/setup.log`: `18:19:14 hint: low_hp`, then `18:19:14 ended: {"outcome":"died",...}` in the same second.

## Fix proposal
- `game/Scripts/Main.cs` `Apply`: don't call `OfferHint` on a Snapshot with `HeroDied`, and close a card on show
  there. The end questions have the screen.
- `dotnet/NetHack3D.Core/NewcomerHints.cs` `Candidates`: the `low_hp` card needs `s.Hp > 0`.
- Developer's choice: come earlier. Half of max HP (`s.Hp * 2 <= s.HpMax`) would have shown at turn 266. Hints are a
  newcomer's and can be turned off, so this costs a veteran nothing (principle 2).
- Cases in `NewcomerHintsTests`: no `low_hp` at HP ≤ 0. A `HintsTest` case: a death Snapshot opens no card.

## Comments

2026-12-12: `NewcomerHints` gives `low_hp` only while `Hp > 0` (the dying Snapshot's HP is at or under 0), and
`Main.ApplySnapshot` offers no card on a `HeroDied` Snapshot and closes the one on show. The threshold stays a third of
max HP (developer, 1a).
