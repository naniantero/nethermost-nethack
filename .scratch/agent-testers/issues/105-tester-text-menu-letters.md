# 105 — Tester text screen: the pick-up menu's item letters are missing

Status: needs-triage
Category: bug
Size: low
Seen in: 20261213-175338

## What players met
Not a player: the tester harness. The keyboard veteran could see the pick-up menu's letters (a, b, c …) only in a
screenshot; her text screen didn't give them, so each pick cost her a `look`. A player sees the letters on the tiles'
keycaps. The menu draws them (`MenuOverlay` sets each tile's key with `HudButton.SetKey(b, it.Letter)`, and
`ItemTile.Fill` adds a letter `Keycap`). The walker reads a button's key in `HudWalker.Key`: it returns the button's
own key only when `HudButton.CapShown(k)`, else `null` at once (line ~268), so a key set but not "shown" never reaches
the inner keycap (`CapKey`). Which branch drops the letter is unconfirmed.

## Evidence
- dlvl5-keys final report: "The pick-up menu's item letters (a, b, c...) appear only in a screenshot, not in the text screen."
- screenshot `20261213-175338/dlvl5-keys/screens/012.png` (turn 160, "PICK UP WHAT?": nine tiles with keycaps a–i, "Click or press a – i to select")

## Fix proposal
`game/Tests/AgentViewTest.cs`: a case that opens a pick-up menu on a pile (`,`) and checks that the `[menu]` rows
read `[key a]` … for each tile. If it fails, `game/Testers/HudWalker.cs` `Key`: fall through to `CapKey` when the
button's own key isn't shown, instead of returning null.
