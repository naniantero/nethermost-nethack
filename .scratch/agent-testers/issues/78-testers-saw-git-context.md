# 78 — The testers saw the project's git context, and the run went on

Status: done
Category: bug
Size: high
Seen in: 20261212-231038

## What players met
Not a player: the tester harness. The context smoke, which runs first, wrote that it sees a gitStatus block: the branch,
the changed file and recent commit subjects, and the git user's name. The skill (`.claude/skills/agent-testers/SKILL.md`,
step 3) says the smoke passes only when the tester sees no gitStatus, and that the run stops otherwise. The run went on
with all five scenarios. Every tester is the same agent type as the smoke, so each one could read what was just changed
(for example "Import hub icons at 3× display resolution for iPhone"). The spec wants blind testers: an informed tester
explains oddities away (`testers/README.md`). No diary this run shows a tester using it, but the run's findings can't be
called blind.

The triage of this run also had a gitStatus block in its context, which fits a run session started without
`CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1` (the skill's "The session").

## Evidence
- smoke (turn 1, depth 1, odd): "Project/repo/git/code/memory context visible: gitStatus snapshot (branch \"main\", \"?? game/Scripts/NodePool.cs.uid\", recent commits such as \"Import hub icons at 3x display resolution for iPhone\"), working directory /Users/janimatkala/dev/nethack, git user name present, scratchpad directory note."
- `run.json`: all five scenarios ran after the smoke.

## Fix proposal
Make the smoke a gate the workflow enforces, not a step the run's session reads by eye.
`.claude/workflows/agent-testers.js`: in the main run (not `smoke: true`), run the smoke prompt first and throw before any
tester starts when its answer names a gitStatus, a branch, commit subjects, CLAUDE.md or memory (the same lists SKILL.md
step 3 checks). Or have the skill refuse step 4 unless the smoke's diary note says no such context. Rerun the run's
scenarios from a session started with `CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1` before trusting its comparisons.

## Note from the run's session
The developer chose this on 2026-12-12: told the session needed `CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1`, they said to
run anyway. So the run going on wasn't a missed gate. Whether the gate should be enforced (and override such a choice)
is the developer's call.

### Decision (developer, 2026-12-13)
Enforce the gate: the workflow refuses the main run when the smoke sees gitStatus, branch, commit subjects, CLAUDE.md or
memory, even if the developer says go. Build it as the fix proposal says.

## Comments

2026-12-13: done. `.claude/workflows/agent-testers.js`: the main run starts with the smoke, which ends in `TOOLS …` and
`SEEN gitstatus= branch= commits= claudemd= memory=` lines; `smokeLeak` throws before any tester starts on a tool beyond
the tester's own, any `yes`, or a missing line. `{smoke: true}` alone returns `gate` too. SKILL.md step 3 and the spec
follow. Checked the parser on clean, leaking, extra-tool and missing-line answers; not yet in a real run.
