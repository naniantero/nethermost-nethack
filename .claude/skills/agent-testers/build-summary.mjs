#!/usr/bin/env node
// Builds the agent testers' HTML summary from the triage agent's triage.json
// (shape: .claude/agents/agent-tester-triage.md; example: fixtures/triage.sample.json):
//
//   node .claude/skills/agent-testers/build-summary.mjs --json .local/agent-testers/<runId>/triage.json \
//     [--workflow .local/agent-testers/<runId>/workflow.json] [--out <file>]
//
// The page is an artifact page (the skill publishes it): no document skeleton, colour tokens for light and dark,
// phone width, nothing external but Google Fonts. Screenshot paths in the JSON are relative to its folder (the run
// folder); the page links them relative to itself, so the default --out (summary.html beside the JSON) is the one
// to publish. `--workflow` is the agent-testers workflow's return value saved as JSON: it adds the output tokens.
// Prints the page's path, then a JSON line `{"files": {...}}`: the screenshots that exist, as the artifact's files map.
// Adapted from ../sali's build-summary.mjs: testers by scenario and persona, outcomes, missing models; English labels.
import { existsSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, isAbsolute, join, relative, resolve, sep } from "node:path";

const args = process.argv.slice(2);
const arg = (name) => {
  const i = args.indexOf(name);
  return i === -1 ? null : (args[i + 1] ?? null);
};
const jsonPath = arg("--json");
if (!jsonPath) {
  console.error("usage: build-summary.mjs --json <triage.json> [--workflow <file>] [--out <file>]");
  process.exit(1);
}
const read = (path) => JSON.parse(readFileSync(path, "utf8"));
const data = read(jsonPath);
const workflow = arg("--workflow") ? read(arg("--workflow")) : null;
const runDir = resolve(dirname(jsonPath));
const out = resolve(arg("--out") ?? join(runDir, "summary.html"));
const outDir = dirname(out);

for (const key of ["runId", "date", "personas", "findings"]) {
  if (data[key] === undefined) {
    console.error(`triage.json: missing "${key}"`);
    process.exit(1);
  }
}

const esc = (s) => String(s ?? "").replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
const num = (n) => (typeof n === "number" ? n.toLocaleString("en-GB") : "–");

const CATEGORY = {
  bug: { title: "Bugs", intro: "The game does something wrong or broken." },
  clunky: { title: "Clunky", intro: "It works, but a player was slowed, lost or surprised. Each has a fix proposal." },
  taste: { title: "Taste", intro: "Preferences with no principle or design rule on either side." },
  nethack: { title: "NetHack, not ours", intro: "NetHack's own rules and texts: the Core is unchanged on purpose." },
};
const SEVERITY = { high: "High", medium: "Medium", low: "Low" };
const KIND = { odd: "odd", confused: "confused", clunky: "clunky", broken: "broken", good: "good" };
const OUTCOME = { goal: "Reached the goal", died: "Died", stopped: "Time ran out", error: "Game failed" };
const CHANGE = { new: "New", same: "Again", returned: "Returned", decided: "Decided" };

// Screenshots: relative to the run folder in the JSON; an absolute path under it is made relative.
const files = {};
const shot = (path) => {
  if (!path) return "";
  const abs = isAbsolute(path) ? path : join(runDir, path);
  const rel = relative(outDir, abs).split(sep).join("/");
  if (!existsSync(abs)) return `<p class="missing">Screenshot not found: <code>${esc(path)}</code></p>`;
  if (!rel.startsWith("..")) files[rel] = abs;
  return `<a class="shot" href="${esc(rel)}"><img src="${esc(rel)}" alt="Screenshot: ${esc(path)}"></a>`;
};

const tokensOf = (id) => workflow?.testers?.find((t) => t.id === id)?.outputTokens ?? null;

