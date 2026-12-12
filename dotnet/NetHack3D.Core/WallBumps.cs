namespace NetHack3D.Core;

/// <summary>
/// Walking into a wall: NetHack says nothing (its mention_walls option is off), so a bump looks like a dead key. The
/// second bump in a row into the same Tile says what it is, in mention_walls' words ("It's a wall."); the first stays
/// silent, as NetHack's (agent-tester issue 33, developer's choice 2026-12-12). A bump: a move aimed at a Tile beside
/// the Hero, and the next settled Snapshot has her on the same Tile on the same turn, with no message, and that Tile
/// is a wall, solid stone, a tree or bars, or the move was diagonal into or out of an open door (agent-tester issue 49, 2026-12-12).
/// </summary>
public sealed class WallBumps
{
    /// <summary>Bumps in a row into one Tile before it is named.</summary>
    public const int SaidAt = 2;

    private TilePos? _hero;
    private int _turn = -1;
    private TilePos? _tile;
    private int _count;

    /// <summary>A settled Snapshot and the Tile the last move aimed at (or null): the words to show, or null.</summary>
    public string? Note(Snapshot s, TilePos? aimed)
    {
        int turn = StatusLine.Turn(s);
        bool bump = aimed is { } a && _hero == s.Hero && _turn == turn && s.Messages.Count == 0 && Beside(s.Hero, a)
                    && a.InBounds && Words(s, a) != null;
        _hero = s.Hero;
        _turn = turn;
        if (!bump)
        {
            _tile = null;
            _count = 0;
            return null;
        }
        _count = _tile == aimed ? _count + 1 : 1;
        _tile = aimed;
        return _count == SaidAt ? Words(s, aimed!.Value) : null;
    }

    /// <summary>A new game: no bump in a row.</summary>
    public void Clear()
    {
        _hero = null;
        _turn = -1;
        _tile = null;
        _count = 0;
    }

    /// <summary>NetHack's mention_walls words for what stops a move from the Hero's Tile to <paramref name="to"/>
    /// (hack.c test_move), or null. A door without a door (or a broken one) lets a diagonal through, an open one doesn't.</summary>
    private static string? Words(Snapshot s, TilePos to)
    {
        var t = (TerrainKind)s.Terrain[to.Index];
        bool diagonal = to.X != s.Hero.X && to.Y != s.Hero.Y;
        if (diagonal && t == TerrainKind.DoorOpen)
            return "You can't move diagonally into an intact doorway.";
        // NetHack looks at the Tile ahead first: stone beside a door is "solid stone", not the door the Hero stands in.
        return Words(t) ?? (diagonal && s.Hero.InBounds && (TerrainKind)s.Terrain[s.Hero.Index] == TerrainKind.DoorOpen
            ? "You can't move diagonally out of an intact doorway."
            : null);
    }

    private static string? Words(TerrainKind t) => t switch
    {
        TerrainKind.Wall => "It's a wall.",
        TerrainKind.Stone => "It's solid stone.",
        TerrainKind.Tree => "It's a tree.",
        TerrainKind.Bars => "You cannot pass through the bars.",
        _ => null,
    };

    private static bool Beside(TilePos a, TilePos b) =>
        a != b && Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1;
}
