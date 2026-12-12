# Agent testers: scenarios and personas

The agent testers (spec `docs/superpowers/specs/2026-12-11-agent-testers-design.md`) are LLM players
who play seeded scenarios through the real HUD and keep a diary. This folder holds where they start
and who they are. Everything here is an assumption about a player, never a game rule.

## `scenarios.json`

One entry per scenario (`NetHack3D.Core.Testers.TesterScenarios` reads it, strictly): `id`, `seed`,
`branch` (as wizard mode's `^V` menu names it), `depth` (absolute), `level` (a named special Level or
null), `character` (`Main.Character` options), `kit` (wish texts), `persona`, `goal`
(`descend`: Levels below the start, or null; `maxTurns`), optional `maxMinutes` (40). `smoke` is the
run's first check, not a scenario to play.

## `personas/`

`<id>.md`: front matter `device` (`deck` 1280x800 pad, `desktop` 1600x900 keys and mouse, `phone`
852x393 touch) and `input` (`pad`, `keys`, `touch`: which of the tester's tools answer), then the
brief the tester reads, in the second person. A brief never names the app's internals, files,
code or how the tester's view is made: an informed tester explains oddities away.

| id | who | device | input |
|---|---|---|---|
| `newcomer-pad` | console action-RPG player, never a roguelike | deck | pad |
| `veteran-keys` | fifteen years of terminal NetHack | desktop | keys |
| `phone-touch` | casual phone gamer, short patience | phone | touch |
| `_smoke` | a neutral checker for the smoke | deck | pad |

Personas and scenarios are edited only on purpose, in their own commit, and reviewed: a change
here changes what every later run's findings can be compared with.
