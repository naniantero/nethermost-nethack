# 43 — Typing on the pad's on-screen keyboard is very slow

Status: done
Category: clunky
Size: low
Seen in: 20261212-193558, 20261213-140731

## What players met
The pad newcomer typed a wish ("wand of digging", about 55 presses) and two engravings ("Elbereth", about 40 presses
each) on the on-screen keyboard (`game/Scripts/TextPrompt.cs`, Core `PadKeyboard`): one letter per stick or D-pad
walk and Ⓐ, nothing to repeat a word typed before. The second Elbereth was needed because the first came out
garbled (NetHack's, issue 54), and in the meantime a yeti cost them HP.

## Evidence
- dlvl9-pad (turn 339, depth 9, good): "The on-screen keyboard works with the D-pad and A, and it's clear. But typing \"wand of digging\" took about 55 button presses, one letter at a time. Nothing jumped ahead or autocompleted, and there was no common-items shortcut."; expected: "Faster text entry, e.g. a stick that moves the cursor a row at a time, or suggestions while I type." Screenshots `20261212-193558/dlvl9-pad/screens/024.png`, `025.png` (the wish keyboard)
- dlvl9-pad (turn 417, depth 10, clunky): "Writing a word (Elbereth) costs about 40 presses on the on-screen keyboard each time. ... In an emergency this is far too slow on a pad."; expected: "Short presets for common engravings, or a quick re-engrave of the last text"
- dlvl9-pad verdict (turn 592): "slow text entry on the on-screen keyboard"

## Fix proposal
`game/Scripts/TextPrompt.cs`: over the keys, a row of the last few answers given to the same question (keyed by the
Core's prompt text, kept for the game), each one Ⓐ to put it in the field; on a pad the row is the cursor's first
stop. A second Elbereth is then two presses. No new rule: the text still goes to the Core's `getlin`. Optionally the
stick moves the key cursor with repeat while held (as `PadDirection.RepeatSeconds`), the D-pad one key at a time.
Keys and touch are unchanged. Document in `docs/design-system.md` (TextPrompt); a `PadTest` case (engrave twice, the
second from the row).

## Comments

2026-12-12: Fixed: `RecentAnswers` (Core) keeps up to three getlin answers per prompt text this game; `PadKeyboard` shows them as a row over the keys and starts its cursor there; Ⓐ puts one in the field. Keys and touch unchanged; no stick repeat. `TextInputTest` engraves twice, the second from the row.

2026-12-13, run 20261213-140731 (at `16531d1`, dirty): returned for a first answer. The Dlvl 9 newcomer zapped an
unknown wand, which was a wand of wishing, and typed "wand of digging" on the pad keyboard. That was her first answer to
"For what do you wish?", so the recent-answers row had nothing to offer: about 60 presses. She praised that the keyboard
works with the D-pad.
- dlvl9-pad (turn 259, depth 12, good): "Wand wish via on-screen keyboard works with the d-pad but a 15-letter wish took about 60 presses. Offer a quick-pick list or shortcuts."
- screenshot `20261213-140731/dlvl9-pad/screens/021.png` (turn 257: the wish keyboard, empty field, cursor on q, no row of answers)

Next, the option not taken last time: in `game/Scripts/TextPrompt.cs` (Core `PadKeyboard`), a stick held on the keys
repeats the cursor's step (`PadDirection.RepeatSeconds`), as on the Map. The D-pad stays one key a press. A wish is
rare, so a word list of object names isn't worth its weight. A `PadTest` case: the held stick crosses a row.

2026-12-13: Fixed: `TextPrompt`: a stick held on the pad keyboard steps on, the first repeat after twice
`PadInput.RepeatSeconds`, then one each (as Main's walk). The D-pad stays one key a press. Case in `TextInputTest`
(a 1 s hold crosses 5 keys).
