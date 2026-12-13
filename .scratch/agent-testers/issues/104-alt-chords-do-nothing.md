# 104 — Alt chords (M-l Loot, M-p Pray …) do nothing on the keyboard

Status: needs-triage
Category: bug
Size: medium
Seen in: 20261213-175338

## What players met
The keyboard veteran wanted to loot a locked chest with M-l, NetHack's loot key. The Here panel itself names it:
"M-l Loot". The tester tool refused `alt+l`, and she tapped the button instead. The tool's gap hides one in the game:
no keyboard path sends an Alt (Meta) chord to the Core.
- `dotnet/NetHack3D.Core/KeyMap.cs` `Command(keycode, unicode, shift, ctrl)` has no Alt: Alt+l falls through to the
  typed character, and on macOS Option+l types "¬" (over 127), so it returns 0, nothing. No file in `game/` reads
  `AltPressed` for commands.
- `dotnet/NetHack3D.Core/Testers/AgentKeys.cs` `Parse` knows ctrl, shift, cmd/meta, and refuses "alt", while `type`'s
  description says "for Ctrl or Alt keys use press".
So every M- command the HUD shows on a keycap (Loot, Chat `M-c`, Pray `M-p`, Check for traps `M-u`) is a key a veteran can't
press; `#loot` through `#` is the only keys' way.

## Evidence
- dlvl5-keys final report: "Alt-key chords such as M-l (loot) are not available as key presses; I had to tap the button instead."
- screenshot `20261213-175338/dlvl5-keys/screens/014.png` (turn 200, "LOCKED CHEST": Pick up · "M-l Loot" · Other…)

## Fix proposal
- `dotnet/NetHack3D.Core/KeyMap.cs`: `Command(…, bool alt)`; Alt (Option on macOS) with a letter returns
  `KeyCodes.Meta(lowercase letter)` from the key code, not the typed character. `game/Scripts/Main.cs` passes
  `e.AltPressed`. Cases in the KeyMap tests (Alt+L → M-l; Option's "¬" ignored).
- `dotnet/NetHack3D.Core/Testers/AgentKeys.cs`: "alt+" sets the Alt modifier, and `game/Testers/AgentPort.cs` sends
  it as `AltPressed`. Cases in `AgentKeysTests`.
It gives the veteran NetHack's own keys (principle 2); nothing changes for pad or touch.
