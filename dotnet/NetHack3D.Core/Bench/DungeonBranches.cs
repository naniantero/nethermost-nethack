namespace NetHack3D.Core.Bench;

/// <summary>The dungeon branches a bench stop can name, by the name the stop files use.</summary>
public static class DungeonBranches
{
    /// <summary>Snapshot.Dnum of each branch: the order of dat/dungeon.lua's dungeons.</summary>
    public static readonly IReadOnlyDictionary<string, int> Numbers = new Dictionary<string, int>
    {
        ["Dungeons of Doom"] = 0,
        ["Gehennom"] = 1,
        ["Gnomish Mines"] = 2,
        ["The Quest"] = 3,
        ["Sokoban"] = 4,
        ["Fort Ludios"] = 5,
        ["Vlad's Tower"] = 6,
        ["The Elemental Planes"] = 7,
    };
}
