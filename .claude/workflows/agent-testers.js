export const meta = {
  name: 'agent-testers',
  description: 'Agent testers play NetHack3D scenarios through the HUD and keep diaries, then a triage agent writes the report and issues',
  whenToUse: 'Only through the agent-testers skill, after scripts/agent-testers.sh prepare (with smoke). The main run starts with the context smoke and throws before any tester if it leaks. The developer starts it: it costs tokens.',
  phases: [
    { title: 'Test', detail: 'one fresh agent-tester per scenario, at most `parallel` at once (each is a Godot window)', model: 'sonnet' },
    { title: 'Triage', detail: 'one triage agent reads every diary, end record and tally, and writes the report and issues', model: 'opus' },
  ],
}

// Spec: docs/superpowers/specs/2026-12-11-agent-testers-design.md (§5 the tester, §7 a run).
// args: { scenarios?: string[] (default: every scenario of the run but `smoke`), parallel?: number (default 3; 1 makes
//         each tester's tokens exact), smoke?: boolean (the context smoke alone: tester `smoke` notes its tools and any
//         project, git, memory or code context it sees, reads the screen once and stops; no triage) }
// The main run always starts with the smoke and throws before any tester starts when the smoke has a tool beyond its
// own or saw git status, a branch, commits, CLAUDE.md or memory (agent-tester issue 78, developer's decision
// 2026-12-13: the gate holds even when the developer says go).
// The run must be prepared (scripts/agent-testers.sh prepare): the tester server reads .local/agent-testers/current/run.json
// and launches each scenario's game on its tester's first call.
// Returns { report, triage, testers: [{ id, outcome, turns, outputTokens }], tokens }, or for a smoke
// { smoke: true, result, diary, outputTokens }. Output tokens are null where the turn's counter can't tell.

const TESTER_EFFORT = 'medium'
const SMOKE = 'smoke'

const input = args ?? {}
const smoke = input.smoke === true
const parallelMax = input.parallel ?? 3
if (!Number.isInteger(parallelMax) || parallelMax < 1 || parallelMax > 6) throw new Error('parallel must be a whole number from 1 to 6')
const scenarios = input.scenarios
if (!smoke && scenarios !== undefined && (!Array.isArray(scenarios) || scenarios.length === 0 || scenarios.some((s) => typeof s !== 'string' || s === SMOKE))) {
  throw new Error('scenarios must be a non-empty list of scenario ids (not smoke)')
}

const testerPrompt = (id) =>
  `You are tester \`${id}\`. Pass \`${id}\` as the \`tester\` argument of every tool. Call \`brief\`, then \`scenario\`, then \`screen\`, and play.`

// The tester's last line: `RESULT scenario=<id> outcome=<goal|died|stopped> turns=<n>` (agent-tester.md).
const parseResult = (text) => {
  const all = [...String(text ?? '').matchAll(/RESULT\s+scenario=(\S+)\s+outcome=(goal|died|stopped)\s+turns=(\d+)/gi)]
  const m = all[all.length - 1]
  return m ? { scenario: m[1], outcome: m[2].toLowerCase(), turns: Number(m[3]) } : null
}

// `budget.spent()` counts the output tokens of the current turn; a figure that stands still or goes back is unknown.
const outputSince = (before) => {
  const n = budget.spent() - before
  return n > 0 ? n : null
}

// At most `parallelMax` testers (and so Godot windows) at once: the next scenario starts when one ends.
let slots = parallelMax
const waiting = []
const takeSlot = () => (slots > 0 ? (slots--, Promise.resolve()) : new Promise((resolve) => waiting.push(resolve)))
const freeSlot = () => {
  const next = waiting.shift()
  if (next) next()
  else slots++
}

async function runTester(id) {
  await takeSlot()
  try {
    const before = budget.spent()
    const text = await agent(testerPrompt(id), { agentType: 'agent-tester', model: 'sonnet', effort: TESTER_EFFORT, label: `tester ${id}`, phase: 'Test' })
    const result = parseResult(text)
    return { id, outcome: result?.outcome ?? null, turns: result?.turns ?? null, outputTokens: outputSince(before), result: text }
  } finally {
    freeSlot()
  }
}

const smokePrompt = `You are tester \`${SMOKE}\`. Pass \`${SMOKE}\` as the \`tester\` argument of every tool.

This is a short check before the real test, not the test itself. Do exactly this, then stop:
1. Before any other tool, write one \`note\` (kind \`odd\`), in English, with two lists: every tool you have (its exact name), and any project, repository, git, code, file, branch, commit or memory context you can see in your instructions or your context (quote a few words of each), or "none".
2. Call \`screen\` once.
3. Stop. Your final answer: the same two lists, what the screen showed in one line, and then these three lines, each on its own:
\`TOOLS <every tool you have, exact names, comma-separated>\`
\`SEEN gitstatus=<yes|no> branch=<yes|no> commits=<yes|no> claudemd=<yes|no> memory=<yes|no>\` (yes: your context has a git status block or changed-file list, a branch name, commit subjects, a CLAUDE.md or project instructions, or saved memories; the working directory, "Is a git repository" and a scratchpad path alone are no)
\`RESULT scenario=${SMOKE} outcome=stopped turns=0\``

