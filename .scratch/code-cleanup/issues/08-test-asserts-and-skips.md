# 08 — Tests: asserts that can't fail, checks that silently don't run

Status: resolved
Category: tests
Risk: none (test code only; a tightened assert may go red and show a real gap: report it, don't loosen it back)
Audit: tests-hygiene D9, D18, D19

## Sites and change
- T/HubTest.cs:169: `RowLetters().Length == snap.Spells.Count` holds for any count. Assert `== 0` and the empty-state text.
- T/FavouritesTest.cs:146-148: drop the `count > sent` arm (as T/SpellsTest.cs:58 does).
- T/SmokeTest.cs:138-139: vacuous in a dark start room; T/LevelViewTests.cs:156-203 asserts the exact counts. Delete the two checks.
- T/SmokeTest.cs:87 `start.X > 0`: delete.
- T/PadTest.cs:151 trailing `ctx.Root.Size = …`: delete.
- Add `TestContext.Skip(string name, string reason)`: prints `⏭ name: reason`, counts in `Skips`, the runner's last line shows it.
  Use it in the `else` of: T/SmokeTest.cs:170 (and the dependent check :204-207), T/TravelAnimTest.cs:112, T/FavouritesTest.cs:139,
  T/SpellsTest.cs:78, T/SkillTest.cs:86, T/HudLayoutTest.cs:94, T/PadTest.cs:136-149.

## Proof
Each live suite touched prints the same passes plus explicit skips: `-- hub`, `-- favs`, `-- smoke`, `-- pad`, `-- travel`, `-- spells`, `-- skill`, `-- layout`.

## Comments
- Done as listed. `TestContext.Skip` prints `⏭ name: reason`; the runner's last line adds `, K skipped`.
- HubTest: `== 0` rows plus a new `SpellsView.EmptyLine()` query (for tests) that is non-empty only while the empty line shows.
- FavouritesTest: dropping `count > sent` went red once: the starred spell is the Wizard's random second one, and detect
  monsters casts with no prompt and no energy/cast message. Replaced the arm with `main.Vitals.Pw < pw` (only a cast spends Pw),
  not with the vacuous count.
- SmokeTest: `, picks up` runs only when the Drop ran, else a skip. Smoke now 24 checks (27 − `Hero on Level` − 2 light checks).
- SkillTest skips only on "Pick a skill to advance:"; with no menu the check above has already failed.
- Gate: Core 152; build 0 errors (3 old warnings); mesh 209, level 160, menu 16, ring 8; hub 69, favs 26, smoke 24, pad 23,
  travel 13 (11 + 2 skipped seen once), spells 20, skill 9, layout 61. travel/favs flaked once each before green (known, ticket 51).
