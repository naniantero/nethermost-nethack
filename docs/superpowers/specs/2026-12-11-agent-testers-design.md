# Agent testers: LLM players with personas

## Intent

The developer wants the things they haven't thought of themselves. Suites check what someone wrote a check
for; bench (`2026-12-11-bench-design.md`) measures cost and catches crashes with a bot that doesn't look. Agent
testers are LLM players, each with a persona, who play the real app through its HUD and keep a diary of
whatever feels odd, confusing, clunky, broken or good. A triage agent turns the diaries into a report with fix
proposals and keeps a findings ledger across runs. Modelled on `../sali` (`.claude/skills/agent-testers/`,
`.claude/agents/agent-tester*.md`, `.claude/workflows/agent-testers.js`); bench, not sali, gives the game-side
plumbing.

The developer asked for three things (2026-12-11):
1. **Missing models**: a monster or object drawn as a letter card (`LevelView.GetCard`) instead of a 3D model.
2. **Unintuitive menus**: where a newcomer gets lost, a veteran is slowed, or a menu does something unexpected.
3. **Clunky mechanics, with suggestions**: what the player expected or wanted, and a concrete fix proposal.

Early on it runs often: players rush through Levels, starting at different depths with a prepared kit, and try
to survive.

## Goals

- Short, repeatable runs: a run is a set of **scenarios** (seed, depth, role, kit, persona, goal), each played
  by a fresh agent. A few personas × a few scenarios in parallel, minutes to an hour, not a day.
- Testers play the real app through the HUD (keys, pad, touch, as their persona would), never through Core
  Commands.
- Per run: a report (bug / clunky / taste / NetHack-not-ours, each with evidence and, for clunky, a fix
  proposal), the letter-card tally, and the findings ledger updated (new, returned, seen fixed). An HTML summary
  published as an artifact.
- Personas from `PRODUCT.md`: a newcomer who must learn from the HUD, a veteran who must lose no speed, and
  the input models (pad at Deck size first, keys, touch).

## Non-goals

- Testing NetHack's rules. The Core is unchanged (ADR 0003); a complaint about a rule is triaged as
  NetHack-not-ours.
- Performance, hangs, crashes over long play: bench.
- Screenshot regression. Screenshots are evidence for a note, never a baseline.
- Playing well or winning. Testers play as their persona; dying is a result, not a failure.
- CI. There is no remote; runs are local and started by the developer.

## Anti-goals (failure even if it runs)

- **An informed tester.** A tester that knows the code, the design system, the glossary, git history or the
  developer's plans explains oddities away. Testers get no project context and no repo tools.
- **A tester that knows more than a player.** The text view never names what a player couldn't tell from the
  screen (see §2): otherwise "I couldn't tell what that thing was" never gets written.
- **Stealing the developer's screen.** Input is synthetic Godot events, never the real mouse or keyboard; the
  window doesn't take focus.
- **Silent cost.** Every run reports its tokens per persona; runs only when the developer asks.

## Constraints

- Builds on bench: the seed hook, `Main.Seed`/`NextSeed`, `Main.DebugMode`, `Main.RuntimeDir`, `Main.Character`,
  `GameSession`, the per-process supervisor. Built after bench lands; reuse, don't copy.
- Windowed (headless renders nothing; screenshots and models need a renderer), at the persona's device size
  (§4), own `user://` RuntimeDir
  per tester (memory: preview-own-runtime-dir), builds wait until no Godot runs (memory: build-when-no-godot).
- Wizard mode (`DebugMode`) is needed for setup (`^V`, `^W`) only: the runner turns it off once the setup is done
  (`NetHackBridgeClient.EndDebug`), so the tester plays an ordinary game (no "Die?", wizard questions or commands,
  an ordinary end).
- Newcomer hints (`Main.HintsPath`): suites run with hints off; testers run with them on, from a fresh hints
  file per scenario, as a new player would.
- The HUD is being restyled (2026-12): the text view describes what is on screen, never fixed positions or node
  paths a tester could learn.
