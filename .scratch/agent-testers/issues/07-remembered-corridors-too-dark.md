# 07 — Corridors are too dark to follow in the 3D view

Status: ready-for-agent
Category: clunky
Size: high
Seen in: 20261212-141213, 20261212-193558, 20261212-231038, 20261213-140731, 20261213-175338

## What players met
Four of five testers, on all three devices, couldn't see where corridors go: known corridors out of the Hero's light
are near-black, branches and dead ends don't show, and players walked into dead ends without warning or fell back on
the Map tab. The terminal shows every known corridor as `#`, so the Core does say they are known.

## Evidence
- dlvl1-pad (turn 59, depth 3): "Dark corridors with no visible path were confusing."; screenshot `20261212-141213/dlvl1-pad/screens/002.png` (turn 11)
- dlvl5-keys (turn 638, depth 6): "The dark 3D view makes corridor branches hard to spot, with no terminal-style overview map on screen, so I rely on the Map tab."; screenshot `20261212-141213/dlvl5-keys/screens/008.png` (turn 35)
- minetown-phone (turn 74, depth 5): "The 3D view is dark and only shows a thin strip"; screenshot `20261212-141213/minetown-phone/screens/007.png`
- dlvl9-pad (turn 19, depth 9): "the 3D view is so dark I can't see corridors; I hit a dead end with no hint to search."; screenshot `20261212-141213/dlvl9-pad/screens/005.png`
- dlvl9-pad verdict (turn 59): "the 3D view is too dark to see corridors"; screenshot `20261212-141213/dlvl9-pad/screens/030.png` (turn 55)

