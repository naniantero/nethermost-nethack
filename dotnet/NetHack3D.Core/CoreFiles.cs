namespace NetHack3D.Core;

/// <summary>Files the Core keeps for the player (Favourites, hints).</summary>
internal static class CoreFiles
{
    /// <summary>Writes `text` to `path`, making its folder first: a fresh install has none.</summary>
    public static void WriteAll(string path, string text)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, text);
    }
}
