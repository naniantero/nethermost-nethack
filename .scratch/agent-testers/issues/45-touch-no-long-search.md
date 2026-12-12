# 45 — Touch has no way to search or rest for many turns

Status: needs-triage
Category: clunky
Size: medium
Seen in: 20261212-193558

## What players met
The phone player wanted to rest and to search a dead end for a while. Tapping the Hero waits one turn (NetHack's
`domouseaction` rest), and the Hero's ring's Search is one turn. The pad holds Ⓨ for 20 turns (issue 22) and keys type
`20s`; touch has nothing alike, against principle 3. The `dead_end` card's touch text says "Touch and hold yourself and
pick Search, a few times".

## Evidence
- minetown-phone final report: "There is no way to rest or search many turns: tapping myself waits one turn."
- minetown-phone (turn 103, depth 6, clunky): expected: "a rest/search-many-turns button." Text screen: the `[tip] "A dead end?" ... Touch and hold yourself and pick Search, a few times`.

## Fix proposal
`game/Scripts/RadialMenu.cs`: a touch held on the Search entry for `PadDirection.SearchHoldSeconds` (0.5 s) sends
`PadDirection.HeldSearchCount` + `s` (20s), as a held Ⓨ does in `Main.HeldSearch`; a tap stays one turn. The Core
breaks a counted search itself when a monster comes. Under the entry, a small "hold: 20" caption on touch.
`dotnet/NetHack3D.Core/NewcomerHints.cs`: the `dead_end` and `low_hp` touch texts name the hold. A case in
`RingKeysTest` (a held touch on Search sends "20s").
