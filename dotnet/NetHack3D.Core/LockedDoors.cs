namespace NetHack3D.Core;

/// <summary>
/// Doors the Hero has found locked ("This door is locked."), per Level, until their Tile is no
/// longer a closed door. The Core's map draws a locked door as any closed door: only its message tells.
/// </summary>
public sealed class LockedDoors
{
    public const string Message = "This door is locked.";
    public const string Unlocked = "You succeed in unlocking the door.";
    public const string Knocked = "The door unlocks!"; // the knock spell, a wand of opening

    private readonly HashSet<(int Dnum, int Depth, TilePos Tile)> _known = new();

    /// <summary>
    /// Reads the Snapshot's new messages ("You succeed in unlocking the door." or "The door unlocks!" forgets it): the door just found locked (the Tile the last move aimed
    /// at when it is next to the Hero, else the only closed door next to the Hero), or null.
    /// </summary>
    public TilePos? Note(Snapshot s, TilePos? aimed)
    {
        _known.RemoveWhere(k => k.Dnum == s.Dnum && k.Depth == s.Depth && !IsClosedDoor(s, k.Tile));
        bool locked = s.Messages.Contains(Message);
        if (!locked && !s.Messages.Contains(Unlocked) && !s.Messages.Contains(Knocked))
            return null;
        TilePos? door = aimed is { } a && Beside(s, a)
            ? (IsClosedDoor(s, a) ? a : null)
            : TheOnlyDoorBeside(s); // no aim, or a travel that stopped at the door
        if (door is not { } d)
            return null;
        if (!locked)
        {
            _known.Remove((s.Dnum, s.Depth, d));
            return null;
        }
        _known.Add((s.Dnum, s.Depth, d));
        return d;
    }

    private static TilePos? TheOnlyDoorBeside(Snapshot s)
    {
        TilePos? found = null;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var t = s.Hero + new TilePos(dx, dy);
            if ((dx, dy) == (0, 0) || !IsClosedDoor(s, t))
                continue;
            if (found != null)
                return null;
            found = t;
        }
        return found;
    }

    /// <summary>A new game: no door is known locked.</summary>
    public void Clear() => _known.Clear();

    public bool IsLocked(Snapshot s, TilePos tile) =>
        IsClosedDoor(s, tile) && _known.Contains((s.Dnum, s.Depth, tile));

    private static bool Beside(Snapshot s, TilePos t) =>
        t != s.Hero && Math.Abs(t.X - s.Hero.X) <= 1 && Math.Abs(t.Y - s.Hero.Y) <= 1;

    private static bool IsClosedDoor(Snapshot s, TilePos t) =>
        t.InBounds && (TerrainKind)s.Terrain[t.Index] == TerrainKind.DoorClosed;
}
