# 103 — On the pad, a Yes/No ring opens with nothing aimed, and Ⓐ does nothing

Status: needs-triage
Category: bug
Size: high
Seen in: 20261213-175338

## What players met
Both Deck newcomers met a Yes/No question from the Core as the prompt ring: one on her way to Dlvl 3 (which question
isn't on record; she praised "the trap confirm" in the same note), the other "Are you sure you want to pray?". Ⓐ did nothing until they pushed the stick to light an answer, and nothing showed
which answer Ⓐ would take. One met it in her first 32 turns, the other in a fight at 4 HP.

Why: `Main.cs` (line ~680) opens the prompt ring with `Ring.Open(…, RingPurpose.Prompt, …)` and no `aim`.
`PromptAnswers.ForPrompt` builds a choice prompt's entries with `Center: null`. In `RadialMenu.HandlePad`, Ⓐ picks
only `when _hover >= 0` or with a centre entry, so with neither it falls through. A long question's middle shows
only "?" (`ShortTitle`). The bridge knows NetHack's default answer (`shim_yn_function`'s `def`,
`gdext/src/nethack_bridge.cpp` line ~509; Enter and Space already send it on keys) but the Snapshot doesn't carry it.

## Evidence
- dlvl1-pad (turn 32, depth 3, clunky): "Yes/No ring prompt: pressing A right away did nothing, I had to push the stick to move the highlight first. No sign of which was focused."
- dlvl9-pad (turn 39, depth 9, confused): "The Yes/No prayer ring needed stick-up then A; first A press did nothing visible."
- screenshot `20261213-175338/dlvl9-pad/screens/003.png` (the ring: Yes over No, "?" in the middle, neither half lit; "Are you sure you want to pray?" beside it)
- dlvl9-pad text screen at turn 321: `[ring "?"] #278 "Yes" #279 "No" #280 "Quit"` (no entry marked aimed)

## Fix proposal
Aim NetHack's own default when the ring opens, so Ⓐ always answers and the lit half shows what it answers:
- `gdext/src/nethack_bridge.cpp`: put `def` in the Snapshot with the prompt (a `PromptDefault` beside `Choices`);
  `dotnet/NetHack3D.Core/Snapshot.cs` reads it.
- `dotnet/NetHack3D.Core/PromptAnswers.cs`: `PromptRing` gets the default's label (or the first entry when NetHack
  gives none).
- `game/Scripts/Main.cs` line ~680: `Ring.Open(…, aim: answers.Aim)`.
NetHack's defaults for risky questions are No (`paranoid_query` for pray and traps), so Ⓐ Ⓐ never prays or steps into
a trap by accident; the stick still picks Yes. Keys and touch are unchanged (principle 2). Cases in
`PromptAnswersTests` and a pad case in `RingKeysTest` (a yn prompt: Ⓐ answers the default at once).
