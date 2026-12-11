namespace NetHack3D.Core;

/// <summary>
/// Which model a kill takes: the Core reports the kill on a Tile, but the model drawn for that monster may still
/// stand a few Tiles back. Pure: LevelView plays the death on the model picked.
/// </summary>
public static class Kills
{
    /// <summary>How far (Tiles) a model can stand from its kill and still be the one that dies.</summary>
    public const float Reach = 3.0f;

    private const float ReachSlack = 0.01f; // a model exactly Reach away still counts

    /// <summary>
    /// The Tile of the model (of <paramref name="models"/>: each model's Tile and monster index) that dies from a kill
    /// of monster <paramref name="mon"/> (-1: unknown) on <paramref name="kill"/>, or null: the model on that Tile if
    /// it is that monster (any, when unknown), else the nearest one of that monster within <see cref="Reach"/> whose
    /// Tile no longer shows it (the first listed of equals).
    /// </summary>
    public static TilePos? DyingModel(TilePos kill, int mon, IReadOnlyList<(TilePos Tile, int Mon)> models, ReadOnlySpan<int> monsters)
    {
        for (int i = 0; i < models.Count; i++)
        {
            if (models[i].Tile == kill)
            {
                if (mon < 0 || models[i].Mon == mon)
                    return kill;
                break;
            }
        }
        TilePos? best = null;
        float bestD = Reach + ReachSlack;
        for (int i = 0; i < models.Count; i++)
        {
            var (t, m) = models[i];
            if (m != mon || monsters[t.Index] == mon)
                continue;
            float dx = t.X - kill.X, dy = t.Y - kill.Y;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < bestD)
            {
                best = t;
                bestD = d;
            }
        }
        return best;
    }
}
