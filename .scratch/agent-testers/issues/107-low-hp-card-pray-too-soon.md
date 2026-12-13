# 107 — The low-HP card offers Pray when NetHack's prayer can't work yet

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261213-175338

## What players met
At turn 39, 4 HP, the Dlvl 9 pad newcomer got the "You are badly hurt" card with its Pray button (issue 82) and
prayed. NetHack's prayer timeout starts at 300 (u_init.c `u.ublesscnt = 300`) and, in major trouble, a prayer works
only once it is down to 200 (pray.c `can_pray`), so before about turn 100 a prayer always comes "too soon": Luck −3
and an angry god (`prayer_done` p_type 0 → `gods_upset` → `angrygods`: "Thou art arrogant, mortal!", "Thou must relearn
thy lessons!", Wisdom −1, "You feel foolish!"). Her amulet of life saving went in the same moments ("The medallion
crumbles to dust!", "You survived that attempt on your life."). She then missed a rock mole about 30 times in 33 swings
(Luck goes into every to-hit roll, issue 53). The card's words, "When HP is very low, Pray … can save you, but not
often", don't say a prayer can go badly.

The rules and their texts are NetHack's (ADR 0003). The card that sent her there is ours.

## Evidence
- dlvl9-pad (turn 39, depth 9, confused): "Prayed at 4 HP. Got healed, but messages said \"medallion crumbles to dust\", \"survived that attempt on your life\", then Tyr called me arrogant and \"feel foolish\". Nothing explained that my amulet was gone/used up or why the god was angry. Hint said prayer \"can save you\" but not that it can go badly."; expected: "Plain explanation of what happened to me and my amulet." Text screen log: "The medallion crumbles to dust!" "You survived that attempt on your life." "You feel foolish!"
- dlvl9-pad (turn 59, depth 9, confused): "I've missed the rock mole around 30 times out of ~33 swings ... (after the prayer it got worse?)"
- `20261213-175338/dlvl9-pad/setup.log`: "hint: low_hp" 17:57:00, gone 17:57:03; scenario start at turn 4 (`setup done … turn 4`)
- screenshot `20261213-175338/dlvl9-pad/screens/003.png` ("Are you sure you want to pray?")

## Fix proposal
- `dotnet/NetHack3D.Core/NewcomerHints.cs`, the `low_hp` texts (pad, keys, touch): say the risk in plain words: "Pray
  can save you, but only now and then: too early in a game, or too soon after the last prayer, and your god is angry."
  Costs nobody a press (principle 2). Case in `NewcomerHintsTests`.
- Developer's choice: show the card's Pray button only from turn 100 on (the start's timeout, 300, down to 200), from
  the status line's turn (`StatusLine.Turn`), which the HUD already shows. It reads no hidden state, but it can't know
  the timeout after a first prayer, so the text above is needed either way.
