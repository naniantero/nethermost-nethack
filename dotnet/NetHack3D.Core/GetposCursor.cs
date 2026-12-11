namespace NetHack3D.Core;

/// <summary>What a key does while the Core waits in getpos.</summary>
public enum GetposKey
{
    ToCore,  // the Core moves its own cursor and publishes the new spot
    Confirm, // pick the cursor's tile: the UI clicks it
    Cancel,  // ESC
}

/// <summary>
/// The UI's cursor while the Core waits in getpos (`;`, `_`, jump, spell targets).
/// The mouse and stick move it here; keys go to the Core, whose newly published
/// spot the cursor follows. Confirming clicks the cursor's tile, which getpos takes
/// as the pick.
/// </summary>
public sealed class GetposCursor
{
    private TilePos _published;

    public TilePos At { get; private set; }

    public GetposCursor(TilePos start)
    {
        _published = start;
        At = start;
    }

    public void Point(TilePos tile)
    {
        if (tile.InBounds)
            At = tile;
    }

    public void Step(int dx, int dy)
    {
        At = new TilePos(
            Math.Clamp(At.X + dx, 0, MapConstants.Cols - 1),
            Math.Clamp(At.Y + dy, 0, MapConstants.Rows - 1));
    }

    /// <summary>The Core published its cursor; follow it only when it moved.</summary>
    public void Sync(TilePos published)
    {
        if (published == _published)
            return;
        _published = published;
        Point(published);
    }

    public static GetposKey KeyAction(int key) => key switch
    {
        '.' or ',' or ';' or ':' or '\r' or '\n' => GetposKey.Confirm,
        KeyCodes.Esc => GetposKey.Cancel,
        _ => GetposKey.ToCore,
    };
}
