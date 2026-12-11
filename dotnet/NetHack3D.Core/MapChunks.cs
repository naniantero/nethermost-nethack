using System;

namespace NetHack3D.Core;

/// <summary>
/// The map cut into fixed rectangles of Tiles, so the view can draw a Level's blocks as one MultiMesh per chunk: the
/// renderer culls a MultiMesh only as a whole, so one per Level would draw every known Tile in every pass, torch shadow
/// faces included, however little of it is on screen.
/// </summary>
public static class MapChunks
{
    /// <summary>Tiles across one chunk: 80 × 21 splits into 8 × 3 chunks of 10 × 7, none ragged. A torch's shadow (reach 4.5
    /// Tiles) and a phone screen then each touch a few chunks: 4.66M triangles a frame fell to 0.29M on a 24-room Level.</summary>
    public const int Width = 10;

    /// <summary>Tiles down one chunk; see <see cref="Width"/>.</summary>
    public const int Height = 7;

    private const int Across = (MapConstants.Cols + Width - 1) / Width;
    private const int Down = (MapConstants.Rows + Height - 1) / Height;

    /// <summary>How many chunks the map has.</summary>
    public const int Count = Across * Down;

    /// <summary>The chunk holding Tile (x, y), row-major; off-map Tiles go to the nearest edge chunk.</summary>
    public static int Of(int x, int y)
    {
        x = Math.Clamp(x, 0, MapConstants.Cols - 1);
        y = Math.Clamp(y, 0, MapConstants.Rows - 1);
        return y / Height * Across + x / Width;
    }
}
