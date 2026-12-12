namespace NetHack3D.Core;

/// <summary>
/// Monsters in view that may fight the Hero: any monster glyph but a tame one (the Core's map names pets "tame …").
/// </summary>
public static class Hostiles
{
    /// <summary>Whether a monster glyph named <paramref name="name"/> may be hostile: any but a tame one.</summary>
    public static bool IsHostileName(string name) =>
        name != "" && !IsPetName(name);

    /// <summary>Whether a glyph named <paramref name="name"/> is the Hero's pet: the Core's map names it "tame …".</summary>
    public static bool IsPetName(string name) => name.StartsWith(CoreText.Tame, StringComparison.Ordinal);

    /// <summary>Whether the Hero sees a hostile on a Tile next to the Hero's: a fight is on.</summary>
    public static bool Beside(Snapshot s, Func<int, string> glyphName)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var t = s.Hero + new TilePos(dx, dy);
            if ((dx, dy) == (0, 0) || !t.InBounds || !MapConstants.CanSee(s.Flags, t.Index))
                continue;
            if ((GlyphClass)s.GClass[t.Index] == GlyphClass.Monster && IsHostileName(glyphName(s.Glyphs[t.Index])))
                return true;
        }
        return false;
    }
}