## Fix proposal
`game/Scripts/LevelView.cs`: remembered Tiles are drawn with `RememberedShade = 0.55` albedo and
`GlowRemembered = 0.12` emission (block shader, `ALBEDO = c * mix(remembered_shade, 1.0, in_view)` /
`EMISSION = c * mix(glow_remembered, glow_in_view, in_view)`), which on corridor rock reads as black at arm's length.
Give remembered corridor floor its own, higher emission floor (or a faint edge line along the corridor's sides),
so a known corridor and its branches read on the Deck while unlit room floor stays dark. This is a shade on what the
Core says is known, not a new light source, so the light rule in PRODUCT.md holds. Judge on Deck screenshots
(1280×800) of these scenarios; constants and shader only, so `scripts/bench.sh perf` should not move.

## Comments

2026-12-12: Selected 1b from 1280×800 Forward+ renders of a reconstructed dead end and a branching passage.
The block shader uses 0.65 remembered emission on corridor tops. It checks the terrain mask because rock also
uses the corridor mesh underneath. The existing fog blend fades the boost as the corridor comes into view.

2026-12-12, run 20261212-193558 (at `184a6a9`): returned, wider than corridors. Three of five testers again found the 3D
view too dark or too narrow to read. No one named corridors this time: remembered corridors now read in the
screenshots (`dlvl1-pad/screens/004.png`, `dlvl9-pad/screens/016.png`). What is still black: remembered room floor out of
the Hero's light, unlit rooms, Mines caves on the phone (Hero about 10 px tall at 852×393), and, on the desktop, the room
edges outside the camera's frame.
- dlvl1-pad (turn 60, depth 3, good): "Downsides: view is very dark". Final report: "Bad: scene is very dark and hard to
  read." Screenshots `20261212-193558/dlvl1-pad/screens/002.png` (turn 11, the room behind the Hero near-black),
  `004.png` (turn 54).
- minetown-phone (turn 103, depth 6, clunky): "got stuck: dark cave, tiny view". Final report: "The 3D view is very dark
  and shows little of the level." Screenshots `20261212-193558/minetown-phone/screens/010.png`, `011.png`, `012.png`
  (turns 88–98, Dlvl 6 Mines).
- dlvl5-keys final report: "The 3D camera cuts off the room edges, so I mostly relied on the [view] line and ctrl-m map."
  Verdict (turn 583): "the 3D camera hides much of the room so I relied on the view line". Screenshots
  `20261212-193558/dlvl5-keys/screens/003.png` (turn 35), `017.png` (turn 288).
- Against: dlvl9-pad (turn 592): "the lit rooms look great".

Next fix (wider than the corridor boost): `game/Scripts/LevelView.cs`: remembered room floor uses `RememberedShade` 0.55
and `GlowRemembered` 0.12; give remembered floor (rooms and Mines) a raised emission floor as `CorridorGlowRemembered`
did for corridors, judged on Deck (1280×800) and phone (852×393) renders. Then a player zoom:
`game/Scripts/FollowCamera.cs` already has `Zoom` (used by the death stage); bind it to pinch (touch), the mouse wheel
(keys) and a pad input, clamped, so a player can pull back to see a whole room. Light rule (PRODUCT.md) holds: a shade on
what the Core says is known, no new light. Developer's choice which first.

2026-12-12: developer's choice 1c (from Deck and phone renders of current / 1a / 1b / both): remembered room and cave floor keeps a 0.45 glow (`LevelView.FloorGlowRemembered`), and the player zooms the camera (`FollowCamera.PlayerZoom` 0.8–1.8): mouse wheel, trackpad or two-finger pinch (Core `Pinch`), the right stick on the map. Not done: in-view lit floor far from any light stays dim (option 1d, not chosen).

2026-12-12, run 20261212-231038 (at `87fd72c`, the 0.45 floor glow and the player zoom in): returned, smaller. Two of five
testers again found the view dark or cramped; nobody named corridors, and the remembered floor now reads in the
screenshots. What is left: unlit rooms, where NetHack itself shows only the Tiles beside the Hero (the terminal does the
same), and a camera the veteran found cramped. The zoom exists (`FollowCamera.PlayerZoom` 0.8–1.8: mouse wheel, pinch,
the right stick on the map), but nothing in the game names it, and no tester could try it: the testers' `press` tool
has the left stick only, no wheel, no pinch (`dotnet/NetHack3D.Testers/TesterTools.cs`).
- dlvl1-pad final report: "Rooms are dark, so I could rarely see an exit." Screenshots
  `20261212-231038/dlvl1-pad/screens/010.png` (turn 129, Dlvl 2 arrival: one small lit room, black round it), `003.png`.
- dlvl5-keys (turn 3, depth 5, odd): "Dark room: only a 3x3 patch is visible, and there is no 2D map on screen."
  Screenshot `20261212-231038/dlvl5-keys/screens/001.png` (turn 3: the Hero's 3×3 in a black screen).
- dlvl5-keys verdict (turn 279): "the 3D camera is cramped so I used the Map tab a lot."

Next: teach the zoom where players look: the `start` card's texts in `dotnet/NetHack3D.Core/NewcomerHints.cs`
("Pull the camera back: mouse wheel / pinch / right stick") and the design system's pad map; costs a veteran nothing
(principle 2). Tester side: a `zoom` argument for `press` (right stick on pad, wheel on keys, pinch on touch) in
`TesterTools.cs` and `game/Testers/AgentPort.cs`, so the next run can judge the zoom. The 3×3 in an unlit room is
NetHack's (vision.c) and stays.

### Decision (developer, 2026-12-13)
The darkness is answered by a gamma (brightness) setting in Options, not by relighting the Level. Players who find it
too dark turn it up. The cramped camera and the untaught zoom are not part of this decision.

### Done (2026-12-13): Brightness in Settings → Display
A stepless slider (gamma 1.0–2.0, Normal at the left; developer's choices: stepless, the range as it is, no hint line).
On Display the blur fades to the clear view, the HUD under Settings hides and the panel sits at the bottom, so the change
shows as it is made. The cramped camera / untaught zoom part is still open (not decided).

### Done (2026-12-13): Camera distance in Settings → Display
Developer's choice: the zoom is a setting like Brightness (a stepless slider under it, 0.8–1.8, a tick at Normal 1.0),
and the wheel, pinch and right stick keep working and move the same saved value (1a). Renders of 1.0 / 1.3 / 1.6 on Deck
and phone: `game/Tests/CameraShowcase.cs`. Then (developer, 2026-12-13): the phone keeps 1.0 (2a); the `start` card names the zoom per device: right stick / mouse
wheel / pinch, or Camera distance in Settings (3a). The testers' `press` takes `zoom: "out"/"in"` (3a098da), so the next run can
judge the camera.

## Comments

2026-12-13, run 20261213-140731 (at `16531d1`, dirty; Brightness and Camera distance in): four of five testers again
found the view dark or cramped. No note or final report names Brightness, Camera distance or Settings.
The keyboard veteran read the start card's zoom line and tried the testers' `press zoom`. The tool refused it on every
device (issue 92: `Personas.Allows` lets no `press` through with only `zoom`). So the camera still hasn't been judged.
What they met:
- Unlit rooms: the Hero's 3×3 in black (NetHack's vision, as in the terminal). dlvl1-pad final report: "Dark rooms show very little, so finding stairs took a lot of wandering." Verdict (turn 199): "dark rooms show little so finding stairs took a lot of wandering". dlvl5-keys (turn 5, depth 5, odd): "the view is a tiny 2x3 tile patch in the dark; no terminal-style full map visible." Screenshots `20261213-140731/dlvl5-keys/screens/001.png`, `002.png` (turns 3–5), `dlvl9-pad/screens/014.png` (turn 178, Dlvl 10 arrival).
- The tilted camera centred on the Hero: in Sokoban the room below is cut off while the top third of the screen is void.
  soko-keys (turn 7, depth 7, clunky): "Camera is tilted and centred on me, so the room below and to the sides gets cropped and I can't see the whole Sokoban layout."; expected: "A fixed top-down view of the whole puzzle, like the terminal." Screenshots `20261213-140731/soko-keys/screens/001.png`, `006.png`. The Map, the veteran's fallback, drew no boulders or holes (issue 90).
- Minetown on the phone: minetown-phone (turn 48, depth 5, clunky): "The 3D view is very dark and tilted, hard to tell shops from houses; I only found the temple, no shop yet."; expected: "shops labelled on the map." Verdict: "town is hard to read in the dark." Screenshots `20261213-140731/minetown-phone/screens/001.png`, `003.png`–`005.png`. The terminal marks no shop either; a shop shows by its keeper and its goods, which a dark 3D room hides.

Next: fix issue 92 and judge the camera in the next run (zoom out, and Camera distance). Teach Brightness and Camera
distance where the darkness is met: the `start` card already names Camera distance, but no card names Brightness. One
line in the `start` card's texts (`NewcomerHints.cs`: "Too dark? Brightness in Settings") costs nobody a press. For
Sokoban, issue 90 (boulders and traps on the Map) is the better fix than a top-down camera.

2026-12-13: the `start` card ends "Too dark? Brightness in Settings." on every device (`NewcomerHints.cs`, case `NewcomerHintsTests.TheWelcomeCard_NamesBrightnessOnEveryDevice`). Issue 92 is fixed, so the next run can judge zoom and Camera distance. Stays open until then.

2026-12-13, run 20261213-175338 (at `61f59e4`, dirty): two of five testers again found the view dark or tight. No
note or final report names Brightness or Camera distance in Settings. The phone player tried the zoom (the tool no
longer refuses it) and wrote that zoom out "did not seem to help"; the phone keeps Camera distance 1.0 (choice 2a).
Both leaned on the Map instead.
- dlvl5-keys final report: "The tilted 3D camera makes dark rooms very hard to read. I walked into dead-end closets blind and relied on the map screen." Screenshots `20261213-175338/dlvl5-keys/screens/001.png` (turn 3: the Hero's 3×3 in black), `015.png` (turn 229), `021.png` (turn 349).
- minetown-phone (turn 33, depth 5, clunky): "Tapping a tile only works if it is on screen, and the camera is tight, so crossing the town takes many short taps. Zoom out did not seem to help. ... I walked into dead-end alleys with no clue." Screenshots `20261213-175338/minetown-phone/screens/001.png`, `003.png`–`006.png` (turns 6–33).

Next: the zoom and Brightness exist but nobody reached for Settings. Before more lighting work, a check of the phone's
`PlayerZoom` range on an 852×393 Minetown render (is 1.8 out enough to see a street?), and of whether the tester's
`press zoom out` moved the camera at all (`AgentPort.Zoom` on touch: a pinch). The far-walk half of the phone note is
issue 108 (the Map's tap-to-travel is untold on touch).
