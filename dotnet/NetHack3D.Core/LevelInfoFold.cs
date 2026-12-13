namespace NetHack3D.Core;

/// <summary>
/// Whether LevelInfo (the top-left row's Dlvl, Turn, Gold and Armor) is folded to its Dlvl tile: the player's choice, a
/// tap on the panel or the Display page's switch (developer's choice 2026-12-13). Saved at once.
/// </summary>
public sealed class LevelInfoFold
{
    private readonly string _path;

    /// <summary>Only the Dlvl tile shows.</summary>
    public bool Folded { get; private set; }

    /// <summary>Reads the saved choice at `path` (Godot ConfigFile-compatible INI); missing or unreadable is unfolded.</summary>
    public LevelInfoFold(string path)
    {
        _path = path;
        foreach (var (key, val) in CoreFiles.ReadValues(_path))
        {
            if (key == "folded" && bool.TryParse(val, out bool f))
                Folded = f;
        }
    }

    /// <summary>Folds an unfolded panel, unfolds a folded one, and saves.</summary>
    public void Toggle()
    {
        Folded = !Folded;
        CoreFiles.WriteAll(_path, $"[level_info]\nfolded={(Folded ? "true" : "false")}\n");
    }
}
