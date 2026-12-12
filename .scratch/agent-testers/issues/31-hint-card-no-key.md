# 31 — On the keyboard no key closes a hint card

Status: resolved
Category: clunky
Size: low
Seen in: 20261212-181310

## What players met
The keyboard veteran had the welcome card over the map while using `i`, `l` and `:`. They wrote that it stays until
clicked and asked for a key. On the pad, Got it is Ⓐ. With keys, Got it shows no keycap
(`HintView.Words`: `HudButton.SetKey(_gotIt, Pad ? "Ⓐ" : "")`), and `HintView._Input` takes keys only for the Off
note. So a keyboard player must reach for the mouse. Since issue 24 the welcome card closes by itself once the Hero
moves. That fits this run: the card was gone by turn 2 (`setup.log` "hint gone: start" at 18:13:50, between the
turn-1 and turn-2 notes). Other cards (low HP, hungry, enhance) still wait for a click.

## Evidence
- soko-keys (turn 2, depth 7, odd): "The tip overlay also stays up until I click it."; expected: "the tip dismissed by a key." The turn-1 text screen: `[tip] "Welcome to the dungeon" ... #3 "Got it"  #4 "No more hints"` (no keys).
- soko-keys final report: "the welcome tip stays up until clicked."

## Fix proposal
`game/Scripts/HintView.cs`: while a card (not the Off note) is up and the Core asks nothing, Space presses Got it, and
the button shows a "Space" keycap. Space is no command at NetHack's command prompt (`rest_on_space` is off, and
`game/nethackrc` doesn't set it), so no key is lost (principle 2). Check that `KeyMap.Command` gives Space no meaning.
Case in `HintsTest`.

## Comments

2026-12-12: Space is Got it while a card is up and the Core asks nothing (`Main._UnhandledInput`), and Got it shows a
Space keycap with keys. Space still walks the Here panel's buttons after Tab and picks in Menus, which come first.
`HintsTest` checks it closes the card and costs no turn.
