# 09 — Game tests: one boot, one wait, one input helper

Status: ready-for-agent
Category: tests (dup)
Blocked by: 01, 08
Risk: medium: the copies differ on purpose in places. Move one suite per commit-step and run it; keep the differences as parameters.
Audit: tests-hygiene U1-U8, B2-B4, B6, E3, E4

## Canonical
T/TestContext.cs (today: `Check`, `WaitFrame`, `WaitSeconds`, `FilledBytes`, `FilledInts`, `MakeSnap`, `WipeDir`) plus a new T/GameSession.cs.

## Change
- `GameSession TestContext.StartGame(string rt, Vector2I size, Action<Main>? setup = null)`: wipe, size, instantiate main.tscn, set RuntimeDir before AddChild, subscribe SnapshotReceived, wait for the first Snapshot, `Check("<suite>: Core starts")`. 17 copies: list in U1. Suites that didn't return early on a failed start (E4) now do.
- `GameSession`: `Main`, `Snap`, `Count`, `NextSnap(bool waitSteps = true, int extraFrames = 1)`, `Until(Func<bool>, double seconds)`, `Quiet(double seconds)` for "wait, then assert nothing happened". Copies: U2. TravelAnimTest must not wait for IsStepping; Smoke's has no trailing frame.
- `ctx.Pad(params JoyButton[])` (U3, 8 identical copies), `ctx.Key(Key, char, ctrl/shift/meta)` + `ctx.UseKeys()` (U4), `ctx.Click/Hover(Vector2)` (U7), `ctx.Settle()` (U6), `ctx.Shot(name)` with one env var (U5: `HUB_SHOTS` and `HUD_SHOTS` both keep working, or pick one and fix the class summaries).
- `TestContext.Rt(name)`: appends `OS.GetEnvironment("TEST_RT")` or the process id, so two sessions can run the same suite (B3; project memory: a shared runtime dir makes Godot hang).
- `ctx.ResetShared()` before each suite in the runner: `HudButton.NoteDevice` to keys, `Engine.TimeScale = 1`, Root.Size 1280×800, pad axes released (B2).
- `WaitSeconds(double, bool realTime = false)` replaces T/LevelViewTests.cs:535-536 `WaitReal` (E3).
- State in the TestContext summary which delivery path means what: `Input.ParseInputEvent` = "the player pressed"; direct view calls = view-unit tests (B6).
- Replace Snapshot counting with a state wait: T/CharacterSheetTest.cs:46-47, 68-69, 80-81, 91-92 → `Until(() => main.Sheet.IsOpen())` (B4).

## Proof
Each suite, after its move, prints the same number of checks as before (record them from the baseline run in the spec). `-- all` at the end.
