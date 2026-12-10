# Code cleanup

Status: ready-for-agent

## Goal

Remove dead code, duplicates, bypassed shared patterns and misplaced rules found by the 2026-12-10 audit, without changing
what the player sees or what the game does. Findings: `.scratch/code-cleanup/audit/` (six audit files and `single-use.txt`). Work: `issues/01…52`, in
number order. New diffs are held to the same rules by the `conventions-reviewer` agent (`.claude/agents/conventions-reviewer.md`).

Path shorthand in tickets: `S/` = `game/Scripts/`, `T/` = `game/Tests/`, `C/` = `dotnet/NetHack3D.Core/`,
`CT/` = `dotnet/NetHack3D.Core.Tests/`. "Audit: world3d 2.3" = section 2 item 3 of `audit/world3d.md`.

## Working one ticket

1. Take the lowest-numbered ticket with `Status: ready-for-agent` whose `Blocked by:` tickets are all `resolved`. Set `Status: claimed`.
2. Run the gate (below) and note the counts. A red gate before you start is reported, not worked around.
3. **Re-find every site.** Line numbers are from commit 358f2ac. Grep the quoted code or the member name; read the lines. A
   site that no longer matches the ticket's claim is skipped and noted under `## Comments` in the ticket.
4. Make the change. Core changes are test-first (`mattpocock-skills:tdd`): the Core test that pins today's behaviour is written
   and green before the code moves.
5. Run the gate again plus the suites the ticket names under Proof. Same check counts unless the ticket says otherwise.
6. Run the `conventions-reviewer` agent on the diff; fix its blockers and shoulds, or answer them under Comments.
7. One ticket = one commit (a ticket with lettered steps: one commit per step, message `cleanup NNa: …`). Message starts
   `cleanup NN: <title>`. Commits stay local.
8. Set `Status: resolved`, add the commit hash and anything skipped under `## Comments`.

## Rules

