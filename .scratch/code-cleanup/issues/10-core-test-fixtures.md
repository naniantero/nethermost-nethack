# 10 — Core tests: shared fixtures

Status: resolved
Category: tests (dup)
Risk: low. The `Glyphs` fill (0 vs -1) is load-bearing in NewcomerHintsTests (`Names[0] = "floor of a room"`): keep it a parameter.
Audit: tests-hygiene U13-U20, D17, E5, E6

## Change
New CT/Fixtures.cs, `internal static class Fixtures`:
- `Map(TerrainKind fill, TilePos hero, int glyphFill = 0, …)` replacing six builders: CT/NewcomerHintsTests.cs:10-37, LockedDoorsTests.cs:11-30, TileCommandsTests.cs:10-28, MinimapModelTests.cs:8-25, FogAndLightTests.cs:12-19, MapConstantsTests.cs:8-13.
- The builders take hero, depth, messages, invent, spells, so the field-by-field Snapshot copies go (U14: NewcomerHintsTests.cs:158-162, LockedDoorsTests.cs:79-83, 108-120, 174-178; each silently drops the fields it doesn't list).
- `Item(letter, cls = ")", name = "a thing", slot = "", buc = "", glyph = 0, qty = 1)` (7 copies, U15), `Head/Obj/Pick/Text` MenuLine factories (U16), `WieldWithEverything()` shared (U17: CT/ItemQuestionTests.cs:25-33 is a literal copy of :76-84), `Keys(entry)`, `Labels(entries)` (U18), `Spell(letter, name)` (U19).
- CT/LockedDoorsTests.cs:9: use `LockedDoors.Message`. One const per file for a Core message typed several times (CT/SkillAdvanceTests.cs:35-74).
- CT/NewcomerHintsTests.cs:61 `TempPath()`: `IDisposable` + delete, as CT/FavouritesTests.cs:6-14 (693 leftover files in $TMPDIR on 2026-12-10).
- Tile index `y * W + x` → `new TilePos(x, y).Index` in the files touched (E5).

## Proof
`dotnet test /Users/janimatkala/dev/nethack/dotnet/NetHack3D.Core.Tests`: same count, all green. `ls $TMPDIR/hints_test_* | wc -l` doesn't grow over a run.

## Comments
- `Fixtures.Map` fills every map array (some builders left Flags/Color/Chars empty: no Core code read them). `glyphFill` -1 by
  default, NewcomerHintsTests passes 0.
- U14: no copy helper. The copies are gone by building with the builder's parameters (hero, depth, invent, spells);
  `LockedDoorsTests.KnownLocked` builds its own Snapshot (hero, depth, the Core's message, the same door).
- MenuLine factories: `Head`, `Obj`, `Pick` (no separate `Text`: a text line is a `Head`). SpellQuestionTests keeps its full
  `SpellEntry` book (varied fields); ItemsListTests keeps its own wield menu (a different pack); ItemQuestionTests reuses its
  `WieldWithEverything()`. HereActionsTests keeps a one-line `Item(name, cls)` forward for floor things (no letter, glyph -1).
- E5 in the files touched; FogAndLightTests' image offsets go through a local `Px(x, y)`.
- Also: `LockedDoors.Unlocked/Knocked` for the two other retyped Core messages.
- Core 152 green; `hints_test_*` in $TMPDIR: 209 before and after a run.
