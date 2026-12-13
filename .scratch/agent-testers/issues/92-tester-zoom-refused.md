# 92 — Tester tool: `press zoom` is refused for every persona

Status: done
Category: bug
Size: medium
Seen in: 20261213-140731

## What players met
Issue 07 gave the testers' `press` a `zoom` argument (`out`/`in`: the right stick on the pad, the wheel on keys, a
pinch on the phone), so this run could judge the camera. The keyboard veteran tried it at turn 5. The tool answered with
the persona's refusal line, "no controller or touch screen", although the start card says the mouse wheel zooms. The
Sokoban veteran also wrote that the keyboard can't zoom.

`dotnet/NetHack3D.Testers/Personas.cs` `Allows` checks each input before the call reaches the game. For `keys` it
allows `press` only with a `key` (`args["key"] != null ? null : KeysOnly`). For `pad` it needs `pad` or `stick`. For
`touch` it refuses every `press`. A `press` with only `zoom` is refused on all three, so `AgentPort.Zoom` is never
reached. No tester could judge the camera's zoom (issue 07's open part).

A smaller tool gap from the same tester: `type "^d"` types a caret and a d, not Ctrl-D. `press ctrl+d` works, as the
`press` description says, but `type`'s description doesn't say so.

## Evidence
- dlvl5-keys (turn 5, depth 5, odd): "Camera zoom out via the tool answered \"you have no controller or touch screen\", although the tip says mouse wheel zooms. Also the view is a tiny 2x3 tile patch in the dark"
- dlvl5-keys final report: "The zoom tool refused (\"no controller or touch screen\"), although the tip says the mouse wheel zooms."
- soko-keys final report: "The keyboard has no zoom (press zoom is mouse-wheel only)." Diary (turn 1): "The 3D view is tilted and I can't zoom out from the keyboard"
- dlvl5-keys verdict (turn 326): "typing \"^d\" doesn't work (needs real key press)"

## Fix proposal
`dotnet/NetHack3D.Testers/Personas.cs` `Allows`: a `press` with only `zoom` is allowed for every input (each device
has its zoom: the right stick, the wheel, a pinch). Cases in `dotnet/NetHack3D.Testers.Tests/PersonasTests.cs`: keys,
pad and touch each allow `{zoom: "out"}`. `TesterTools.cs`, the `type` description: "Text only: for Ctrl or Alt keys use
press (\"ctrl+d\")." Then judge the camera in the next run (issue 07).

## Comments

2026-12-13: done. A `press` with only `zoom` passes `Personas.Allows` for every input (the right stick, the wheel, a pinch). `type`'s description says to use `press "ctrl+d"` for Ctrl or Alt keys. Case `PersonasTests.Allows_ZoomOnEveryDevice`.