const testerCard = (t) => {
  const notes = t.notes ?? {};
  const total = Object.values(notes).reduce((a, b) => a + (Number(b) || 0), 0);
  const tokens = tokensOf(t.scenario);
  const verdict = t.verdict
    ? `<blockquote class="verdict ${t.verdict.kind === "good" ? "pos" : "neg"}"><span class="pill">${t.verdict.kind === "good" ? "Would keep playing" : "Not convinced"}</span> ${esc(t.verdict.text)}</blockquote>`
    : `<p class="verdict none">No verdict.</p>`;
  return `
    <article class="tester">
      <header>
        <h3>${esc(t.name ?? t.persona)}</h3>
        <p class="who">${esc(t.who ?? "")} · <code>${esc(t.scenario)}</code></p>
      </header>
      <dl class="stats">
        <div><dt>Outcome</dt><dd>${esc(OUTCOME[t.outcome] ?? t.outcome ?? "–")}${t.outcome === "error" ? ' <span class="flag">!</span>' : ""}</dd></div>
        <div><dt>Turns</dt><dd>${num(t.turns)}</dd></div>
        <div><dt>Depth reached</dt><dd>${num(t.depth)}</dd></div>
        <div><dt>Notes</dt><dd>${num(total)}</dd></div>
        <div><dt>Screenshots</dt><dd>${num(t.screenshots)}</dd></div>
        ${tokens === null ? "" : `<div><dt>Output tokens</dt><dd>${num(tokens)}</dd></div>`}
      </dl>
      <p class="kinds">${Object.entries(KIND)
        .filter(([k]) => notes[k])
        .map(([k, label]) => `<span class="kind k-${k}">${esc(label)} ${num(notes[k])}</span>`)
        .join(" ")}</p>
      ${verdict}
    </article>`;
};

const evidence = (e) => `
  <li>
    <p class="when">${esc(e.tester)}${e.turn != null ? ` · turn ${num(e.turn)}` : ""}${e.depth != null ? ` · depth ${num(e.depth)}` : ""}${e.kind ? ` · ${esc(KIND[e.kind] ?? e.kind)}` : ""}</p>
    ${e.quote ? `<blockquote>${esc(e.quote)}</blockquote>` : ""}
    ${shot(e.screenshot)}
  </li>`;

const finding = (f) => {
  const ev = f.evidence ?? [];
  return `
  <article class="finding sev-${esc(f.severity)} cat-${esc(f.category)}" id="${esc(f.id)}">
    <header>
      <p class="tags">
        <span class="id">${esc(f.id)}</span>
        <span class="pill sev">${esc(SEVERITY[f.severity] ?? f.severity)}</span>
        ${f.change ? `<span class="pill change ch-${esc(f.change)}">${esc(CHANGE[f.change] ?? f.change)}</span>` : ""}
      </p>
      <h3>${esc(f.title)}</h3>
      <p class="who">${(f.testers ?? []).map((t) => `<span class="tchip">${esc(t)}</span>`).join(" ")}</p>
    </header>
    <p>${esc(f.what)}</p>
    ${f.triage ? `<p><b>Triage:</b> ${esc(f.triage)}</p>` : ""}
    ${f.fix ? `<p class="fix"><b>Fix proposal:</b> ${esc(f.fix)}</p>` : ""}
    ${f.issue ? `<p class="meta">Issue <code>${esc(f.issue)}</code></p>` : ""}
    ${ev.length ? `<details${f.severity === "high" ? " open" : ""}><summary>Evidence (${ev.length})</summary><ul class="evidence">${ev.map(evidence).join("")}</ul></details>` : ""}
  </article>`;
};

const allFindings = data.findings ?? [];
const returned = allFindings.filter((f) => f.change === "returned");
const decided = allFindings.filter((f) => f.change === "decided");
const findings = allFindings.filter((f) => !["returned", "decided"].includes(f.change));
const counts = Object.fromEntries(Object.keys(CATEGORY).map((c) => [c, findings.filter((f) => f.category === c).length]));
const sections = Object.entries(CATEGORY)
  .filter(([c]) => counts[c] > 0)
  .map(
    ([c, meta]) => `
  <section class="cat" aria-labelledby="h-${c}">
    <h2 id="h-${c}">${esc(meta.title)} <span class="count">${counts[c]}</span></h2>
    <p class="meta">${esc(meta.intro)}</p>
    ${findings.filter((f) => f.category === c).map(finding).join("")}
  </section>`,
  )
  .join("");

