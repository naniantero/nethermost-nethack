# 15 — Item-name surgery lives in the Core's ItemsList

Status: resolved
Category: dup / core (test-first, `mattpocock-skills:tdd`)
Risk: low-medium. The copies disagree on the count ("3 daggers": `ShortName` drops it, `RowName` keeps it): pin today's output of each call site in a Core test before moving, and keep each site's output.
Audit: hud-views-a #33, #34, #44; hud-views-b §2 (article stripping), §3 (GetposView capitalise), §4 (NoArticle); main-bridge-core 2.12

## Sites
- Article regex ×3: C/ItemsList.cs:33 (`Article`), S/ItemText.cs:15 (`ArticleRegex`), S/MenuOverlay.cs:410-411 `NoArticle` (compiled per call; also called by S/HerePanel.cs:266).
- S/ItemText.cs:69-84 `ShortName` (users: S/ContextList.cs:46, S/FavouritesView.cs:268, S/CharacterSheetView.cs:372) beside C/ItemsList.cs `RowName`/`WornAs` (tested in CT/ItemsListTests.cs).
- S/ItemText.cs:87 `Capitalise` forwards to `ItemsList.Capitalise`; S/SpellsView.cs:452 calls the Core one directly; S/GetposView.cs:137 capitalises by hand.

## Canonical
C/ItemsList.cs (Core, tested).

## Change
1. Core tests first: `ItemsList.ShortName` and `ItemsList.NoArticle` with the cases the three view sites produce today (article, BUC word, count, "(being worn)").
2. Move both into ItemsList on the one compiled `Article` regex; delete the view copies; call sites use the Core names.
3. Delete `ItemText.Capitalise`; callers use `ItemsList.Capitalise` (S/ItemsView.cs:645, 699; S/MenuOverlay.cs:400; S/HerePanel.cs:266; S/GetposView.cs:137).

## Proof
New Core tests green; `-- menu`, `-- hub`, `-- sheet`, `-- favs`, `-- getpos`.

## Comments
- Core tests first (`ItemsListTests`: ShortName, NoArticle), red, then `ItemsList.ShortName`/`NoArticle`; view copies
  (`ItemText.ShortName`, `ArticleRegex`, `ItemText.Capitalise`, `MenuOverlay.NoArticle`) deleted; callers use `ItemsList.*`.
- ShortName keeps the view copy's one article-or-count prefix (`ArticleOrCount`), then the BUC word through the existing `Buc`
  regex: same output for every name NetHack writes (they differ only on "a 3 blessed …" or two BUC words, which it never writes).
- GetposView: `ItemsList.Capitalise` ups the first letter, the old code the first character; the text is "You", "locked door"
  or a glyph name, none of which starts with a non-letter.
- design-system.md names `ItemsList.Capitalise`.
- Proof: core 154 (+2), build 0 errors, mesh 204, level 160, parser 26, menu 16, ring 8, hub 69, sheet 28, favs 26, getpos 17.
