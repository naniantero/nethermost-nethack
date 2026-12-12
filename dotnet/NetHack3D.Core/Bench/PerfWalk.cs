namespace NetHack3D.Core.Bench;

/// <summary>The perf walk's rules over a Snapshot, beside <see cref="PerfRoute"/>'s targets.</summary>
public static class PerfWalk
{
    /// <summary>
    /// The move key into what stops a travel next to the Hero, or null: a monster (moving into it attacks), else a closed
    /// door straight ahead (moving into it opens it; doors can't be entered diagonally). Looked for in
    /// <see cref="TileCommands.MoveKeys"/> order. Travel neither attacks nor opens doors, so either would block the walk.
    /// </summary>
    public static char? BlockerKey(Snapshot s)
    {
        foreach (var m in TileCommands.MoveKeys)
        {
            var p = s.Hero + m.Step;
            if (p.InBounds && s.Monsters[p.Index] >= 0)
                return m.Key;
        }
        foreach (var m in TileCommands.MoveKeys)
        {
            var p = s.Hero + m.Step;
            if (Straight(m.Step) && p.InBounds && (TerrainKind)s.Terrain[p.Index] == TerrainKind.DoorClosed)
                return m.Key;
        }
        return null;
    }

    private static bool Straight(TilePos step) => step.X == 0 || step.Y == 0;
}
