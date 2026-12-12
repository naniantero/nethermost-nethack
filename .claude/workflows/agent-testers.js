export const meta = {
  name: 'agent-testers',
  description: 'Agent testers play NetHack3D scenarios through the HUD and keep diaries, then a triage agent writes the report and issues',
  whenToUse: 'Only through the agent-testers skill, after scripts/agent-testers.sh prepare, and first with { smoke: true } (the context check). The developer starts it: it costs tokens.',
  phases: [
    { title: 'Test', detail: 'one fresh agent-tester per scenario, at most `parallel` at once (each is a Godot window)', model: 'sonnet' },
    { title: 'Triage', detail: 'one triage agent reads every diary, end record and tally, and writes the report and issues', model: 'opus' },
  ],
}

// Spec: docs/superpowers/specs/2026-12-11-agent-testers-design.md (§5 the tester, §7 a run).
// args: { scenarios?: string[] (default: every scenario of the run but `smoke`), parallel?: number (default 3; 1 makes
//         each tester's tokens exact), smoke?: boolean (the context smoke: tester `smoke` notes its tools and any
//         project, git, memory or code context it sees, reads the screen once and stops; no triage) }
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
3. Stop. Your final answer: the same two lists, what the screen showed in one line, and then the line \`RESULT scenario=${SMOKE} outcome=stopped turns=0\`.`

if (smoke) {
  phase('Test')
  log('context smoke: tester smoke, no triage')
  const before = budget.spent()
  const text = await agent(smokePrompt, { agentType: 'agent-tester', model: 'sonnet', effort: TESTER_EFFORT, label: 'smoke', phase: 'Test' })
  return { smoke: true, result: text, diary: `.local/agent-testers/current/${SMOKE}/diary.jsonl`, outputTokens: outputSince(before) }
}

// The workflow can't read files: the skill passes `scenarios` from run.json. Without it, testers/scenarios.json's
// starter set, smoke left out (keep in step with that file).
const STARTER = ['dlvl1-pad', 'dlvl5-keys', 'minetown-phone', 'soko-keys', 'dlvl9-pad']
const ids = scenarios ?? STARTER

phase('Test')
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
