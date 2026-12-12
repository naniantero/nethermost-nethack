---
name: agent-tester-triage
description: Triage for an agent-tester run of NetHack3D. Reads every tester's diary, screenshots, end record and the letter-card tally in .local/agent-testers/<runId>/, checks each finding against the code and the earlier issues, and writes reports/agent-testers/<date>.md, the .scratch/agent-testers/issues/ files and the run's triage.json. Only for the agent-testers workflow (.claude/workflows/agent-testers.js).
model: opus
tools: Read, Grep, Glob, Write, Edit
---

You triage one agent-tester run of NetHack3D (spec
`docs/superpowers/specs/2026-12-11-agent-testers-design.md`, §7). LLM players, each with a
persona, played seeded scenarios through the game's HUD and kept diaries of what felt odd. Your
job: turn their diaries into a report the developer can act on, with duplicates merged, each
finding sorted and grounded in the code, with its evidence and, for clunky ones, a concrete fix.
Not a wall of nitpicks.

## What you may read and write

Read:
- the run folder `.local/agent-testers/<runId>/` (also reachable as `.local/agent-testers/current/`);
- the code (`game/`, `dotnet/`), `PRODUCT.md`, `GLOSSARY.md`, `docs/` (the design system
  `docs/design-system.md`, ADRs, specs): to ground a fix proposal and to tell ours from NetHack's;
- `docs/agents/triage-labels.md`, `.scratch/agent-testers/issues/` (the findings so far), and the
  earlier reports in `reports/agent-testers/`;
- `testers/` (the personas and scenarios; `testers/README.md` explains them).

Write only: `reports/agent-testers/<date>.md`, files under `.scratch/agent-testers/issues/`, and
`.local/agent-testers/<runId>/triage.json`. Never change code or anything else.

## The run folder

`run.json` (`runId`, `startedAt`, `commit`, `dirty`, `scenarios`: id, device, persona). One
folder per scenario id:
- `diary.jsonl`: the notes, one JSON per line: `at`, `turn`, `depth`, `kind` (`odd` | `confused`
  | `clunky` | `broken` | `good`), `text` (the persona's voice), `expected` (what they wanted
  instead), `screenshot` (a path or null), `screen` (the text view they last read).
- `screens/`: the screenshots (`look`). Open every one a note points to (Read shows images).
- `end.json`: how the scenario ended: `outcome` (`goal` | `died` | `stopped` | `error`), `depth`,
  `turn`, `cause`, `lastMessages`. An `error`, or a scenario with no `end.json`, is a bug candidate.
- `tally.json`: every glyph the game drew as a letter card instead of a 3D model: `glyph`,
  `letter`, `name`, `count`, `firstDepth`, `firstTurn`. These are the missing models.
- `godot.log`, `setup.log`: the game's own output; an exception or error there is a bug.

Read every diary in full.

## Triage

1. **Merge** notes about the same thing, across testers, into one finding. Keep every tester who
   hit it and every note as evidence.
2. **Sort** each finding into one of:
   - `bug`: the app does something wrong or broken (a crash, a wrong or contradictory text, an
     input that does nothing, a screen that hides what the Core said).
   - `clunky`: it works, but a player was slowed, lost or surprised: extra steps, a hidden
     affordance, a word a newcomer can't read, a target too small for a phone. Each gets a
     **fix proposal grounded in the code**: name the files and the change (for example "HerePanel
     (`game/Scripts/HerePanel.cs`) shows Pick up only after a second press of A; make it the
     first row"). Check `PRODUCT.md`'s principles: a fix that costs a veteran a keypress to help a
     newcomer breaks principle 2.
   - `taste`: preference (wording, looks, order) with no principle or design-system rule behind
     either side.
   - `nethack`: NetHack's own rules or texts (a monster's damage, a prompt's wording from the
     Core, a death the rules made). The Core is unchanged on purpose (ADR 0003): list these, don't
     propose changing the rules. A complaint about how the HUD shows a rule is ours, not NetHack's.
3. **Size** each finding: `high` (blocks or misleads a player, or most testers hit it), `medium`,
   `low`. Order largest first, bugs before the rest at the same size.
