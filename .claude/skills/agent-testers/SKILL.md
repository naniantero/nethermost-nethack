---
name: agent-testers
description: Use when the developer asks to run the agent testers ("aja agenttitestaajat", "agenttitestaus", "testaajat", "agenttitestaus savutesti"), LLM players with personas who play seeded NetHack3D scenarios through the HUD and keep a diary, or wants their report compared with the previous run. Prepares a frozen build, runs the agent-testers workflow (testers, then triage), tears the games down, publishes an HTML summary and commits the report and issues.
---

# Running the agent testers

Spec: `docs/superpowers/specs/2026-12-11-agent-testers-design.md`. LLM testers, each playing a
persona from `testers/personas/` on its device (Steam Deck pad, desktop keys, phone touch), play a
scenario from `testers/scenarios.json` through the real HUD: they read it as text and drive it with
synthetic input over a debug port. They know nothing of the code. A triage agent then merges their
notes into `reports/agent-testers/<date>.md` (bugs, clunky with fix proposals, taste,
NetHack-not-ours, missing models), files or updates `.scratch/agent-testers/issues/`, and writes
`.local/agent-testers/<runId>/triage.json`, which becomes the HTML.

Pieces: `scripts/agent-testers.sh` (prepare, probe, down), `game/Testers/` (the runner and the
port), `dotnet/NetHack3D.Testers` (the testers' MCP server), `.claude/workflows/agent-testers.js`
(the run), `.claude/agents/agent-tester.md` and `.claude/agents/agent-tester-triage.md` (the
agents), `build-summary.mjs` here (the page).

## Cost: the developer starts it

A run costs many tokens (testers on Sonnet, triage on Opus) and opens a Godot window per tester.
Run it only when the developer asks for it, never as a side step of other work. Defaults: every
scenario but `smoke`, three at a time. Until the developer has seen what one tester costs, run
with `parallel: 1` so each tester's tokens are exact.

The developer's words to the args:
- "kaikki" → every scenario of the run (the default)
- a scenario id or a persona (newcomer, veteran, phone) → those scenarios only
- "yksi kerrallaan" → `parallel: 1`
- "savutesti" / "nopea kokeilu" → only the context smoke (step 3), no real run

Don't ask about what they didn't mention.

## The session

A run needs a session of its own, started with git's context left out. A normal session gets a
`gitStatus` block (branch, changed files, recent commit subjects): if a tester inherits it, it
learns what was just changed in the game. If this session was not started that way (the
developer didn't say so, or the context above has a `gitStatus` block), stop before step 1 and
give the developer the command, in CLAUDE.md's format:

👉 Start a fresh session for the run, then ask for it there ("aja agenttitestaajat"):

```sh
cd /Users/janimatkala/dev/nethack && CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1 claude
```

The smoke (step 3, enforced by the workflow) checks on every run that `CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1` keeps
`gitStatus` out of the testers and that a workflow's `agent({agentType})` honours the agent
definition's `omitClaudeMd` and `tools` (both held on 2026-12-12).

Never spawn an `agent-tester` with the Agent tool: testers run only through the workflow,
against a prepared run.

## Steps

0. **The agent types exist.** `agent-tester` and `agent-tester-triage` must be in the Agent
   tool's list of agent types. A session started before those files existed doesn't have them:
   then stop and 👉 ask the developer to restart the session (with the command above).
1. **Prepare** from the repo root. It waits until no Godot runs (other sessions' suites and bench),
   builds, clones `game/` into the run folder (the frozen build every tester's Godot runs from, so
   other sessions may keep building), and writes `run.json`:

   ```sh
   RUN=$(scripts/agent-testers.sh prepare smoke <ids…>); echo "$RUN"
   ```

   With no ids it prepares every scenario but `smoke`; name `smoke` too when the smoke runs first
   (it always does). Keep the run id: `down` removes the `current` link.
2. **Read the scenario ids** from `.local/agent-testers/$RUN/run.json` (`scenarios[].id`, `smoke`
   left out): the workflow's `scenarios` arg.
3. **The context smoke, the workflow's gate:** the main run (step 4) starts with tester `smoke` and
   throws before any tester starts unless the smoke passes (agent-tester issue 78, developer's
   decision 2026-12-13). Its last lines are `TOOLS …` and `SEEN gitstatus= branch= commits=
   claudemd= memory=`; it passes only when its tools are exactly the `mcp__nethack-tester__*` ones
   (brief, scenario, screen, look, press, type, tap, tap_tile, note) plus the harness's
   `SubagentHandback`, and every SEEN flag is `no`. Allowed, as the harness gives every subagent
   (accepted 2026-12-12, run 20261212-135733): the environment block (working directory, "Is a git
   repository", scratchpad path) and other MCP servers' instructions without their tools. The gate
   holds even when the developer says go: don't work round it (no editing the workflow, no running
   testers another way); start the session as "The session" says and run again. A failed gate is
   a ❌ with the error's lists; step 6 still runs. The smoke alone ("savutesti"): run the workflow
   with `{"smoke": true}`; it returns the answer and `gate` (`passed` or why not), with no testers
   and no triage. Then also read `.local/agent-testers/$RUN/smoke/diary.jsonl` and check its screen
   showed the game's HUD; tear down (step 6) and report.
4. **Run the workflow** `agent-testers` with `{"scenarios": [<ids from step 2>], "parallel": 3}`
   (or the developer's args). Wait for it to finish. Each scenario's tester launches its game on
   its first call; the game ends itself at the goal, on death or at the time limit. It returns
   `report`, `triage`, each tester's `outcome`, `turns` and `outputTokens`, and the output tokens
   of the testers and the triage.
5. **Save its return value** to `.local/agent-testers/$RUN/workflow.json` (the Write tool).
6. **Always tear down**, also when any step above failed or was stopped:

   ```sh
   scripts/agent-testers.sh down "$RUN"
   ```

   It must print "no tester games left". It stops only the run's own games, by their pid files.
7. **Build the page:**

   ```sh
   node .claude/skills/agent-testers/build-summary.mjs --json ".local/agent-testers/$RUN/triage.json" \
     --workflow ".local/agent-testers/$RUN/workflow.json"
   ```

   It writes `.local/agent-testers/$RUN/summary.html` and prints a `{"files": {...}}` line: the
   screenshots the page shows.
8. **Publish it** as an artifact: the page, with the printed files map (published path → source),
   icon `clipboard`, and a one-sentence description. Read `triage.json` before publishing: the
   page is built from it.
9. **Commit the report and the issues only**: `reports/agent-testers/<date>.md` and
   `.scratch/agent-testers/` (`git add` those paths, nothing else), straight to main:
   `Testers: agent-tester report <date>`. No push (there is no remote).
10. **Report to the developer** in CLAUDE.md's format (English, short): each tester's outcome and
    turns, returned findings first, then the three or four largest new findings in plain words
    (bugs first), the missing models (new ones), what changed since the previous run, the output
    tokens per tester (or the total when run in parallel), the artifact link. A fix that needs the
    developer's call is a ❓. End with a ready prompt for fixing the findings in a fresh session
    (a normal session, git context on), written to the handoff file as CLAUDE.md says: the
    report's path, `triage.json`, the issue files to fix, the ❓ decisions still open. Fixing never
    happens in the run's session.

## A run that goes wrong

- `prepare` fails: read its output (the builds print their errors) and report.
- A scenario's game fails to start: its `godot.log` and `setup.log` in the run folder say why;
  the tester gets "The game has ended" with outcome `error`, and triage reports it as a bug.
- The triage didn't print its paths: look for `.local/agent-testers/$RUN/triage.json` and the
  newest `reports/agent-testers/*.md`; without `triage.json` there is no page, so report that.
- Stopped halfway: step 6 still runs.

## Never

- Give a tester more tools than its definition has, or tell it about the code or the spec: an
  informed tester explains oddities away (the spec's anti-goals).
- Change a persona or a scenario to change a run's result. They are edited only on purpose and
  reviewed (`testers/README.md`).
- Leave a tester game running, or run two runs at once (they share ports from 47300).
- Stop a process the run didn't start: `down` kills only the run's pid files' processes.