- Claude Code: the run's session starts with `CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1`; tester agents have
  `omitClaudeMd: true` and only the tester tools. Both hold for workflow subagents (smoke 2026-12-12); the smoke
  (§7) still checks it every run. The harness's environment block (working directory, "Is a git repository",
  scratchpad path), other MCP servers' instructions and `SubagentHandback` still reach the tester: accepted, they
  name the project but tell nothing of the code or recent changes.

## Approaches

How the tester sees and drives the game:

| | What | Trade-off |
|---|---|---|
| **A (chosen)** | A debug port in the game; a stdio MCP server forwards `screen` (a text view of the HUD), `look` (screenshot on demand), `press`, `tap`, as synthetic Godot input. | Mostly text, so cheap per step; tests the HUD itself; no real mouse. The HUD walker must be built and kept in step with the restyle. |
| B | Screenshots only, clicks by coordinates (computer-use style). | Most like a person, but an image every step (many times the tokens: wrong for frequent runs), coordinate clicks are brittle, the real mouse fights the windowed suites and the developer. |
| C | Text play on the Core through Commands. | Cheapest, but skips the HUD: it tests NetHack, not this app. |

Godot's own accessibility tree (AccessKit) was dropped: it would go through the macOS accessibility API and is
unproven with this HUD. The developer chose A (2026-12-11).

## The design

### 1. The agent port (game side)

A debug-only flag (e.g. `-- agent-port <port>`, the builder names it) on a runner beside bench's: it starts the
game as bench does (seed, character, wizard mode, own RuntimeDir, hints on), runs the scenario's setup (§3),
then opens a TCP port on 127.0.0.1 with a line-delimited JSON protocol. Requests:

- `screen` → the text view (§2) and a `stable` flag (no Snapshot pending, no animation that changes what is
  shown). The port waits for stable up to a limit before answering.
- `look` → a PNG of the viewport written to the tester's screenshot folder; the path.
- `press {key | pad button | action, hold?}` → a synthetic `InputEventKey` / `InputEventJoypadButton` /
  `InputEventJoypadMotion` through `Input.ParseInputEvent`; then the new `screen`.
- `tap {id}` → a synthetic touch (or mouse click, per the persona's input) at the centre of the Control with that
  id from the last `screen`; then the new `screen`.
- `tap_tile {dx, dy}` → a synthetic tap on the dungeon floor at that offset from the Hero (travel, as a touch
  player does); then the new `screen`.
- `state` → for the tool layer only, not the tester: alive, depth, turn, scenario goal met.

The port never sends Commands to the Bridge for the tester. The only Commands it sends itself are the setup's (§3).

### 2. The text view

Built by walking the visible Controls of the HUD. Each interactive Control gets a short id (`#7`), stable while
the screen doesn't change. Sections in screen order, for example:

```
[message log] "You see here a food ration."  "The jackal bites!"
[vitals] HP 9/16  Pw 4/4  Lvl 2  Hungry
[hotbar · tab Common] #1 "Attack"  #2 "Search"  #3 "Pick up" (disabled) ...
[here] "a food ration"  #9 "Pick up"
[menu "What do you want to eat?"] #12 "a - rothe corpse"  #13 "b - food ration"  #14 "Cancel"
[tip] "Hold A to ..."
[view] a creature 2 E 1 N · an item under you · stairs down 6 W 2 S · door 3 N
```

- Text and states (disabled, selected, focused, which button the pad focus is on) come from the Controls
  themselves, so the restyle changes the view without a code change where it keeps using `HudButton`,
  `ListRow` and friends. A Control kind the walker doesn't know is listed by its visible text.
- `[view]` lists only what a player would tell from the 3D view without inspecting it: "a creature", "an item",
  stairs, doors, fountains, altars, traps once seen; direction and distance from the Hero. Names come only the
  way a player gets them: the game's own look/hover tip, the message log, or a `look` screenshot. (Builder:
  which terrain features count as "obvious" from the model set.)