const returnedSection = returned.length
  ? `<section class="cat returned" aria-labelledby="h-returned">
    <h2 id="h-returned">Returned <span class="count">${returned.length}</span></h2>
    <p class="meta">Fixed before, back again: regressions, fixed first.</p>
    ${returned.map(finding).join("")}
  </section>`
  : "";
const decidedSection = decided.length
  ? `<section class="cat" aria-labelledby="h-decided"><h2 id="h-decided">Already decided</h2>
    <details><summary>Met again, already decided (${decided.length})</summary>${decided.map(finding).join("")}</details></section>`
  : "";

const models = data.missingModels ?? [];
const modelsSection = models.length
  ? `<section class="cat" aria-labelledby="h-models">
    <h2 id="h-models">Missing models <span class="count">${models.length}</span></h2>
    <p class="meta">Glyphs the game drew as a letter card instead of a 3D model, new ones first.</p>
    <table><thead><tr><th>Name</th><th>Letter</th><th>Seen</th><th>First</th><th></th></tr></thead><tbody>
    ${[...models].sort((a, b) => Number(b.new) - Number(a.new) || b.count - a.count).map((m) => `<tr><td>${esc(m.name)}</td><td><code>${esc(m.letter)}</code></td><td class="n">${num(m.count)}</td><td class="n">depth ${num(m.firstDepth)}, turn ${num(m.firstTurn)}</td><td>${m.new ? '<span class="pill ch-new">New</span>' : ""}</td></tr>`).join("")}
    </tbody></table>
  </section>`
  : "";

const totalTokens = workflow?.tokens?.output;
const tokenLine = totalTokens
  ? `<p class="meta">Output tokens: testers ${num(totalTokens.testers)}, triage ${num(totalTokens.triage)}${workflow.tokens.perTesterExact ? "" : " (testers ran in parallel, so per-tester figures are missing)"}.</p>`
  : "";

const comparison = data.previous
  ? `<section class="compare" aria-labelledby="h-compare">
      <h2 id="h-compare">Compared with the previous run</h2>
      <p class="meta">Previous report: <code>${esc(data.previous)}</code></p>
      <p>${Object.keys(CHANGE).map((c) => `${esc(CHANGE[c])}: ${allFindings.filter((f) => f.change === c).length}`).join(" · ")}</p>
      ${(data.gone ?? []).length ? `<p><b>Not met this time:</b></p><ul>${data.gone.map((g) => `<li>${esc(g)}</li>`).join("")}</ul>` : ""}
    </section>`
  : "";

