# Spells view

Status: ready-for-agent
Blocked by: 01
Spec: `.scratch/hud-hub/spec.md` (Spells)

The → view: rows with letter, name, level, school, failure %; info pane with Cast (sends `Z` and the
Menu pick). Letter selects. Star toggle can wait for issue 03 (show nothing until then).

The Core's own `Z` Menu opens this view in prompt mode (answer 4a): picking a row answers the Menu; Esc cancels.
Tests: rows match the spell list; Cast sends `Z` and the pick; screenshots at 1280×800 and 1600×900.