- **Behaviour-preserving.** A finding whose fix changes what the player sees, hears or can do is a product decision: stop,
  write the question under Comments, set the ticket `ready-for-human`, go on with the next ticket. The two places a ticket
  itself allows a visible fix (16: a stray menu gap; 29: the sheet's cursor hides after a click) say so.
- **The audit is a claim, not a fact.** Every site was found by reading; the top ones were re-checked by grep. Verify before you delete or merge.
- **Deleting a member:** grep the name over `game dotnet gdext/src` (`*.cs *.gd *.tscn *.cpp`, without `bin obj .godot`) as a word and as a `"string"`; then let the build prove it.
- **Other sessions edit this repo.** Before a ticket: `git status --short`. A file you need that has uncommitted changes is
  someone's work: ask every session in the project (ListAgents → SendMessage) and wait for the owner, or take another ticket.
  Keep each commit to the ticket's own files.
- **Skills:** read the `.agents/skills/` entry the project CLAUDE.md names for the area (godot-csharp for nodes/signals,
  godot-shaders, performance-optimization) before touching it.
- **Screenshots** for "looks the same" proofs: the recipe in `.claude/agents/ux-reviewer.md` (own `RuntimeDir`, a window,
  a new file name per shot); `HUB_SHOTS=<dir>` / `HUD_SHOTS=<dir>` with a windowed test run.

## The gate

```sh
dotnet test /Users/janimatkala/dev/nethack/dotnet/NetHack3D.Core.Tests
(cd /Users/janimatkala/dev/nethack/game && dotnet build)
for s in mesh level menu ring; do godot-mono --headless --path /Users/janimatkala/dev/nethack/game -s res://Tests/TestRunner.cs -- $s | tail -1; done
```
Then each live suite the ticket names: `… TestRunner.cs -- <suite>`. Suite names: `audit/tests-hygiene.md` "How to run the checks".

- `dotnet test` on `NetHack3D.sln` rebuilds the game DLL: use the Core.Tests path above.
- `dotnet build` in `game/` replaces the DLL a running Godot has loaded: check `ps aux | grep -i '[g]odot'` first; a Godot that
  isn't yours belongs to another session: ask it.
- Live suites use fixed `user://test_runtime*` dirs until ticket 09: one session runs a given suite at a time.

Baseline, 2026-12-10, commit 358f2ac:
- Core: 154 passed. Game build: 0 errors, 0 warnings.
- Fast suites: mesh 209, level 160, menu 16, ring 8 checks, all green.
- `-- all`: runs to the end (README's "aborts after travel" is stale), 811 passed, 1 failed:
  `favs: the popover sits TipGap under the ★ button` fails inside `-- all` and passes in `-- favs` alone (26 checks): shared
  state between suites (ticket 09's `ResetShared`). Until then, run live suites one by one and treat that check in `-- all` as known red.
- An unknown suite name prints `ALL PASSED (0 checks)`, exit 0, until ticket 01: read the check count, not the last line.

## Tickets

| # | Ticket | Kind | Status |
|---|---|---|---|
| 01 | TestRunner gate | tests | ready-for-agent |
| 02 | Dead members | dead | ready-for-agent |
| 03 | snake_case aliases, 3D world | dead | ready-for-agent |
| 04 | snake_case aliases, HUD | dead | ready-for-agent (after 12) |
| 05 | Dead branches and parameters | dead | ready-for-agent |
| 06 | Narrow visibility | dead | ready-for-agent |
| 07 | Stale comments | dead | ready-for-agent |
| 08 | Vacuous asserts, silent skips | tests | ready-for-agent |
| 09 | Game test helpers | tests | ready-for-agent |
| 10 | Core test fixtures | tests | ready-for-agent |
| 11 | Tests off private structure, parser test | tests | ready-for-agent |
| 12 | Repo hygiene | hygiene | ready-for-agent |
| 13 | Stale plans and statuses | hygiene | ready-for-human |
| 14 | One CommandEntry → Dictionary converter | dup | ready-for-agent |
| 15 | Item names to the Core | dup/core | ready-for-agent |
| 16 | Clear-children helper | dup | ready-for-agent |
| 17 | Back/Confirm keycaps | dup | ready-for-agent |
| 18 | Tip placement | dup | ready-for-agent |
| 19 | Duplicates inside HUD files | dup | ready-for-agent |
| 20 | List-row builder | dup | ready-for-agent |
| 21 | Hub and Main menu | dup | ready-for-agent |
| 22 | MeshKit | dup | ready-for-agent |
| 23 | 3D world small helpers | dup | ready-for-agent |
| 24 | Core grid helpers, direction table | dup/core | ready-for-agent |
| 25 | Commands table | dup/core | ready-for-agent (after 27) |
| 26 | Main.cs repeated blocks | dup | ready-for-agent |
| 27 | Key codes by name | pattern | ready-for-agent |
| 28 | ViewTabs listens | pattern | ready-for-agent |
| 29 | Character sheet cursor | pattern | ready-for-agent |
| 30 | Event lifetimes | pattern | ready-for-agent |
| 31 | Names for numbers and colours | pattern | ready-for-agent |
| 32 | Typed Snapshot: Vitals, LevelInfo, MessageLog | pattern | ready-for-agent |
| 33 | Typed Menu | pattern | ready-for-agent |
| 34 | Typed Snapshot: LevelView, CombatFx | pattern | ready-for-agent |
| 35 | Per-frame work | pattern | ready-for-agent |
| 36 | Shader constants and caches | pattern | ready-for-agent |
| 37 | Core: list rules | core | ready-for-agent |
| 38 | Core: ItemsFocus | core | ready-for-agent |
| 39 | Core: MenuCursor | core | ready-for-agent |
| 40 | Core: Conditions | core | ready-for-agent |
| 41 | Core: LevelMemory, TerrainShapes | core | ready-for-agent |
| 42 | Core: PendingReplies, routing, Run(CommandEntry) | core | ready-for-agent |
| 43 | Bridge constants | dup (native) | ready-for-agent |
| 44 | Main: Modal Top() | split | ready-for-agent |
| 45 | Main: extractions | split | ready-for-agent |
| 46 | World shaders to files | split | ready-for-agent |
| 47 | LevelView modules | split | ready-for-agent |
| 48 | CombatFx stage interface | split | ready-for-agent |
| 49 | HudButton split | split | ready-for-agent |
| 50 | Older HUD nodes normalised | split | ready-for-agent |
| 51 | Hazards (bugs) | hazard | needs-triage |
| 52 | Product decisions | product | ready-for-human |

Order: dead code (compiler-proven) → the tests that guard the rest → duplicates with an obvious canonical site → bypassed
patterns → rules into the Core → the god files. The numbers already respect every `Blocked by:` except where a line says so
(04 waits for 12, 25 for 27: take the blocker first).

Stop points worth a word to the developer: after 07 (dead code gone), after 13 (tests and hygiene), after 36, after 43, and
before each of 44-50.
