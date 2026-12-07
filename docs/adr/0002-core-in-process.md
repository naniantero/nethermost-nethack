# The Core runs inside the app, on its own thread

iOS does not let an app start a child process, so the Core is linked into the app and runs `nhmain()` on its own thread, blocking in the input callback while it waits for a Command. The Bridge publishes Snapshots that the game thread reads; nothing else may touch Core state.

## Consequences

- The Core ends with `exit()` (`nethack_exit` is `#define`d to `exit` in `include/extern.h`). Our fork replaces it so that death, quitting and saving return control to the app instead of killing it.
- A new game must start without restarting the app (mobile apps cannot restart themselves). The Core has the pieces (`freedynamicdata`, `early_init`/`decl_globals_init`), but a second `nhmain()` is unproven. We prove it in the headless host before any Godot work.
- A Background save goes through the Core's own hang-up path (`hangup()` → `end_of_input()` → `dosave0()`), and is acted on between turns.
- External processes the Core can spawn (save compression via `/usr/bin/compress`, shell, mail) are disabled; compression uses `ZLIB_COMP`.
- A crash in the Core takes the app down. A separate process was considered and rejected because iOS forbids it.
