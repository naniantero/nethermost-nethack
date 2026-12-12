namespace NetHack3D.Core.Bench;

/// <summary>One thing the soak bot does: a key, or a travel click (Travel set; Key is then meaningless, <see cref="SoakBot.NoKey"/>). Label is for the last-20 log.</summary>
public sealed record BotAction(int Key, TilePos? Travel, string Label);

/// <summary>
/// The soak runs' random player. Its choices depend only on its own seeded RNG and the Snapshots it is shown.
/// It never yields Q, S, M-q or '#'.
/// </summary>
public sealed class SoakBot(ulong seed)
{
    /// <summary>The Key of a travel action, which sends no key.</summary>
    public const int NoKey = 0;

    private const double DownChance = 0.30, UpChance = 0.10;
    private const int MovePct = 55, TravelPct = 15, SearchPct = 15, PickupPct = 10; // the rest waits

    private readonly Random _rng = new(unchecked((int)(seed ^ (seed >> 32))));
    private readonly CoreQuestion _question = new();

    /// <summary>True once the bot has met the same question <see cref="CoreQuestion.StuckAfter"/> times in a row.</summary>
    public bool Stuck => _question.Stuck;

    /// <summary>The bot's next key or travel click for what the game shows now.</summary>
    public BotAction Next(Snapshot snap)
    {
        _question.See(snap);

        if (CoreQuestion.IsDie(snap)) return Key('y');
        if (snap.Menu is not null) return new BotAction(KeyCodes.Esc, null, "esc menu");
        if (snap.TextInput is not null) return new BotAction(KeyCodes.Esc, null, "esc text");
        if (snap.Getpos is not null) return new BotAction(KeyCodes.Esc, null, "esc getpos");
        if (snap.Prompt.Length > 0) return new BotAction(KeyCodes.Esc, null, "esc prompt");

        var here = Hero(snap);
        if (here == TerrainKind.StairsDown && _rng.NextDouble() < DownChance) return Key('>');
        if (here == TerrainKind.StairsUp && _rng.NextDouble() < UpChance) return Key('<');

        int roll = _rng.Next(100);
        if (roll < MovePct)
        {
            char m = Move();
            return Key(_rng.Next(2) == 0 ? m : char.ToUpperInvariant(m));
        }
        roll -= MovePct;
        if (roll < TravelPct) return Travel(snap) ?? Key(Move());
        roll -= TravelPct;
        if (roll < SearchPct) return Key('s');
        roll -= SearchPct;
        return roll < PickupPct ? Key(',') : Key('.');
    }

    private char Move() => TileCommands.MoveKeys[_rng.Next(TileCommands.MoveKeys.Count)].Key;

    private static TerrainKind Hero(Snapshot snap) =>
        snap.Hero.InBounds && snap.Hero.Index < snap.Terrain.Length ? (TerrainKind)snap.Terrain[snap.Hero.Index] : TerrainKind.None;

    private BotAction? Travel(Snapshot snap)
    {
        var targets = new List<int>();
        for (int i = 0; i < snap.Terrain.Length; i++)
            if (snap.Terrain[i] is (byte)TerrainKind.Floor or (byte)TerrainKind.Corridor) targets.Add(i);
        if (targets.Count == 0) return null;
        var t = TilePos.FromIndex(targets[_rng.Next(targets.Count)]);
        return new BotAction(NoKey, t, $"travel {t.X},{t.Y}");
    }

    private static BotAction Key(char c) => new(c, null, $"key {c}");
}
