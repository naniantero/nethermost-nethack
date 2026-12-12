# Agent testers Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** LLM players with personas play seeded scenarios through the real HUD over a debug port, keep diaries, and a triage agent turns the diaries into a report, findings issues and a missing-models tally.

**Architecture:** In the game, a SceneTree runner (`game/Testers/AgentRunner.cs`, beside `game/Bench/BenchRunner.cs`) boots a seeded wizard-mode game the way bench does, sets the scenario up, and opens a line-delimited JSON TCP port that reads the HUD as text (`HudWalker`) and turns requests into synthetic Godot input. A stdio MCP server (`dotnet/NetHack3D.Testers`, C# MCP SDK) gives each tester agent its tools, launches the scenario's Godot from a frozen copy of the build, and writes the diary. A workflow runs one Sonnet tester per scenario and then an Opus triage; a project skill wraps the run.

**Tech Stack:** Godot 4.7 .NET (C#, net8.0), xUnit Core tests, `ModelContextProtocol` NuGet (stdio server), bash, Claude Code workflow JS, Node (HTML summary).

**Spec:** `docs/superpowers/specs/2026-12-11-agent-testers-design.md` (read it whole first). Model to copy: `/Users/janimatkala/dev/sali/.claude/{skills/agent-testers/SKILL.md,skills/agent-testers/build-summary.mjs,agents/agent-tester.md,agents/agent-tester-triage.md,workflows/agent-testers.js}`.

## Global Constraints

- Testers never get node paths, coordinates, glyph letters, or monster or object names from the Snapshot (spec §2). Names reach them only through what the HUD shows: the log, the Here panel, tips, menus.
- Input is synthetic only: `Input.ParseInputEvent` / `Root.PushInput`. The window never takes focus: reuse `BenchRunner.QuietWindow()`.
- The game rules and text logic go in `dotnet/NetHack3D.Core` with Core tests. Godot code under `game/` stays thin (repo convention; the `conventions-reviewer` agent checks it).
- Reuse, don't copy: `TestContext.Boot`/`Rt`/`RunFile`/`Key`/`Pad`/`Click`, `GameSession`, `BenchRunner.QuietWindow`, and the bench's Core-driving helpers, which Task 1 extracts.
- Every Godot process gets its own `user://` RuntimeDir and its own hints file. Never build (`dotnet build`) while any `Godot_mono` runs (`pgrep -f Godot_mono`). A bench run shows up as `pgrep -f BenchRunner`.
- The persona's device fixes the window size: `newcomer-pad` 1280x800 (`TestContext.DefaultSize`), `veteran-keys` 1600x900 (`TestContext.WideSize`), `phone-touch` 852x393 (`TestContext.PhoneSize`) with `HudButton.KeysShown = false` and the phone insets.
- Testers run with Newcomer hints on, from a fresh hints file per scenario. Wizard mode (`Main.DebugMode = true`) is used for setup and the "Die?" prompt, and none of its traces may show in `screen`.
- Run folder: `.local/agent-testers/<runId>/` (already in `.gitignore`), with `current` a symlink to it. The report and issues are committed: `reports/agent-testers/<date>.md` and `.scratch/agent-testers/issues/NN-<slug>.md`.
- Stop only the processes the run started, by the PIDs in its pid files. Never `pkill -f` and never a broad pattern.
- Commits stay local (no remote).

## Review Focus

1. **A stale id**: `tap {id}` with an id from an older `screen`, whose Control has gone, answers "#N is no longer on screen" plus the fresh screen. It never crashes the game or taps something else. Pinned in Task 6.
2. **Input mid-animation**: `press` during a travel or while a Snapshot is pending answers within the wait limit (5 s). If the screen hasn't settled by then it answers `stable:false` rather than hanging. Pinned in Task 6.
3. **Death in the middle of an action**: a `press` that kills the Hero comes back with the death screen and `ended:{outcome:"died"}`, "Die?" already answered. A later call gets the same `ended`, never a hang. Pinned in Task 7.
4. **The game process goes away** (crash, quit at goal, killed): the MCP tool answers "the game has ended" with `end.json`'s record and never relaunches a scenario whose `end.json` exists. Pinned in Task 8.
5. **A leaked name**: no word from the level's monster or object names (`NetHackBridgeClient.GlyphName` of each seen glyph) appears in `[view]`. Pinned in Task 5 (game-side) and Task 3 (Core).

---

### Task 1: Extract bench's Core driver for reuse

**Gate:** bench's perf runner is committed (`git log --oneline -- game/Bench/BenchRunner.cs` shows a commit). Bench's soak mode (its Task 7) may still be in progress. Before editing, SendMessage the session "Jatka bench" (if it is alive): say that `PerfPart`'s helpers are moving into `CoreDriver`, and agree who does it. If bench prefers to do it, wait for their commit and go straight to Task 2.

**Files:**
- Create: `game/Bench/CoreDriver.cs`
- Modify: `game/Bench/BenchRunner.cs` (`PerfPart` uses `CoreDriver`)

**Interfaces:**
- Produces: `internal sealed class CoreDriver(SceneTree tree, Main main, GameSession game)` with
  - `Action? BeforeSend` (bench sets it to `BenchSampler.Freeze`)
  - `Task Command(Action send, double timeout = 20)` throws `PartEnded` (Hang) on timeout
  - `Task Send(int key)`, `Task SendText(string text)`
  - `Task Rest()` (camera still for 2 frames, not stepping, `TimeScale == 1`, at most 600 frames)
  - `Task ClearQuestions()` (Esc each question; the same one `SoakBot.StuckAfter` times in a row throws Stuck)
  - `Task Teleport(int dnum, int depth, string? level)` (throws Unreachable)
  - `static bool Asking(Snapshot s)`, `static string Question(Snapshot s)`
  - `static readonly IReadOnlyDictionary<string,int> DungeonNumbers` (moved from `PerfPart`)

- [ ] **Step 1:** Move the methods named above out of `PerfPart` into `CoreDriver` unchanged. `PerfPart` keeps `Walk`, `AdjacentMonsterKey`, its sampling and `OnSnapshot`.
- [ ] **Step 2:** Wait until no Godot runs, then `cd /Users/janimatkala/dev/nethack/game && dotnet build`. Expected: 0 errors.
- [ ] **Step 3:** Run one perf stop windowed, the same one twice: before the change (`git stash`) and after it. Use `godot-mono --rendering-method mobile --fixed-fps 60 --path game -s res://Bench/BenchRunner.cs -- perf --stop <first id in perf-stops.json> --out /private/tmp/claude-501/s/672836324990/scratchpad/{before,after}.json`. Expected: both exit 0, with the same `terrainHash` and route frame count.
- [ ] **Step 4:** Commit: `git add game/Bench/CoreDriver.cs game/Bench/BenchRunner.cs && git commit -m "Bench: share the Core driver with other runners"`.

### Task 2: Scenarios, goals and the letter-card tally in the Core

**Files:**
- Create: `dotnet/NetHack3D.Core/Testers/TesterScenario.cs`, `dotnet/NetHack3D.Core/Testers/LetterCardTally.cs`
- Create: `testers/scenarios.json` (starter set; Task 10 fills in the seeds)
- Test: `dotnet/NetHack3D.Core.Tests/TesterScenarioTests.cs`, `dotnet/NetHack3D.Core.Tests/LetterCardTallyTests.cs`

**Interfaces:**
- Produces (namespace `NetHack3D.Core.Testers`):
  - `record TesterGoal(int? Descend, int MaxTurns)`
  - `record TesterScenario(string Id, ulong Seed, string Branch, int Depth, string? Level, string Character, IReadOnlyList<string> Kit, string Persona, TesterGoal Goal, int MaxMinutes = 40)`
  - `static class TesterScenarios { static IReadOnlyList<TesterScenario> Parse(string json); static readonly string[] Personas = {"newcomer-pad","veteran-keys","phone-touch"}; static readonly string[] Branches = {"Dungeons of Doom","Gnomish Mines","Sokoban","Gehennom"}; }`. `Parse` throws `FormatException` naming the id on: a duplicate id, an unknown persona, an unknown branch, `MaxTurns < 1`, `Depth < 1`.
  - `static class ScenarioGoal { static string? Ended(TesterGoal g, int startDepth, int startTurn, int depth, int turn) }`. It returns `"goal"` when `Descend` is set and `depth - startDepth >= Descend`, and also when `turn - startTurn >= MaxTurns`; otherwise null.
  - `sealed class LetterCardTally { void Saw(int glyph, int ch, int depth, int turn); IReadOnlyList<LetterCard> Cards { get; } }` and `record LetterCard(int Glyph, string Letter, int Count, int FirstDepth, int FirstTurn)`, with `Name` filled game-side.

- [ ] **Step 1: Write the failing tests**
  - `Parse_ReadsStarterFile`: `Parse(File.ReadAllText("<repo>/testers/scenarios.json"))` gives ≥ 6 entries, ids unique, one with id `"smoke"`.
  - `Parse_RejectsUnknownPersona`: `{"id":"x","persona":"wizard",...}` throws `FormatException` whose message contains `"x"` and `"wizard"`.
  - `Parse_RejectsDuplicateId`, `Parse_RejectsUnknownBranch`.
  - `Ended_DescendMet`: `Ended(new(3, 1500), 2, 100, 5, 400) == "goal"`. `Ended_TurnsMet`: `Ended(new(null, 500), 4, 100, 4, 600) == "goal"`. `Ended_NotYet`: `Ended(new(3, 1500), 2, 100, 4, 900) == null`.
  - `Tally_CountsPerGlyph`: `Saw(10,'d',3,50); Saw(10,'d',4,60); Saw(11,'k',4,61)` gives two cards; glyph 10 has `Count 2, FirstDepth 3, FirstTurn 50, Letter "d"`.
- [ ] **Step 2:** `dotnet test dotnet/NetHack3D.Core.Tests --filter "TesterScenario|LetterCardTally"`. Expected: FAIL (types missing).
- [ ] **Step 3:** Implement the types and write `testers/scenarios.json` with these ids: `smoke` (Dlvl 1, newcomer-pad, maxTurns 50), `dlvl1-pad` (Dlvl 1, newcomer-pad), `dlvl5-keys` (Doom 5, veteran-keys, modest kit), `mines3-phone` (Gnomish Mines 3, phone-touch), `soko-keys` (Sokoban entry, `level` as the `^V` menu names it, veteran-keys), `dlvl9-pad` (Doom 9, strong kit, newcomer-pad). Seeds are `0` for now; Task 10 picks them. JSON is camelCase, as in spec §3. Kit lines are wish texts. The test finds the repo root by walking up from `AppContext.BaseDirectory` to `NetHack3D.sln`.
- [ ] **Step 4:** Run the same filter. Expected: PASS.
- [ ] **Step 5:** Commit: "Testers: scenarios, goals and the letter-card tally in the Core".

### Task 3: The text view in the Core

**Files:**
- Create: `dotnet/NetHack3D.Core/Testers/ScreenText.cs`, `dotnet/NetHack3D.Core/Testers/ViewSummary.cs`, `dotnet/NetHack3D.Core/Testers/WizardTraces.cs`
- Test: `dotnet/NetHack3D.Core.Tests/ScreenTextTests.cs`, `dotnet/NetHack3D.Core.Tests/ViewSummaryTests.cs`

**Interfaces:**
- Produces:
  - `[Flags] enum ItemState { None=0, Disabled=1, Selected=2, Focused=4, Icon=8 }`
  - `record ScreenItem(int? Id, string Text, ItemState State = ItemState.None, string? Key = null)`. `Id` is set only for interactive items. `Key` is a keycap shown on screen. For an icon button, `Text` is its tip.
  - `record ScreenSection(string Name, string? Title, IReadOnlyList<ScreenItem> Items)`
  - `static class ScreenText { static string Format(IEnumerable<ScreenSection> sections, IReadOnlyList<string> view) }`
  - `static class ViewSummary { static IReadOnlyList<string> Lines(Snapshot s, int max = 15) }`
  - `static class WizardTraces { static bool Hides(string text) }`

Format: one line per section, `[name]` or `[name "Title"]`, then items separated by two spaces. An interactive item is written `#7 "Attack"`, plain text is `"text"`, and the suffixes are ` (disabled)`, ` (selected)`, ` (focused)` and `[key s]`. An icon is written `#4 icon "Search"`. Empty sections are left out. The `[view]` line comes last: `[view] ` followed by the entries joined with ` · `.

ViewSummary entries are measured from the Hero, NetHack y grows to the south, and each reads like `a creature 2 E 1 N` (`here` when the offset is 0,0). The order is nearest first, capped at `max`, except that stairs are always kept. What counts:
- a creature: `Monsters[i] >= 0`, with CanSee, not the Hero;
- an item: GClass Object, CanSee, not under the Hero;
- `an item under you` when `HereTotal > 0`;
- stairs up and stairs down: any Seen tile;
- a door: open, closed or doorway, Seen, within 8 tiles;
- a feature, named by `FeatureKinds.Of` in lower case (altar, fountain, throne, sink, grave), Seen;
- water and lava: Seen, within 8 tiles, at most one entry each (the nearest);
- a trap: a Seen tile whose GClass is Terrain and whose char is `'^'`.

- [ ] **Step 1: Write the failing tests**
  - `Format_SectionsAndIds`: two sections plus a view give exactly `[vitals] "HP 9/16"  "Pw 4/4"\n[menu "What do you want to eat?"] #12 "a - rothe corpse"  #14 "Cancel" (focused)\n[view] a creature 2 E 1 N`.
  - `Format_SkipsEmptySections`, `Format_KeycapAndDisabled` (`#3 "Pick up" (disabled) [key ,]`).
  - `Lines_CreatureDirection`: Hero (10,10), a monster at (12,9) with CanSee gives `"a creature 2 E 1 N"`.
  - `Lines_NoNames`: a map whose monster and object tiles have `Chars` `'d'`/`')'` and glyphs set: no line contains `d`-only tokens or digits other than distances. Assert the lines equal the expected list exactly.
  - `Lines_StairsKeptPastCap`: 20 creatures plus stairs down 30 tiles away, with `max 15`, keep the stairs.
  - `Lines_UnseenCreatureLeftOut`: a monster on a tile without CanSee is left out.
  - `WizardTraces_HidesWizCommands`: `Hides("wizwish")`, `Hides("#wizmap - map the level")`, and `!Hides("wipe")`.
- [ ] **Step 2:** `dotnet test dotnet/NetHack3D.Core.Tests --filter "ScreenText|ViewSummary"`. Expected: FAIL.
- [ ] **Step 3:** Implement. `WizardTraces` holds NetHack 3.7's debug-only extended command names (the `WIZMODECMD` entries in `third_party/NetHack/src/cmd.c`; grep for them) and matches a row whose first word, with a leading `#` removed, is one of them.
- [ ] **Step 4:** Run the same filter. Expected: PASS.
- [ ] **Step 5:** Commit: "Testers: the HUD's text view and the 3D view's summary in the Core".

### Task 4: Game hooks: the letter-card tally and phone fakes shared

**Files:**
- Modify: `game/Scripts/LevelView.cs` (where a card is placed, about line 1902)
- Modify: `game/Tests/TestContext.cs` and `game/Tests/PhoneMenusTest.cs` (move `PhoneInsets`/`PhoneKeyboard` to `TestContext` as `public static readonly SafeInsets PhoneInsets` and `public const float PhoneKeyboard`)
- Test: `game/Tests/LevelViewTests.cs` (one check)

**Interfaces:**
- Produces: `LevelView.CardTally { get; set; }` of type `LetterCardTally?`, plus `LevelView.TallyDepth` and `LevelView.TallyTurn` (int, set by whoever owns the tally). With the tally null, nothing is recorded and nothing allocates.

- [ ] **Step 1:** Add a check to `LevelViewTests`: a LevelView with `CardTally = new()` is applied with a snap that has one monster tile whose `PlaceModel` fails (a monster id with no model, as an existing card test already uses). Then `CardTally.Cards.Count == 1` and `Letter` is that tile's char.
- [ ] **Step 2:** Wait until no Godot runs, then `cd game && dotnet build && godot-mono --headless --path game -s res://Tests/TestRunner.cs -- level`. Expected: the new check FAILs.
- [ ] **Step 3:** Right after `var l = GetCard(used);` add `CardTally?.Saw(glyphs[i], chars[i], TallyDepth, TallyTurn);` (guard `i < glyphs.Length`). Move the phone constants.
- [ ] **Step 4:** Run `-- level` and `-- phone`. Expected: all checks PASS.
- [ ] **Step 5:** Commit: "LevelView: an optional letter-card tally; phone fakes shared from TestContext".

### Task 5: The HUD walker

**Files:**
- Create: `game/Testers/HudWalker.cs`
- Create: `game/Tests/AgentViewTest.cs`, registered as `("agentview", AgentViewTest.Run)` in `game/Tests/TestRunner.cs`

**Interfaces:**
- Consumes: `ScreenText`, `ScreenSection`, `ScreenItem`, `ItemState`, `ViewSummary`, `WizardTraces` (Task 3).
- Produces: `public sealed class HudWalker { public (string Text, IReadOnlyDictionary<int, Control> Ids) Walk(Window root, Snapshot snap); }`

The walk goes depth-first in tree order over Controls that are `IsVisibleInTree()`, have a non-zero size, have effective alpha above 0.05 and whose global rect intersects the viewport. The section is the nearest ancestor of a known type:

| Type | Section |
|---|---|
| `MessageLog` | `message log` |
| `Vitals` | `vitals` |
| `LevelInfo` | `level` |
| `HerePanel` | `here` |
| `MenuOverlay` | `menu`, titled with the menu's prompt |
| `TextPrompt` | `text prompt`, titled with its prompt |
| `RadialMenu` | `ring` |
| `HubView` | `hub` (sub-sections from `ViewTabs`: `items`, `spells`, `character`) |
| `FavouritesView` | `favourites` |
| `ContextList` | `actions` |
| `HintView` | `tip` |
| `HoverTip`, `TileTip` | `tip popup` |
| `MinimapView`, `Minimap` | `minimap` (its labels only) |
| `MapScreen` | `map` |
| `GetposView` | `pick a spot` |
| `DeathStage` | `death` |
| `MainMenuView` | `main menu` |
| `SettingsView` | `settings` |
| `MessageHistoryWindow` | `message history` |

Anything else is `other`. What goes into the sections:
- A `BaseButton` becomes one interactive item. Its text is its `Text`, or else the joined `Label` texts beneath it, or else its `TooltipText` with `ItemState.Icon`. Its states come from `Disabled`, `HudButton.Marked`/`ButtonPressed` (Selected) and `HudButton.HasCursor` or `HasFocus()` (Focused). Its key comes from a keycap child's text. The walk doesn't descend into a button.
- A `Label` or `RichTextLabel` outside a button becomes a plain item.
- Rows that `WizardTraces.Hides` matches are dropped.
- Ids are numbered 1.. in walk order, so they stay stable while the screen doesn't change.

- [ ] **Step 1: Write the test suite** `AgentViewTest.Run(ctx)`. It boots a real game (`ctx.StartGame("agentview", ctx.Rt("test_runtime_agentview"), TestContext.DefaultSize, m => { m.Character = TestContext.Wizard; m.DebugMode = true; })`). Checks:
  - "agentview: the plain HUD lists vitals, level and message log sections": `Text` contains `[vitals]` and `[level]`.
  - "agentview: the Hub lists the Items view with ids": open the Hub with `ctx.Pad(JoyButton.Start)`. `Text` contains `[hub` and at least one `#` id, and every id in `Ids` maps to a `Control` that is visible in the tree.
  - "agentview: no Snapshot names leak": for every tile with `Monsters[i] >= 0` or GClass Object, the `[view]` line contains no word of `NetHackBridgeClient.GlyphName(Glyphs[i])`. The Wizard's starting kitten is the monster in view. Check that `[view]` holds `a creature` at all, so the check isn't empty.
  - "agentview: no wizard command shows in the # list": send `#`, then `Text` contains no `wizwish`.
- [ ] **Step 2:** Wait until no Godot runs, then build and run `godot-mono --path game -s res://Tests/TestRunner.cs -- agentview` (windowed). Expected: FAIL (`HudWalker` missing).
- [ ] **Step 3:** Implement `HudWalker`.
- [ ] **Step 4:** Run `-- agentview` windowed. Expected: all PASS. Then print `Text` for the plain HUD, the Hub, a menu (`i`) and the `#` prompt into `/private/tmp/claude-501/s/672836324990/scratchpad/agentview.txt`, and read them: the sections look like spec §2.
- [ ] **Step 5:** Commit: "Testers: read the HUD as text".

### Task 6: The agent port

**Files:**
- Create: `game/Testers/AgentPort.cs`
- Modify: `game/Tests/AgentViewTest.cs` (port checks)

**Interfaces:**
- Consumes: `HudWalker` (Task 5), `TestContext.Key/Pad/Click`, `GameSession`.
- Produces: `public sealed class AgentPort(SceneTree tree, TestContext ctx, GameSession game, Device device, string dir)` with:
  - `public Task<JsonObject> Handle(JsonObject request)`, which does all the work so that tests skip TCP;
  - `public void Listen(int port)`: Godot `TcpServer` on 127.0.0.1, polled each `ProcessFrame`, one request line in and one response line out, requests handled one at a time;
  - `public Func<JsonObject?>? Ended` (the runner's end record, merged into every response);
  - `public enum Device { Deck, Desktop, Phone }`.

Protocol (each request is a JSON line, each answer a JSON line):

| op | request fields | answer |
|---|---|---|
| `screen` | — | `{ok, screen, stable}` |
| `look` | — | `{ok, path}` (PNG in `dir/screens/NNN.png`, at most 1280 px wide) |
| `press` | `key` (`"s"`, `"S"`, `"ctrl+d"`, `"Esc"`, `"Enter"`, `"Tab"`, `"Up"`…) or `pad` (`"A","B","X","Y","Start","Back","LB","RB","LT","RT","Up","Down","Left","Right"`) or `stick` (`"N".."NW"`, with `hold` seconds, default 0.3) | `{ok, screen, stable}` |
| `type` | `text` | `{ok, screen, stable}` |
| `tap` | `id` | `{ok, screen, stable}`, or `{ok:false, error:"#N is no longer on screen", screen}` |
| `tap_tile` | `dx`, `dy` | `{ok, screen, stable}` |
| `state` | — | `{ok, alive, depth, turn, ended}` |

Every answer carries `ended` (null or the record). Pad and stick input go through `Input.ParseInputEvent`. A desktop `tap` is `ctx.Click`. A phone `tap` is an `InputEventScreenTouch` pressed, then released, through `Input.ParseInputEvent` (Godot's touch-to-mouse emulation, on by default). `tap_tile` goes through `main.Cam.UnprojectPosition(new Vector3(hero.X+dx, 0, hero.Y+dy))`. `type` sends one key event per character.

Stable means all of these hold: no Snapshot came in for 0.25 s after the input, `!main.IsStepping()`, the camera has held still for 2 frames, `Engine.TimeScale == 1`, and 0.2 s have passed since the input (menu fade-in). If the limit of 5 s is reached first, the answer is `stable:false`.

- [ ] **Step 1: Write the checks** in `AgentViewTest`:
  - "agentport: press Esc answers a screen": `Handle({op:"press",key:"Esc"})` gives `ok`, and `screen` contains `[vitals]`.
  - "agentport: a stale id is refused": `tap` with id 9999 gives `ok:false`, an error containing `no longer on screen`, and a `screen`.
  - "agentport: press during travel answers within the limit": send a travel click far away, then `press` `"s"` at once. The answer comes in under 6 s (stable either way).
  - "agentport: tap_tile walks the Hero": `tap_tile {dx:1,dy:0}` on open floor (pick a direction where `Snap.Terrain` is Floor) moves `Snap.Hero.X` by 1 within one answer.
  - "agentport: TCP round trip": `Listen(47999)`, then a `System.Net.Sockets.TcpClient` in the same process sends `{"op":"state"}\n` and reads one line with `"ok":true`.
- [ ] **Step 2:** Build (when no Godot runs) and run `-- agentview` windowed. Expected: FAIL.
- [ ] **Step 3:** Implement `AgentPort`.
- [ ] **Step 4:** Run `-- agentview` windowed. Expected: PASS.
- [ ] **Step 5:** Commit: "Testers: a debug port that plays the HUD with synthetic input".

### Task 7: The agent runner (setup, device, death, end)

**Files:**
- Create: `game/Testers/AgentRunner.cs`

**Interfaces:**
- Consumes: `CoreDriver` (Task 1), `TesterScenarios`, `ScenarioGoal`, `LetterCardTally` (Task 2), `AgentPort` (Task 6), `LevelView.CardTally` (Task 4).
- Produces: the command line `godot-mono [--rendering-method mobile] --path <game> -s res://Testers/AgentRunner.cs -- agent --scenarios <abs json> --scenario <id> --device <deck|desktop|phone> --port <n> --dir <abs scenario dir>`. Files in `dir`: `game.pid` (written by the launcher, Task 8), `setup.log`, `end.json` (`{outcome: goal|died|stopped|error, depth, turn, cause?, lastMessages[]}`), `tally.json` (`LetterCard[]` with `name`). The exit codes are 0 at the end, 1 for usage, 3 for a hang during setup (`BenchRunner.ExitHang`).

What the runner does, in order:
1. `QuietWindow()`.
2. Sets the device: the window size, `HudButton.KeysShown` false on phone, `WindowFit.InsetsForTests = TestContext.PhoneInsets` on phone, and `HudButton.NoteDevice` with a pad event on deck or a key event on desktop.
3. Points `Main.HintsDefault` at a fresh `ctx.RunFile("agent_hints_" + id)`, with the file deleted first so hints are on.
4. `ctx.Boot(ctx.Rt("agent/" + id), size, m => { Seed, DebugMode = true, Character })`.
5. `CoreDriver.ClearQuestions`, then `SendText` per kit line after `^W` (with ClearQuestions after each), then `Teleport`, then `Rest`.
6. Clears the message log: `main`'s log has a clear method; add one if not.
7. Sets the tally on `LevelView`, then `Listen`.

From then on, on each Snapshot it updates `TallyDepth`/`TallyTurn` and the goal check. A prompt whose text contains `"Die?"` gets `y` sent through `main.Bridge` (only in wizard mode). When the Hero dies, `ended = died` with the cause from the last messages. When the goal is met, `ended = goal`. When the wall clock passes `MaxMinutes`, `ended = stopped`. Once there is an `ended`, the runner writes `end.json` and `tally.json` and quits 30 s after the next answered request, or after 120 s at most. On phone, `WindowFit.KeyboardForTests = TestContext.PhoneKeyboard` while a `TextPrompt` field has focus, null otherwise.

- [ ] **Step 1:** Write a temporary scenarios file `/private/tmp/claude-501/s/672836324990/scratchpad/s.json` with one entry: Dlvl 3, kit `["2 uncursed potions of healing"]`, goal `maxTurns 5`.
- [ ] **Step 2:** Build (when no Godot runs). Run the runner with `--port 47998 --dir /private/tmp/claude-501/s/672836324990/scratchpad/run1` in the background. From a second shell, send state, then screen, then 10× `{"op":"press","key":"s"}`, each with `printf '%s\n' '{"op":"state"}' | nc 127.0.0.1 47998`. Expected:
  - depth 3 is reached;
  - the screen shows no setup messages and no "wish";
  - the inventory (`press i`) lists the potions;
  - after the turns, `ended.outcome == "goal"`, `end.json` exists and the process exits by itself.
- [ ] **Step 3:** Death check: a scenario with kit `["cursed potion of sleeping"]`, Dlvl 10, `maxTurns 3000`, character `role:Tourist`. Press `s` until `ended`. Expected: `outcome "died"`, the `screen` at that moment shows the `[death]` section, the setup log shows that "Die?" was answered, and a second `state` returns the same `ended` before the process quits.
- [ ] **Step 4:** Commit: "Testers: the agent runner: scenario setup, device, death and end".

### Task 8: The MCP server

**Files:**
- Create: `dotnet/NetHack3D.Testers/NetHack3D.Testers.csproj` (net8.0, Exe, `PackageReference ModelContextProtocol` (latest stable), `Microsoft.Extensions.Hosting`, `ProjectReference ../NetHack3D.Core`), `Program.cs`, `TesterTools.cs`, `RunFolder.cs`, `GameLauncher.cs`, `PortClient.cs`, `Personas.cs`
- Create: `dotnet/NetHack3D.Testers.Tests/` (xUnit), with `PersonasTests.cs`, `RunFolderTests.cs`
- Modify: `NetHack3D.sln` (add both). Bench may also be adding projects: on a conflict, re-read and re-add.

**Interfaces:**
- `run.json` (written by Task 9) looks like `{runId, startedAt, commit, dirty, godot, game, scenariosPath, scenarios: [{id, port, device, persona}]}`. The folder comes from `$AGENT_TESTERS_RUN`, or else `<repo>/.local/agent-testers/current`.
- `Personas.Load(string dir)` reads `testers/personas/<id>.md`. The front matter has `device: deck|desktop|phone` and `input: pad|keys|touch`, the body is the brief. `Personas.Allows(string input, string tool, JsonObject args) -> string?` returns null when allowed, or else a refusal in the player's terms:
  - `pad`: `press` with `pad`/`stick` only;
  - `keys`: `press` with `key`, plus `type` and `tap` (mouse);
  - `touch`: `tap`, `tap_tile` and `type` (only while the screen has a `[text prompt`).
- Tools (each takes `tester`, the scenario id): `brief`, `scenario` (the goal in player words, for example "You've just arrived three levels down in the Gnomish Mines. Get three levels deeper and stay alive." Never the seed or the kit lines), `screen`, `look` (image content plus `path`), `press`, `type`, `tap`, `tap_tile`, and `note {kind: odd|confused|clunky|broken|good, text, expected?, screenshot?}`. `note` appends `{at, turn, depth, kind, text, expected, screenshot, screen}` to `dir/<id>/diary.jsonl`, where `screen` is the last screen text the server returned.
- `GameLauncher.Ensure(string id)` works like this:
  - If `end.json` exists, it returns the ended record and never launches again.
  - If `game.pid` is alive, it connects.
  - Otherwise it starts `godot` from run.json with the Task 7 arguments (phone adds `--rendering-method mobile`), writes `game.pid`, and waits up to 120 s for the port to answer `state`.
  - On stdin EOF the server kills only the PIDs it started.
- When the port can't be reached and the process is gone, the answer is "The game has ended." with `end.json`, or with `{outcome:"error"}` when there is none.

- [ ] **Step 1: Write the failing tests**
  - `Allows_PadRefusesKeys`: `Allows("pad","press",{key:"s"})` is not null and contains "controller".
  - `Allows_TouchTypeOnlyInTextPrompt`.
  - `RunFolder_EndedNeverRelaunches`: a temp run folder whose `<id>/end.json` exists makes `GameLauncher.Ensure` return ended without starting a process (inject a `Func<ProcessStartInfo, Process?>` start that fails the test if called).
  - `Note_StampsTurnAndScreen`: with a fake `PortClient` returning `state {turn 42, depth 3}` and the last screen `"[vitals] ..."`, one line is appended with `turn 42` and that screen.
- [ ] **Step 2:** `dotnet test dotnet/NetHack3D.Testers.Tests`. Expected: FAIL.
- [ ] **Step 3:** Implement. The server starts with `Host.CreateApplicationBuilder` + `AddMcpServer().WithStdioServerTransport().WithTools<TesterTools>()`, and logs to stderr only.
- [ ] **Step 4:** `dotnet test dotnet/NetHack3D.Testers.Tests`. Expected: PASS. `dotnet build dotnet/NetHack3D.Testers -c Release`. Expected: 0 errors.
- [ ] **Step 5:** Commit: "Testers: the MCP server for tester agents".

### Task 9: The run script, a probe, and a look at the text views (developer checkpoint)

**Files:**
- Create: `scripts/agent-testers.sh`

**Interfaces:**
- `scripts/agent-testers.sh prepare [ids…]`:
  1. Waits (polling every 10 s, up to 30 min) until `pgrep -f Godot_mono` is empty.
  2. Runs `(cd game && dotnet build)` and `dotnet build dotnet/NetHack3D.Testers -c Release`.
  3. Makes `.local/agent-testers/<yyyyMMdd-HHmmss>/` and clones the build with `cp -Rc game <run>/game` (an APFS clone: fast, no extra space).
  4. Writes `run.json`, with ports from 47300 up, and `commit`/`dirty` from git.
  5. Points `current` at the run and prints the run id.
- `scripts/agent-testers.sh probe <id>`: runs `NetHack3D.Testers --probe <id>`, which `Ensure`s the game and prints `brief`, `scenario` and `screen`, then presses `i`, prints `screen`, presses `Esc`, and exits leaving the game running.
- `scripts/agent-testers.sh down [runId]`: for every `*/game.pid` in the run whose process is alive and whose command line contains the run folder, `kill <pid>`; after 10 s, `kill -9` the ones left. Then it removes `current` and prints "no tester games left", or the PIDs that are still alive.

- [ ] **Step 1:** Write the script.
- [ ] **Step 2:** Run `scripts/agent-testers.sh prepare smoke dlvl1-pad && scripts/agent-testers.sh probe dlvl1-pad && scripts/agent-testers.sh down`. Expected: two screens printed, the frozen copy under `.local/agent-testers/<id>/game`, and "no tester games left".
- [ ] **Step 3: Developer checkpoint.** Put the probe's text views (plain HUD, inventory, a menu) and a `look` PNG side by side in an artifact page. Ask the developer whether the text view tells a player what the screen shows (concrete over feelings: show it). Fix what they point out before Task 10.
- [ ] **Step 4:** Commit: "Testers: prepare, probe and tear down a run".

### Task 10: Starter scenarios with real seeds

**Files:**
- Modify: `testers/scenarios.json`

- [ ] **Step 1:** For each scenario, try seeds 4201, 4202… with `prepare <id>` + `probe <id>` + `down` until setup lands: the right depth and branch, the Hero standing with a few HP to spare, no setup text left, a level that isn't solid rock. At most 5 tries each; if none lands, report the scenario as ❌ with its setup log.
- [ ] **Step 2:** `dotnet test dotnet/NetHack3D.Core.Tests --filter TesterScenario`. Expected: PASS.
- [ ] **Step 3:** Commit: "Testers: seeds for the starter scenarios".

### Task 11: Personas and the two agents

**Files:**
- Create: `testers/personas/newcomer-pad.md`, `testers/personas/veteran-keys.md`, `testers/personas/phone-touch.md`, and `testers/personas/_smoke.md` (a neutral person, device deck, input pad)
- Create: `testers/README.md` (what the personas are, and that they are edited only on purpose and reviewed)
- Create: `.claude/agents/agent-tester.md`, `.claude/agents/agent-tester-triage.md`

**Interfaces:**
- `agent-tester.md`: front matter `model: sonnet`, `effort: medium`, `omitClaudeMd: true`, `tools: mcp__nethack-tester__*`, and `mcpServers: - nethack-tester: {type: stdio, command: dotnet, args: ["dotnet/NetHack3D.Testers/bin/Release/net8.0/NetHack3D.Testers.dll"]}`. The body follows sali's `agent-tester.md` §"Stay in your role" and §"Notes", rewritten for a game:
  - you play a game you just installed;
  - read with `screen`; use `look` when the words aren't enough or something visual matters, and always before a note about how something looks;
  - one thing per note, with `expected` saying what you wanted instead, in your own words;
  - English notes;
  - dying is a result: note whether you saw it coming;
  - stop when a tool says the game has ended;
  - the last line is `RESULT scenario=<id> outcome=<goal|died|stopped> turns=<n>`.
- `agent-tester-triage.md`: `model: opus`, `tools: Read, Grep, Glob, Write, Edit`. It reads `.local/agent-testers/current/` (run.json, each `<id>/diary.jsonl`, `screens/`, `end.json`, `tally.json`), may read the code, and reads `docs/agents/triage-labels.md`, `.scratch/agent-testers/issues/` and the previous `reports/agent-testers/*.md`. It writes:
  - `reports/agent-testers/<date>.md`, in the spec §7 order: returned, bugs, clunky (each with a fix proposal naming files), taste, NetHack-not-ours, missing models with new ones first;
  - new or updated `.scratch/agent-testers/issues/NN-<slug>.md` (`Status: needs-triage`, `Seen in: <runId>`, evidence, and the fix proposal for clunky ones; one issue per missing glyph);
  - `.local/agent-testers/<runId>/triage.json`, the shape of sali's sample with `personas` in place of `weeks` and an added `missingModels`.

  It ends with the lines `REPORT: <path>` and `TRIAGE: <path>`.

- [ ] **Step 1:** Write the files. The persona briefs come from `PRODUCT.md`'s players and spec §4, in the second person, with no internals.
- [ ] **Step 2:** Run `grep -nE "HudWalker|Snapshot|Core|Godot|scenario.json|seed" testers/personas/*.md .claude/agents/agent-tester.md`. Expected: no hits.
- [ ] **Step 3:** Commit: "Testers: personas, the tester agent and the triage agent".

### Task 12: The workflow and the skill, then a smoke

**Files:**
- Create: `.claude/workflows/agent-testers.js`
- Create: `.claude/skills/agent-testers/SKILL.md`, `.claude/skills/agent-testers/build-summary.mjs`

**Interfaces:**
- Workflow args: `{ scenarios?: string[], parallel?: number (default 3), smoke?: boolean }`.
  - The default scenarios are every id except `smoke`.
  - One `agent-tester` runs per scenario, with the prompt `You are tester \`<id>\`. Pass \`<id>\` as the \`tester\` argument of every tool. Call \`brief\`, then \`scenario\`, then \`screen\`, and play.`.
  - At most `parallel` run at once, using sali's slot queue.
  - `parseResult` reads the last `RESULT scenario=… outcome=… turns=…`.
  - Then one `agent-tester-triage` (opus).
  - It returns `{report, triage, testers:[{id, outcome, turns, outputTokens}], tokens}`. Per-tester tokens are exact only when `parallel: 1`, as in sali.
  - Smoke: the tester `smoke` writes one note (`kind odd`) listing every tool it has and any project, git, memory or code context it sees, calls `screen` once and stops. There is no triage; it returns `{smoke:true, result, diary, outputTokens}`.
- SKILL.md follows sali's steps, adapted:
  - the session check (`CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1`, no `gitStatus`);
  - the agent types exist;
  - `prepare`;
  - the smoke, which passes only with exactly the `mcp__nethack-tester__*` tools and no context;
  - the run;
  - save the return value to `workflow.json`;
  - always run `down`;
  - `node .claude/skills/agent-testers/build-summary.mjs --json <triage.json> --workflow <workflow.json>`, then publish the HTML as an artifact;
  - commit the report and the `.scratch/agent-testers/` issues only;
  - report in CLAUDE.md's format with the tokens per tester, ending with a ready prompt for fixing the findings.

  Its trigger words are "aja agenttitestaajat", "agenttitestaus" and "testaajat".
- `build-summary.mjs`: sali's file, adapted to `triage.json`'s fields here (testers by scenario and persona, outcome, missing models). Its labels are in English.

- [ ] **Step 1:** Write the three files. Add a fixture `.claude/skills/agent-testers/fixtures/triage.sample.json`. Run `node .claude/skills/agent-testers/build-summary.mjs --json .claude/skills/agent-testers/fixtures/triage.sample.json --out /private/tmp/claude-501/s/672836324990/scratchpad/summary.html`. Expected: it writes the page and prints a `{"files":…}` line.
- [ ] **Step 2:** Commit: "Testers: the run's workflow, skill and summary page".
- [ ] **Step 3: Smoke (the developer starts it).** 👉 The developer starts a fresh session with `cd /Users/janimatkala/dev/nethack && CLAUDE_CODE_DISABLE_GIT_INSTRUCTIONS=1 claude` and asks "agenttitestaus savutesti". Expected: the smoke passes (tools exactly the tester ones, no context), and `down` leaves no game. A failed smoke is reported as ❌ with the tester's lists.