const title = `Agent testers ${esc(data.date)}`;
const html = `<title>${title}</title>
<meta name="claude:viewport-fit-sides" content="cover">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Inter:wght@400;600;700&family=Space+Grotesk:wght@500;700&display=swap">
<style>
  /* One column, the testers first (who), then the findings by kind (what), evidence folded under each. */
  :root {
    --bg: #f3f5f7; --surface: #ffffff; --ink: #14181d; --muted: #59636e; --line: #dbe1e7;
    --accent: #0b6e69; --bug: #b42318; --clunky: #9a5b00; --nethack: #3b5bdb; --taste: #55606b; --good: #18794e; --soft: #e8edf1;
    --font-display: "Space Grotesk", "Avenir Next", "Segoe UI", sans-serif;
    --font-body: "Inter", system-ui, -apple-system, "Segoe UI", sans-serif;
  }
  @media (prefers-color-scheme: dark) {
    :root:not([data-theme="light"]) {
      --bg: #101418; --surface: #182027; --ink: #e8edf1; --muted: #9aa6b1; --line: #2a343d;
      --accent: #4fd1c5; --bug: #f97066; --clunky: #f5b546; --nethack: #91a7ff; --taste: #a3adb7; --good: #4ade80; --soft: #222c34;
      color-scheme: dark;
    }
  }
  :root[data-theme="dark"] {
    --bg: #101418; --surface: #182027; --ink: #e8edf1; --muted: #9aa6b1; --line: #2a343d;
    --accent: #4fd1c5; --bug: #f97066; --clunky: #f5b546; --nethack: #91a7ff; --taste: #a3adb7; --good: #4ade80; --soft: #222c34;
    color-scheme: dark;
  }
  * { box-sizing: border-box; }
  body { background: var(--bg); color: var(--ink); font: 16px/1.55 var(--font-body); margin: 0; }
  main { max-width: 880px; margin: 0 auto; padding-block: 32px 64px;
    padding-left: max(16px, env(safe-area-inset-left, 0px)); padding-right: max(16px, env(safe-area-inset-right, 0px));
    display: flex; flex-direction: column; gap: 28px; }
  h1, h2, h3 { font-family: var(--font-display); text-wrap: balance; margin: 0; }
  h1 { font-size: 2rem; line-height: 1.15; }
  h2 { font-size: 1.35rem; display: flex; align-items: baseline; gap: 10px; }
  h3 { font-size: 1.05rem; line-height: 1.3; }
  p { margin: 0; }
  code { font-size: 0.85em; background: var(--soft); padding: 1px 5px; border-radius: 4px; overflow-wrap: anywhere; }
  .meta { color: var(--muted); font-size: 0.9rem; }
  .lead { font-size: 1.12rem; max-width: 65ch; }
  .intro { display: flex; flex-direction: column; gap: 8px; }
  .eyebrow { font-size: 0.75rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--accent); font-weight: 700; }
  .totals { display: flex; flex-wrap: wrap; gap: 8px; }
  .totals a { text-decoration: none; color: var(--ink); background: var(--surface); border: 1px solid var(--line); border-radius: 999px; padding: 4px 12px; font-size: 0.9rem; }
  .totals a:focus-visible, summary:focus-visible, .shot:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
  .totals b { font-variant-numeric: tabular-nums; }
  .testers { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 12px; }
  .tester { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 16px; display: flex; flex-direction: column; gap: 12px; min-width: 0; }
  .who { color: var(--muted); font-size: 0.9rem; }
  .stats { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px 16px; margin: 0; }
  .stats dt { color: var(--muted); font-size: 0.78rem; }
  .stats dd { margin: 0; font-weight: 600; font-variant-numeric: tabular-nums; }
  .flag { color: var(--bug); font-weight: 600; font-size: 0.8rem; }
  .kinds { display: flex; flex-wrap: wrap; gap: 6px; }
  .kind { font-size: 0.78rem; border: 1px solid var(--line); border-radius: 999px; padding: 1px 8px; color: var(--muted); }
  .kind.k-broken { color: var(--bug); border-color: var(--bug); }
  .kind.k-good { color: var(--good); border-color: var(--good); }
  blockquote { margin: 0; padding: 6px 12px; border-left: 3px solid var(--line); color: var(--ink); font-style: italic; }
  .verdict.pos { border-left-color: var(--good); }
  .verdict.neg { border-left-color: var(--bug); }
  .verdict.none { color: var(--muted); font-size: 0.9rem; }
  .verdict .pill { font-style: normal; }
  .pill { display: inline-block; font-size: 0.75rem; font-weight: 600; padding: 1px 8px; border-radius: 999px; border: 1px solid var(--line); color: var(--muted); }
  .cat { display: flex; flex-direction: column; gap: 12px; }
  .count { font-family: var(--font-body); font-size: 0.9rem; color: var(--muted); font-weight: 600; }
  .finding { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 16px; display: flex; flex-direction: column; gap: 10px; min-width: 0; }
  .finding header { display: flex; flex-direction: column; gap: 6px; }
  .tags { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
  .id { font-family: var(--font-display); font-weight: 700; color: var(--muted); font-size: 0.85rem; }
  .cat-bug .sev { color: var(--bug); border-color: var(--bug); }
  .cat-clunky .sev { color: var(--clunky); border-color: var(--clunky); }
  .cat-nethack .sev { color: var(--nethack); border-color: var(--nethack); }
  .cat-taste .sev { color: var(--taste); border-color: var(--taste); }
  .ch-new { color: var(--accent); border-color: var(--accent); }
  .ch-returned { color: var(--bug); border-color: var(--bug); }
  .tchip { font-size: 0.8rem; background: var(--soft); border-radius: 4px; padding: 1px 6px; color: var(--ink); }
  .truth { background: var(--soft); border-radius: 6px; padding: 8px 12px; }
  details { border-top: 1px solid var(--line); padding-top: 8px; }
  summary { cursor: pointer; font-weight: 600; color: var(--accent); }
  .evidence { list-style: none; margin: 10px 0 0; padding: 0; display: flex; flex-direction: column; gap: 14px; }
  .evidence li { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
  .when { color: var(--muted); font-size: 0.82rem; font-variant-numeric: tabular-nums; }
  .shot { display: block; max-width: 260px; }
  .shot img { display: block; max-width: 100%; height: auto; border: 1px solid var(--line); border-radius: 8px; }
  .missing { color: var(--muted); font-size: 0.85rem; }
  .compare { background: var(--surface); border: 1px solid var(--line); border-radius: 10px; padding: 16px; display: flex; flex-direction: column; gap: 8px; }
  .compare ul { margin: 0; padding-left: 20px; }
  .returned h2 { color: var(--bug); }
  table { border-collapse: collapse; width: 100%; background: var(--surface); border: 1px solid var(--line); border-radius: 10px; font-size: 0.9rem; }
  th, td { text-align: left; padding: 6px 10px; border-bottom: 1px solid var(--line); }
  td.n { font-variant-numeric: tabular-nums; }
  .fix { background: var(--soft); border-radius: 6px; padding: 8px 12px; }
  .ledger { font-size: 0.9rem; color: var(--muted); }
  @media (prefers-reduced-motion: reduce) { * { scroll-behavior: auto; } }
</style>
<main>
  <section class="intro">
    <p class="eyebrow">NetHack3D · agent testers</p>
    <h1>${title}</h1>
    <p class="meta">Run <code>${esc(data.runId)}</code>${data.commit ? ` at <code>${esc(data.commit)}</code>` : ""} · ${num(data.personas.length)} testers${data.report ? ` · report <code>${esc(data.report)}</code>` : ""}</p>
    ${data.lead ? `<p class="lead">${esc(data.lead)}</p>` : ""}
    <p class="totals">${returned.length ? `<a href="#h-returned">Returned <b>${returned.length}</b></a>` : ""}${Object.entries(CATEGORY)
      .map(([c, meta]) => `<a href="#h-${c}">${esc(meta.title)} <b>${counts[c]}</b></a>`)
      .join("")}${models.length ? `<a href="#h-models">Missing models <b>${models.length}</b></a>` : ""}</p>
    ${tokenLine}
  </section>

  <section class="cat" aria-labelledby="h-testers">
    <h2 id="h-testers">Testers</h2>
    <p class="meta">LLM players with personas, each on its device, playing one seeded scenario through the HUD. Notes are in their own words.</p>
    <div class="testers">${data.personas.map(testerCard).join("")}</div>
  </section>

  ${returnedSection}

  ${findings.length ? sections : returned.length ? "" : `<p>No findings.</p>`}

  ${modelsSection}

  ${comparison}

  ${decidedSection}

  ${data.next ? `<section class="cat" aria-labelledby="h-next"><h2 id="h-next">Next</h2><p class="lead">${esc(data.next)}</p></section>` : ""}
</main>
`;

writeFileSync(out, html);
console.log(out);
console.log(JSON.stringify({ files }));
