# 106 — Tester tool: `type` drops a newline without a word

Status: needs-triage
Category: bug
Size: low
Seen in: 20261213-175338

## What players met
Not a player: the tester harness. A vault guard asked the veteran her name; she typed it with a trailing "\n", and the
answer didn't go in until she pressed Enter on its own. `game/Testers/AgentPort.cs` "type" sends each character
through `AgentKeys.Parse`, which refuses anything under a space (`c < ' '`), so a newline (or a tab) is dropped and
the reply still says ok. If she sent a backslash and an n, those went in as two letters of the name. Either way the
tool gave no sign.

## Evidence
- dlvl5-keys final report: "Typing \"\\n\" in a text prompt (the guard's name question) did not submit; only the Enter key did."
- screenshot `20261213-175338/dlvl5-keys/screens/002.png` (turn 41: "You stop. The guard doesn't want to swap places.")

## Fix proposal
`game/Testers/AgentPort.cs`, "type": a "\n" or "\r" sends Enter; any other character `Parse` refuses makes the reply
say so ("not typed: …") instead of dropping it. `dotnet/NetHack3D.Testers/TesterTools.cs`, `type`'s description:
"A newline is Enter." Case in `AgentViewTest` (a getlin answered with "Name\n").
