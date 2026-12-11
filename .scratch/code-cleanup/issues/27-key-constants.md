# 27 — Key codes by name

Status: resolved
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
- Done: `KeyCodes` (C/KeyCodes.cs; not `Keys`, which `CommandEntry.Keys` and `Dictionary.Keys` would make read
  ambiguously): `Backspace`, `Enter`, `Esc`, `CtrlP`, `CtrlX`, `Ctrl`/`Meta` moved from TileCommands (callers updated,
  `TileCommands.Esc` gone), `Printable(int)` at ContextList, RadialMenu, Items, Favourites and Spells, and
  `Label(keys)` moved from `HereActions.KeyLabel` (the reverse of Ctrl/Meta; HerePanel uses it). Main: every 27/24/16,
  `KeyToCommand`'s 13/8 and its Ctrl arithmetic; GetposCursor, PromptAnswers; tests Smoke, Skill, Getpos (Esc), Door
  (^F, ^W). Left: TileCommandsTests `(char)4` and LockedDoorsTests `'u' | 0x80` pin the raw bytes on purpose;
  MenuOverlay's `Unicode <= 0` and KeyToCommand's `< 128` are other tests. Ticket 02's note "TileCommands.Esc: ticket
  27 starts using it" is history: it is gone instead.
- Proof: core 205 (7 new facts in KeyCodesTests, KeyLabel's 4 moved there), build 0 errors, fast suites green, hub 69,
  text 33, getpos 17, door 10, skill 9, smoke 26 (", picks up" and once "s searches" flaked, green on rerun).

