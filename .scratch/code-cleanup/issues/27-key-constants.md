# 27 — Key codes by name

Status: ready-for-agent
Category: pattern
Risk: low
Audit: main-bridge-core 3.1, 1a (`TileCommands.Esc`)

## Sites
S/Main.cs: `27` at :288, 299, 865, 1172, 1208, 1488, 1492, 1530, 1545, 1766, 1777; `24` (Ctrl-X) at :785, 834, 1587, 1699; `16` (Ctrl-P) at :1568; `13`/`8` at :1779-1780; Ctrl arithmetic re-derived at :1783. Also C/GetposCursor.cs:54, C/PromptAnswers.cs:36.

## Canonical
`TileCommands.Esc` (C/TileCommands.cs:24, unused today), `TileCommands.Ctrl('x')` (:62, used at :220-221), `TileCommands.Meta`.

## Change
New C/Keys.cs: `Keys.Esc`, `Enter`, `Backspace`, `CtrlX`, `CtrlP`, plus `Ctrl(char)`/`Meta(char)` moved from TileCommands (TileCommands forwards or callers are updated; `TileCommands.Esc` goes). Every site above uses a name. Character keys that read as themselves (`','`, `'s'`, `'i'`, `'_'`) stay literals unless ticket 25 covers them.

## Proof
Core tests; `grep -nE '\b(27|24|16)\b' game/Scripts/Main.cs` shows no key use; `-- smoke`, `-- hub`, `-- text`, `-- getpos`.

## Comments
- From cleanup 20: `ContextList.Entries` gives a verb a keycap only for a printable first key (`> 32 && < 127`), and the Items and Favourites key handlers repeat `k.Unicode <= 32 || k.Unicode >= 127`: name the printable range here too.
