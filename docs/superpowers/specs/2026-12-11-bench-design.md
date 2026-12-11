# Bench: a deterministic perf and soak benchmark

## Why

Two blind spots today:

- **Phone perf.** The dev Mac renders millions of triangles a frame in ~2 ms, so a change that makes the
  phone stutter looks fine on the Mac. The suites check behaviour, not cost. Nothing says "this commit put
  40 % more draw calls on Mines level 4".
- **Crashes and hangs over long play.** The suites run short scripted scenes. A Snapshot shape, a Level
  layout or a message that only turns up after hundreds of turns on some seed is never met.

Bench is a bot, no LLM, that plays the real Core inside the real app on fixed seeds and writes numbers a
later run can be compared with, like the sali simulation's committed baseline and `sim:compare`. It is the
cheap, deterministic layer; LLM agent testers (newcomer/veteran personas) come later, as their own spec.

## Goals

- Per Level, on fixed seeds: peak and median triangles and draw calls per frame under the mobile renderer,
  and the time to build the Level's view. Compared with a committed baseline, each Level is `better`,
  `worse` or `same`.
- Over long random play on fixed seeds: Core timeouts (hangs), C# exceptions and Godot errors, deaths
  and restarts, each with enough context (seed, turn, last Commands, last messages) to reproduce it.
- One command runs it; one command compares two results. Runs in minutes, not hours, at its default size.

## Non-goals

- Judging how it looks (screenshot diffs). The HUD and dungeon are being restyled (2026-12); image
  baselines would break weekly.
- Playing well. The bot doesn't try to survive or win; it only has to move around a lot.
- Real phone frame times. The proxy is tris/draws under `--rendering-method mobile` on the Mac. A phone
  run may come later.
- CI. There is no remote; it runs locally, on demand.

## Anti-goals

- **Changing a rule.** The seed hook only chooses where the RNG starts (ADR 0003). Nothing else in the
  Core changes behaviour.
- **A flaky benchmark.** A number that moves between two runs of the same commit is worse than no number.
  Anything not deterministic (build time) is reported, never judged alone.
- **Stealing the developer's screen.** It runs windowed (headless renders nothing), but must not grab
  focus or sit on top of their work.

## Constraints

- Headless Godot uses a dummy renderer: tris/draws read 0. Bench runs with a window and
  `--rendering-method mobile` (memory: phone-perf-on-mac). On Metal `ViewportGetMeasuredRenderTimeGpu`
  returns 0; the proxies are `Performance.Monitor.RenderTotalPrimitivesInFrame` and
  `RenderTotalDrawCallsInFrame`.
- Determinism needs a fixed Core seed. The Core has `set_random()` (`src/rnd.c`) but seeds from
  `sys_random_seed()`, and `reseed_random()` reshuffles when `has_strong_rngseed`. The fork needs a hook
  (patch on `nethack-godot`, ADR 0004).
- NetHack reads the wall clock (moon phase, night, Friday 13th change luck and messages). A seeded run
  must also pin the date the Core sees, or a run near midnight or a full moon differs.
- Godot preview/runner scripts need their own `user://` RuntimeDir or they hang (memory:
  preview-own-runtime-dir). Builds wait until no other Godot runs (memory: build-when-no-godot).
- The windowed suites flake from the real mouse. The bot sends Commands to the Bridge, never synthetic
  mouse events, so it should not.

## Approaches

| | What | Trade-off |
|---|---|---|
| **A (chosen)** | One Godot runner with two modes, perf and soak, sharing `GameSession`. | Tests our code (Snapshot parsing, meshes, HUD), where the risk is; the Core is pinned. Slower than C and needs a window. |
| B | Soak in `host/nh_host` (C), perf in Godot. | Fast soak, but it sees only Core crashes, not ours; two tools. |
| C | A `bench` suite in TestRunner. | Cheapest start, but suites are pass/fail checks; baselines, JSON and long runs fit badly. |

The developer chose A (2026-12-11).

## Design

### Seed hook (fork)

A Bridge call (or the runtime's `sysconf`/env, the builder's choice) sets a fixed seed before `nhmain()`.
With it set, `sys_random_seed()` returns it, `has_strong_rngseed` is false (no reshuffle), and the
Core's notion of "now" is a fixed date (the builder picks one that is not a full or new moon, not Friday
13th, daytime). Without it, the Core behaves exactly as today. A host test (`host/test.sh`) proves two
runs with the same seed and the same keys print the same map.

### The runner

`game/Bench/BenchRunner.cs`, a `SceneTree` like `TestRunner`, started as

```sh
godot-mono --rendering-method mobile --path /Users/janimatkala/dev/nethack/game -s res://Bench/BenchRunner.cs -- perf|soak [--out <abs path>] [--seeds 1,2,3] [--turns N]
```

It reuses `GameSession` and `TestContext.StartGame` (moved or shared, not copied) with its own RuntimeDir
under `user://bench/`. Window: the HUD layout's Steam Deck size (1280x800), not focused, not always on
top. One game per seed; a fixed character (Valkyrie: survives random play longest), wizard mode on.
The bot's own choices come from its own RNG seeded from the run seed, so the whole run repeats.