- The view never contains glyph letters, monster or object names from the Snapshot, node paths or coordinates.

### 3. Scenarios and setup

`testers/scenarios.json`, committed. One entry:

```json
{ "id": "mines-3-valk", "seed": 4201, "branch": "mines", "depth": 3, "character": "role:Valkyrie",
  "kit": ["blessed +2 long sword", "3 uncursed potions of healing"], "persona": "newcomer-pad",
  "goal": { "descend": 3, "maxTurns": 1500 } }
```

Setup, before the port opens: start the seeded game, `^W` each kit line, `^V` to the depth (and branch), wait for
the Level to settle, clear the message log and any setup prompt from the HUD, then hand over. The tester never
sees setup. A scenario ends when its goal is met (descended N Levels, or survived `maxTurns`), on death, or on a
wall-clock limit.

**Death:** the runner records the death at the Core's `hero_die` event (cause, depth, turn, last messages) and the
tester sees the death screen an ordinary game shows, end questions included. The tester notes whether the death was
understandable and whether the HUD warned in time, then the scenario ends.

A starter set (builder fills in seeds that start believably): Dlvl 1 plain start, Dlvl 4–5 with a modest kit,
Mines 2–4, Sokoban entry, a deeper Level (8–10) with a strong kit. Each paired with personas so one run covers
pad, keys and touch.

### 4. Personas

`testers/personas/<id>.md`, a brief in the second person: background, gaming history, what they know of
NetHack, their device and input, how they talk, their patience. Never the app's internals. Starter set:

- `newcomer-pad`: plays console action RPGs, never a roguelike, Steam Deck pad, judges whether the HUD teaches.
- `veteran-keys`: years of tty NetHack, keyboard, knows exactly which command they want; notes every extra step
  or keystroke compared with tty, and every place the app hides what tty shows.
- `phone-touch`: casual phone gamer, touch only, short patience for small targets and nested menus.

A persona's input decides which `press`/`tap` kinds its tools accept: `newcomer-pad` gets pad buttons, not keys.

**Each persona plays at its device's size** (developer, 2026-12-11), so a finding about target sizes or layout
is about a screen that exists:
- `newcomer-pad`: Steam Deck, 1280x800, a pad (the newcomer plays with a controller, developer 2026-12-11).
- `veteran-keys`: desktop, 1600+ wide (`PRODUCT.md`), keys and mouse.
- `phone-touch`: a phone-shaped window in the phone layout (`WindowFit`'s `Mobile`, point scale, safe insets,
  on-screen keyboard height), faked the way `PhoneMenusTest` does (`TestContext.PhoneSize`, `InsetsForTests`,
  `KeyboardForTests`). The port has a phone mode for this; `screen` follows the phone's layout (folded Here panel
  and log) and `look` is phone-shaped.

The device is part of the persona, so `scenarios.json` doesn't set it.

### 5. The tester agent and its tools

`.claude/agents/agent-tester.md` (model sonnet, effort medium, `omitClaudeMd: true`), tools only from the
tester MCP server (`testers/` stdio server, the builder's language; it talks to the scenario's port):

- `brief` (who you are), `scenario` (where you are, what you set out to do: "reach three Levels deeper"),
- `screen`, `look`, `press`, `tap`, `tap_tile` (proxied to the port; each takes the tester id),
- `note {kind: odd|confused|clunky|broken|good, text, expected?, screenshot?}`: one diary line, stamped with
  turn, depth and the screen's text view. `expected` is what the player wanted or expected instead: the seed of
  a fix proposal.

The prompt follows sali's tester: stay in role, know nothing of the internals, note the moment something feels
off, one thing per note, a screenshot for anything visual, suggestions in the player's own words. End with
`RESULT scenario=<id> outcome=<goal|died|stopped> turns=<n>`. One scenario is one agent; no memory chain.

### 6. Letter-card tally

