# 01 — TestRunner: an unknown suite fails, one suite's crash doesn't hide the rest

Status: resolved
Category: tests (do this first: every later ticket leans on this gate)
Risk: none (test code only)
Audit: tests-hygiene D5, D18 (last bullet), B1

## Sites
- T/TestRunner.cs:18-82 `RunAsync`: a hand-written `if (suite is "all" or "<name>") await X.Run(ctx);` chain inside one try/catch.
- Verified 2026-12-10: `… TestRunner.cs -- skills` (a typo) prints `ALL PASSED (0 checks)`, exit 0.
- T/TestRunner.cs:9 doc line lists the suites without `skill`; README.md:79 lists 7 of 20.

## Change
- One table `(string Name, Func<TestContext, Task> Run)[] Suites` holding the 20 suites in today's order.
- Loop over it; try/catch per suite; an exception counts as one failed check named `<suite>: threw <type>: <message>` and the next suite still runs.
- A name that is neither `all` nor in the table: print the valid names, exit 1.
- `ctx.Passes + ctx.Fails == 0` at the end: exit 1.
- The doc comment and README.md:79 name the table instead of repeating the list.

## Proof
- `-- skills` exits 1 and prints the names. `-- mesh`, `-- level`, `-- menu`, `-- ring` print the same check counts as before (209, 160, 16, 8).

## Comments
- Commit 9f6ab17. Per the conventions-reviewer: after a suite throws, the runner frees the nodes it left under Root
  (checked with a throwaway `boom` suite, not committed); `"all"` is a const.
- The game build has 3 warnings on a full rebuild (HerePanel.Name hides Node.Name; CA1416 ×2 in RestartTest.cs:96-97):
  the baseline's "0 warnings" came from an incremental build. Not this ticket's.
