namespace NetHack3D.Core;

/// <summary>
/// The part of the Level the full map shows: Tiles <see cref="X"/>…, <see cref="Y"/>… <see cref="Cols"/> × <see cref="Rows"/>,
/// each a square <see cref="Cell"/> px wide. <see cref="Fit"/> frames what is explored (and the Hero) with a margin, as
/// large as the room allows up to a cap, then widens the frame to fill the room: early in a Level the explored patch is
/// large in the middle, not small at its place in 80 × 21; a Level explored end to end shows whole.
/// </summary>
public sealed record MapFrame(int X, int Y, int Cols, int Rows, float Cell)
{
    /// <summary>Tiles kept round the explored ones, for the way on.</summary>
    public const int Margin = 2;

    /// <summary>The frame for a map drawn in <paramref name="width"/> × <paramref name="height"/> px, cells at most <paramref name="maxCell"/>.</summary>
    public static MapFrame Fit(MinimapModel m, float width, float height, float maxCell)
    {
        int x0 = MapConstants.Cols, y0 = MapConstants.Rows, x1 = -1, y1 = -1;
        void Take(int x, int y)
        {
            x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
            y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
        }
        for (int y = 0; y < MapConstants.Rows; y++)
        for (int x = 0; x < MapConstants.Cols; x++)
            if (m.CellAt(x, y) != MinimapCell.Unexplored)
                Take(x, y);
        foreach (var mk in m.Markers)
            Take(mk.At.X, mk.At.Y);
        if (x1 < 0) // a guard: Build always marks the Hero
            return Whole(width, height);

        x0 = Math.Max(0, x0 - Margin); x1 = Math.Min(MapConstants.Cols - 1, x1 + Margin);
        y0 = Math.Max(0, y0 - Margin); y1 = Math.Min(MapConstants.Rows - 1, y1 + Margin);
        int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
        float cell = Math.Min(maxCell, Math.Min(width / bw, height / bh));
        int cols = Math.Clamp((int)(width / cell), bw, MapConstants.Cols);
        int rows = Math.Clamp((int)(height / cell), bh, MapConstants.Rows);
        int fx = Math.Clamp(x0 - (cols - bw) / 2, 0, MapConstants.Cols - cols);
        int fy = Math.Clamp(y0 - (rows - bh) / 2, 0, MapConstants.Rows - rows);
        return new MapFrame(fx, fy, cols, rows, cell);
    }

    /// <summary>The whole Level as large as fits (getpos may pick an unexplored spot).</summary>
    public static MapFrame Whole(float width, float height) =>
        new(0, 0, MapConstants.Cols, MapConstants.Rows, Math.Min(width / MapConstants.Cols, height / MapConstants.Rows));

    /// <summary>The frame's size in px.</summary>
    public (float Width, float Height) Size => (Cols * Cell, Rows * Cell);

    /// <summary>Whether Tile <paramref name="t"/> is in the frame.</summary>
    public bool Contains(TilePos t) => t.X >= X && t.X < X + Cols && t.Y >= Y && t.Y < Y + Rows;

    /// <summary>The Tile in the frame nearest <paramref name="t"/>.</summary>
    public TilePos Clamp(TilePos t) => new(Math.Clamp(t.X, X, X + Cols - 1), Math.Clamp(t.Y, Y, Y + Rows - 1));

    /// <summary>The Tile under a point measured from the frame's top-left corner; null off the frame.</summary>
    public TilePos? TileAt(float px, float py)
    {
        if (px < 0 || py < 0 || px >= Cols * Cell || py >= Rows * Cell)
            return null;
        return new TilePos(X + (int)(px / Cell), Y + (int)(py / Cell));
    }

    /// <summary>Tile <paramref name="t"/>'s top-left corner from the frame's.</summary>
    public (float X, float Y) CornerOf(TilePos t) => ((t.X - X) * Cell, (t.Y - Y) * Cell);

    /// <summary>Tile <paramref name="t"/>'s centre from the frame's top-left corner.</summary>
    public (float X, float Y) CentreOf(TilePos t) => ((t.X - X + 0.5f) * Cell, (t.Y - Y + 0.5f) * Cell);
}
