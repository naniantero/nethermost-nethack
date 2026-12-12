# 20 — Scenario setup leaves the wished kit unworn

Status: resolved
Category: bug
Size: medium
Seen in: 20261212-172124

## What players met
The Dlvl 9 newcomer started with a dwarvish mithril coat in the pack, not on. A real game's starting kit is
worn, so nothing in the HUD tells a newcomer to put it on, and nothing should. The tester found it in Items and wore it
at once ("You finish your dressing maneuver."; Armor 6 → -2). This is the tester setup, not the game. `AgentRunner.Setup`
only wishes (`^W` + the kit text), and a wished item lands in the pack. So the scenario's blessed amulet of life saving
(its safety net at depth 9) and its +3 long sword are also not on, unless the tester thinks of them. The scenario
then tests a weaker character than `testers/scenarios.json` describes.

## Evidence
- dlvl9-pad (turn 2, depth 9, confused): "Also a level-1 character starts on DL9 with unworn mithril; no hint to wear it."; expected: "hint about unworn armour."; the text screen shows `"You finish your dressing maneuver."` and `ARMOR -2`
- dlvl9-pad final report: "Nothing hints that the mithril-coat is unworn in the starting kit."
- screenshots `20261212-172124/dlvl9-pad/screens/001.png` (turn 1, Armor 6), `002.png` (turn 2, Armor -2, "You finish your dressing maneuver.")
- `dlvl9-pad/setup.log`: "wished: blessed +2 dwarvish mithril coat", "wished: blessed amulet of life saving", with no wear or put-on step after them

## Fix proposal
`game/Testers/AgentRunner.cs` `Setup`: after each wish, read the inventory letter from the Core's line
("q - a blessed +2 dwarvish mithril coat.") and put the item on by its class: armour `W`, amulet or ring `P`,
weapon `w`. Then `driver.ClearQuestions()`, all before `EndDebug` and the tester's first look, as the wishes are.
Log it in `setup.log` ("worn: …"). Potions and tools stay in the pack. No player-facing hint is needed: a real start
wears its kit. Every later run's dlvl9-pad and dlvl5-keys (its helmet) starts dressed. Say so in the commit, since it
changes what runs compare against.

## Comments

2026-12-12: `AgentRunner.Setup` puts each wished item on as it comes (the new letter in the pack): armour `W`,
amulet or ring `P` (a ring on the right hand), weapon `w`; potions, scrolls and tools stay in the pack. `setup.log`
says "worn: … (slot)" or "not worn: …". dlvl9-pad and dlvl5-keys start dressed from now on: runs before this compare
against a weaker character. The wear turns also move the Core's random numbers, so seed 4201's Dlvl 9 is a new Level.