### Supervisor: one process per seed (call made after the builder check)

A Core stuck in a C loop never reads the save Command that `save_and_stop()` waits on
(`gdext/src/nethack_bridge.cpp`), and a Core crash takes the process down (ADR 0002). So "note the hang
and go on" can't happen inside one process. `scripts/bench.sh` runs the runner once per perf stop / soak
seed as a child process with a wall-clock limit, collects each child's JSON, and records a child that was
killed by the limit as **hang** and one that died on a signal or non-zero exit as **crash**, with the
child's log tail. The runner writes its JSON for its one stop or seed before it exits, and the
supervisor merges them into the run's file. The runner stays the one tool (approach A); the script is a
loop around it.

### Perf mode

A committed list of stops, `game/Bench/perf-stops.json`. Each stop is its own fresh game in its own
process, from its own seed, so a changed route or Command at one stop can't change another stop's Level.
Each stop records a hash of the Level's terrain as the Snapshot shows it after arrival; `compare` says
**Level changed** for a stop whose hash differs from the baseline instead of judging its numbers.
`{seed, branch, depth}` entries cover the
main Dungeon's first ~10 depths, the Gnomish Mines (incl. Minetown), Sokoban, and the deepest Levels the
renderer handles today (Big room, Medusa, Castle if reachable by `^V`). For each stop the bot:

1. Level-teleports there (`^V`, wizard mode) and waits for the Level to settle; records the view's
   build time (Snapshot in → Level meshes built).
2. Walks a fixed route: travel (`_`) to the down stairs, the up stairs, and the centre of each room in
   the Level's order, so the camera passes most of the Level.
3. Samples tris and draws every frame of the walk: peak and median per stop.

Mapping the Level first (wizard magic mapping) is the builder's call: it makes the route reach more and
the cost closer to a fully explored Level, which is the phone's worst case.

### Soak mode

Per seed, N turns (default: seeds 1–5, 2000 turns each) of random Commands from a fixed palette: the
eight moves and runs, travel to a random known spot, search, go down/up stairs when on them, pick up,
Esc on any prompt or menu it doesn't know. Not keys that end the run (`Q`uit, `S`ave). A wizard-mode
"Die?" is answered yes, so deaths happen and the restart path (ADR 0002) runs. Game k of run seed s
gets Core seed `s * 1000 + k`, set through the hook before each `nhmain()`, so a soak run repeats
exactly; the turn budget counts across the seed's games.

It records, each with seed, game, turn, the last 20 Commands and the last 20 messages:
- **Hang:** no settled Snapshot within `GameSession.CoreTimeout` after a Command. The runner writes
  what it has and exits; if the Core is stuck so hard the process can't, the supervisor's limit catches
  it.
- **Crash:** the process died (supervisor).
- **Error:** any unhandled C# exception, Godot `push_error`, or Core `impossible()` ("Program in
  disorder"), the Core's own sanity check and the likeliest sign of a Bridge bug. `push_warning` is
  counted, not judged.
- **Death and restart:** count, and whether the new game started.

### Output and compare

Each run writes JSON (`--out`, default `user://bench/<mode>-<timestamp>.json`): commit hash, Godot
version, renderer, window size, per stop/seed numbers. The committed baselines are
`reports/bench/perf.json` and `reports/bench/soak.json`, updated in the commit whose change moved them.

`BenchRunner -- compare <before.json> <after.json>` (or a small script; builder's call) prints per stop:
tris and draws `better` / `worse` / `same` with a tolerance of 2 % (they are deterministic, so any real
move shows), build time as a number only (noisy), **Level changed** when the terrain hash differs. For
soak: a hang, crash or error whose signature (kind + first line of message/stack) is not in the baseline
is ❌; one already in the baseline is listed as known, not ❌, so the first baseline can be committed
even if today's game already errs on some seed, and each known error becomes a ticket. A changed death
count is noted, not judged (the bot's path changes whenever the UI's Commands change).

Determinism helpers the builder sets: `--fixed-fps` (camera lerps don't depend on frame rate) and a raised
time scale for soak.

Phone budgets (absolute "never above N draws") are left open until a phone has been measured against a
first baseline.

### For agents

A short section in `AGENTS.md` (or a project skill under `.agents/skills/bench/`): when to run it
(after changes to Level meshes, lighting, fog, items, monsters, shaders; before calling a perf change
done), the commands, and that the baseline is updated in the same commit as the change that moved it.

## Left to the builder

- Seed hook mechanics (a Bridge call before each `nhmain()`; soak needs a new seed per game) and the
  pinned date.
- Room centres for the route: the Snapshot has no rooms, so derive them from terrain.
- How `impossible()` is caught (Core message path or a Bridge hook).
- Whether to map the Level before the perf walk.
- The exact stop list, once it is known which Levels `^V` reaches reliably on the chosen seeds.
- Whether `compare` lives in the runner or in a script.
- How the window avoids focus on macOS.