Separate from the testers, deterministic: while a scenario runs, the game records every glyph it drew as a letter
card instead of a model (the glyph and its monster or object name, how many times, first turn and depth). The
port writes it to the run folder. Triage lists them in the report as "missing models", new ones first. Testers
note models that look wrong (unreadable, wrong size, wrong creature); they don't have to spot letters.
(Bench's soak could keep the same tally: a line for that session, not part of this spec.)

### 7. A run

- `.claude/workflows/agent-testers.js`: args `{ scenarios?: string[], parallel?: number, smoke?: boolean }`.
  Per scenario: the tool layer starts the scenario's game (one process per scenario, as bench's supervisor;
  its own port and RuntimeDir), one `agent-tester` plays it, the process stops. At most `parallel` at once
  (default 3: each is a Godot window).
- **Smoke, first every run:** one tester writes one note listing its tools and any project, git, memory or code
  context it can see, calls `screen` once, stops. It passes only with exactly the tester tools (plus
  `SubagentHandback`) and no gitStatus, CLAUDE.md, memory or code context (the environment block is allowed, see
  above). Otherwise the run stops: the workflow's main run starts with the smoke and throws before any tester when
  its `TOOLS` / `SEEN` lines fail, even if the developer says go (agent-tester issue 78, 2026-12-13).
- **The app under test is a frozen build** (call made after the builder check): before the testers start, the
  skill builds and copies the project (built DLL, gdext lib, assets) into the run folder and every scenario's
  Godot runs from that copy. Other sessions keep building in `game/` during a run (memory: build-when-no-godot
  would otherwise block them for an hour), and the run is stamped with its commit and whether the tree was dirty,
  so "returned" and "seen fixed" tie to a commit.
- **Triage** (`.claude/agents/agent-tester-triage.md`, opus): reads every diary, screenshot, death record and
  the letter-card tally; it may read the code (testers may not). Writes `reports/agent-testers/<date>.md`:
  returned findings first, then bugs, clunky (each with a concrete fix proposal grounded in the code), taste,
  NetHack-not-ours, missing models. Compares with the previous report.
- **Findings live in the repo's one tracker** (call made after the builder check), not a second ledger:
  `.scratch/agent-testers/issues/NN-<slug>.md`, one per finding, with the triage labels of
  `docs/agents/triage-labels.md`. Triage files a new finding as `needs-triage` with its evidence, its run id and
  (clunky) its fix proposal; a finding matching an open issue gets the run id appended under `## Comments`; one
  matching a `wontfix` issue (the developer's "this is intended") is listed as already decided and changes
  nothing else; one matching a closed issue is listed as returned and its issue reopened. Each issue keeps a
  `Seen in:` line of run ids. Missing models are one issue per glyph.
- Run folder `.local/agent-testers/<runId>/` (ignored): the frozen build, diaries, screenshots, tallies,
  `triage.json`. Committed: the report and the `.scratch/agent-testers/` issues.
- A project skill `.claude/skills/agent-testers/SKILL.md` runs it: the fresh-session check, the smoke, the
  workflow, teardown (no Godot of the run left), building the HTML summary and publishing it, committing the
  report and issues, reporting tokens per persona, and a ready prompt for fixing the findings in a fresh session.

## Left to the builder

- The port's protocol details, its flag name, and the MCP server's language (a small dotnet console with the
  official C# MCP SDK fits the repo; a Node one fits sali's).
- What "stable" means for `screen` (pending Snapshot, movement animation, menu fade-in) and its wait limit.
- How the walker finds and names Controls; which Control kinds need their own reading (Hotbar slots, ring,
  minimap, sheet).
- Which wizard-mode traces exist in the HUD and how they're kept from the tester.
- How a synthetic touch reaches a dungeon tile (`tap_tile`) through the camera.
- Seeds and kits for the starter scenarios, once bench's `^V` reliability is known.
- How the letter-card tally hooks into `LevelView` without per-frame cost.
- Whether two Godot windows side by side fit the Mac; else `parallel: 1`.
