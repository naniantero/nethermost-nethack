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

    /// <summary>The `key=value` lines of the INI at `path` (quotes trimmed; sections and other lines skipped); none when it is missing.</summary>
    public static IEnumerable<(string Key, string Value)> ReadValues(string path)
    {
        if (!File.Exists(path))
            yield break;
        foreach (string raw in File.ReadAllLines(path))
        {
            int eq = raw.IndexOf('=');
            if (eq >= 0)
                yield return (raw[..eq].Trim(), raw[(eq + 1)..].Trim().Trim('"'));
        }
    }
}
