# 09 — Game tests: one boot, one wait, one input helper

Status: resolved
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

## Comments
- 09a: `TestContext` helpers (`Key`, `KeyEvent`, `Pad`, `Click`, `Hover`, `Settle`, `Shot` (HUB_SHOTS or HUD_SHOTS), `UseKeys`,
  `UsePointer`, `WaitSeconds(realTime)`, `Rt`/`RunFile` + `RemoveRunPaths`, `ResetShared`, `Boot`/`StartGame`) and
  `GameSession`. 09b: every live suite on them.
- `StartGame(suite, rt, size, setup, fresh)`; `fresh: false` for the restarts that restore from the same folder (Settings,
  Hints). RestartTest uses `Boot` (no "Core starts" check of its own). The hint files are run files too (`RunFile`).
- Kept as parameters: `NextSnap(seconds, waitSteps, extraFrames)` (Travel: `waitSteps: false, extraFrames: 0`).
  Unified on purpose: Hub/Favs/Spells settled 0.1 s after a Snapshot and Smoke had no trailing frame; all now take
  `NextSnap`'s one frame. Smoke's `Until` (up to 6 Snapshots) is the session's time-based `Until`. Settings moved from
  `Root.PushInput` + 1 frame to `ctx.Key` (the "player pressed" path, B6; slower). `KeyEvent` types no letter under Ctrl/Cmd
  (as the old Ctrl-P/Ctrl-X events). Hub's Ctrl-X is now a real Ctrl+X (was X with unicode 0x18).
- `Root.PushInput` stays where a check reads the effect on the same frame (Text, Getpos, Sheet, Ring, Door, Smoke); TestContext's
  summary names the three delivery paths.
- CharacterSheetTest: the double NextSnap after Ctrl-X is `Until(() => Sheet.IsOpen() && Snap.Menu == null)` (B4).
- Not done: U8 (map scans: not in the change list); Smoke's `MakeMouse` stays for the right-button drag (press, move, release).
- Counts: same in every suite but `layout` 61 → 62 (the shared "layout: Core starts" check; its pack check stays).
  `-- all`: ALL PASSED (808 checks, 2 skipped) = baseline 812 − 3 (ticket 08) + 1; the `favs` TipGap check that failed only
  inside `-- all` passes: `ResetShared` fixed the shared state.
