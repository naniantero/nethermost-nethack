namespace NetHack3D.Core.Bench;

/// <summary>A fingerprint of a level's terrain, to tell a changed level from a changed cost.</summary>
public static class TerrainHash
{
    private const ulong Offset = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    /// <summary>FNV-1a 64 over the terrain bytes, as 16 lowercase hex chars.</summary>
    public static string Of(byte[] terrain)
    {
        var h = Offset;
        foreach (var b in terrain) h = (h ^ b) * Prime;
        return h.ToString("x16");
    }
}