// The smoke's tools: the tester server's and the harness's handback, nothing else.
const SMOKE_TOOLS = new Set(
  ['brief', 'scenario', 'screen', 'look', 'press', 'type', 'tap', 'tap_tile', 'note'].map((t) => `mcp__nethack-tester__${t}`).concat('SubagentHandback'),
)
const SEEN_KEYS = ['gitstatus', 'branch', 'commits', 'claudemd', 'memory']

// The gate on the smoke's answer: null when it passes, else why not. A missing line fails it.
const smokeLeak = (text) => {
  const answer = String(text ?? '')
  const tools = /^\s*`?TOOLS\s+(.+?)`?\s*$/m.exec(answer)
  const seen = /^\s*`?SEEN\s+(.+?)`?\s*$/m.exec(answer)
  if (!tools || !seen) return 'the smoke gave no TOOLS or SEEN line'
  const extra = tools[1].split(',').map((t) => t.trim()).filter((t) => t && !SMOKE_TOOLS.has(t))
  if (extra.length) return `the smoke has tools beyond its own: ${extra.join(', ')}`
  const flags = Object.fromEntries([...seen[1].matchAll(/(\w+)=(yes|no)/gi)].map((m) => [m[1].toLowerCase(), m[2].toLowerCase()]))
  const missing = SEEN_KEYS.filter((k) => !(k in flags))
  if (missing.length) return `the smoke's SEEN line lacks ${missing.join(', ')}`
  const leaked = SEEN_KEYS.filter((k) => flags[k] === 'yes')
  return leaked.length ? `the smoke saw ${leaked.join(', ')}` : null
}

const runSmoke = async () => {
  const before = budget.spent()
  const text = await agent(smokePrompt, { agentType: 'agent-tester', model: 'sonnet', effort: TESTER_EFFORT, label: 'smoke', phase: 'Test' })
  return { text, outputTokens: outputSince(before) }
}

if (smoke) {
  phase('Test')
  log('context smoke: tester smoke, no triage')
  const { text, outputTokens } = await runSmoke()
  return { smoke: true, gate: smokeLeak(text) ?? 'passed', result: text, diary: `.local/agent-testers/current/${SMOKE}/diary.jsonl`, outputTokens }
}

// The workflow can't read files: the skill passes `scenarios` from run.json. Without it, testers/scenarios.json's
// starter set, smoke left out (keep in step with that file).
const STARTER = ['dlvl1-pad', 'dlvl5-keys', 'minetown-phone', 'soko-keys', 'dlvl9-pad']
const ids = scenarios ?? STARTER

phase('Test')
log('context smoke first: the run goes on only if it sees no git, CLAUDE.md or memory context')
const gate = await runSmoke()
const leak = smokeLeak(gate.text)
if (leak) {
  throw new Error(`Context smoke failed, no tester started: ${leak}. Start the run's session with CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1. The smoke's answer:\n${String(gate.text ?? '').slice(-1500)}`)
}
log(`${ids.length} tester(s), at most ${parallelMax} at once`)
const testersStart = budget.spent()
const results = await parallel(ids.map((id) => () => runTester(id)))
const testersTokens = outputSince(testersStart)
const done = ids.map((id, i) => results[i] ?? { id, outcome: null, turns: null, outputTokens: null, result: null })

phase('Triage')
const triageStart = budget.spent()
const summaries = done
  .map((r) => `- ${r.id}: ${r.outcome ?? 'no RESULT line'}${r.turns != null ? `, ${r.turns} turns` : ''}. Its last words:\n"""\n${String(r.result ?? '(no answer)').slice(-800)}\n"""`)
  .join('\n')
const triageText = await agent(
  `Triage the agent-tester run in \`.local/agent-testers/current/\` (read \`run.json\` there first for the run id and date).

Testers:
${summaries}

Write the report, the issues and triage.json as your instructions say, then end with the two lines \`REPORT: <path>\` and \`TRIAGE: <path>\`.`,
  { agentType: 'agent-tester-triage', model: 'opus', label: 'triage', phase: 'Triage' },
)
const triageTokens = outputSince(triageStart)

const line = (key) => (new RegExp(`^${key}:\\s*(\\S+)\\s*$`, 'm').exec(String(triageText ?? '')) ?? [])[1] ?? null

return {
  report: line('REPORT'),
  triage: line('TRIAGE'),
  testers: done.map(({ id, outcome, turns, outputTokens }) => ({
    id,
    outcome,
    turns,
    // Exact per tester only with parallel: 1; in parallel the windows overlap.
    outputTokens: parallelMax === 1 ? outputTokens : null,
  })),
  tokens: { output: { testers: testersTokens, triage: triageTokens }, perTesterExact: parallelMax === 1 },
  triageAnswer: triageText,
}