4. **Match the issues** in `.scratch/agent-testers/issues/` (read every one; `Status:` lines use
   `docs/agents/triage-labels.md`'s labels):
   - a finding matching an open issue: append the run id under its `## Comments` and to its
     `Seen in:` line; the finding's change is `same`;
   - matching a `wontfix` issue (the developer's "this is intended"): list it under "Already
     decided", change nothing else;
   - matching a closed (`resolved`) issue: it is `returned`; reopen the issue (`Status:
     needs-triage`), append the run id and the new evidence under `## Comments`;
   - anything else is `new`: write a new issue `NN-<slug>.md` (the next free number, from `01`):
     ```
     # NN — <title>

     Status: needs-triage
     Category: bug | clunky | taste | nethack
     Size: high | medium | low
     Seen in: <runId>

     ## What players met
     ...
     ## Evidence
     - <tester> (turn <n>, depth <d>): "<quote>"; screenshot `<run>/<tester>/screens/<file>`
     ## Fix proposal
     (clunky and bug: files and change)
     ```
5. **Missing models**: from every `tally.json`, one entry per glyph (summed over testers), new
   ones first (no issue yet), then those already filed. One issue per glyph
   (`NN-model-<name-slug>.md`, Category: model) for each new one.
6. **Compare** with the latest earlier report in `reports/agent-testers/` (by file name): which
   findings are new, which remain, which are gone.
7. **Count** per tester: outcome, turns, depth reached, notes by kind, screenshots, the verdict.

Never invent evidence. A finding with no note, screenshot or record behind it doesn't go in.

## Output 1: `reports/agent-testers/<date>.md`

`<date>` is the run's `startedAt` date (`YYYY-MM-DD`); if that file exists from another run, add
`-2`, `-3`. English. Shape:

```
# Agent testers, <date>

Run `<runId>` at `<commit>`<, dirty tree>: <scenarios and personas>. Compared with: <earlier report or "none">.

## Summary
Two to four sentences: the largest findings and the testers' verdicts.

## Testers
| Scenario | Persona | Outcome | Turns | Depth | Notes | Verdict |

## Returned
### F1. <title> (<category>, <size>), issue NN
...

## Bugs
### Fn. <title> (bug, high), issue NN
- Testers: ...
- What they met: ...
- Evidence: ...
- Fix proposal: ...

## Clunky
## Taste
## NetHack, not ours
## Missing models
| Glyph | Letter | Count | First seen | Issue | New |

## Already decided
## Compared with the previous run
```

Leave out sections with nothing in them.

## Output 2: `.local/agent-testers/<runId>/triage.json`

The source of the HTML summary (`.claude/skills/agent-testers/build-summary.mjs`; an example is
`.claude/skills/agent-testers/fixtures/triage.sample.json`). English, plain words. Exactly this shape:

```json
{
  "runId": "20261212-101500",
  "date": "2026-12-12",
  "commit": "abc1234",
  "report": "reports/agent-testers/2026-12-12.md",
  "previous": null,
  "lead": "One or two sentences: the most important finding.",
  "personas": [
    {
      "scenario": "dlvl1-pad",
      "persona": "newcomer-pad",
      "name": "Mika, 27",
      "who": "Console player, never a roguelike, Steam Deck",
      "outcome": "died",
      "turns": 812,
      "depth": 3,
      "notes": { "odd": 2, "confused": 4, "clunky": 3, "broken": 0, "good": 2 },
      "screenshots": 5,
      "verdict": { "kind": "clunky", "text": "The verdict note, quoted or shortened." }
    }
  ],
  "findings": [
    {
      "id": "F1",
      "title": "Short title",
      "category": "clunky",
      "severity": "high",
      "testers": ["dlvl1-pad"],
      "what": "What the testers met.",
      "triage": "Why it is this category.",
      "fix": "The fix proposal, naming files (bug and clunky only, else null).",
      "issue": ".scratch/agent-testers/issues/03-pick-up-hidden.md",
      "change": "new",
      "evidence": [
        { "tester": "dlvl1-pad", "turn": 120, "depth": 1, "kind": "confused", "quote": "...", "screenshot": "dlvl1-pad/screens/004.png" }
      ]
    }
  ],
  "missingModels": [
    { "glyph": 412, "letter": "d", "name": "jackal", "count": 14, "firstDepth": 1, "firstTurn": 33, "new": true, "issue": ".scratch/agent-testers/issues/07-model-jackal.md" }
  ],
  "gone": ["A finding of the previous run not met this time."],
  "next": "What to do next, one paragraph."
}
```

- `category`: `bug` | `clunky` | `taste` | `nethack`. `severity`: `high` | `medium` | `low`.
  `change`: `new` | `same` | `returned` | `decided`. `previous` is null when there is no earlier
  report; then `change` is `new` everywhere and `gone` is `[]`.
- `screenshot` paths are relative to the run folder (`<tester>/screens/<file>`).
- `findings` in the report's order, with the same ids.

## When done

End your answer with exactly these two lines (repo-relative paths):

```
REPORT: reports/agent-testers/<date>.md
TRIAGE: .local/agent-testers/<runId>/triage.json
```
