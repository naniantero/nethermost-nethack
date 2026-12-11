namespace NetHack3D.Core;

/// <summary>
/// Pure RGBA8 mask computation for FogMask:
/// - Base fog mask (C x R, upscaled by Godot Image cubic resize): R in view, G lit &amp; seen.
/// - Crisp visibility mask (C x R): R open seen ground, G closed door axis (128 X / 255 Z), B unexplored, A remembered terrain for liquid banks.
/// </summary>
public static class FogMaskLogic
{
    public const int Res = 4;

    public static byte[] BuildBaseRgba8(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags)
    {
        int n = MapConstants.TileCount;
        var view = new float[n];
        var lit = new float[n];
        for (int i = 0; i < n; i++)
        {
            byte f = flags[i];
            view[i] = MapConstants.CanSee(flags, i) ? 1.0f : 0.0f;
            lit[i] = (f & (byte)TileFlags.Lit) != 0 && (f & (byte)TileFlags.Seen) != 0 ? 1.0f : 0.0f;
        }

        view = Blur(Dilate(view, terrain));
        lit = Blur(Dilate(lit, terrain));

        var data = new byte[n * 4];
        for (int i = 0; i < n; i++)
        {
            data[i * 4] = (byte)Math.Clamp((int)MathF.Round(view[i] * 255.0f), 0, 255);
            data[i * 4 + 1] = (byte)Math.Clamp((int)MathF.Round(lit[i] * 255.0f), 0, 255);
            data[i * 4 + 3] = 255;
        }
        return data;
    }

    public static byte[] BuildVisibilityRgba8(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags)
    {
        var data = new byte[MapConstants.TileCount * 4];
        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                int i = y * MapConstants.Cols + x;
                var t = (TerrainKind)terrain[i];
                bool seen = MapConstants.Known(flags, i);
                bool open = t != TerrainKind.Stone
                    && t != TerrainKind.Wall
                    && t != TerrainKind.DoorClosed
                    && (t != TerrainKind.None || seen);
                bool unexplored = (t == TerrainKind.Stone || t == TerrainKind.None) && !seen;
                byte doorAxis = 0;
                if (t == TerrainKind.DoorClosed)
                {
                    doorAxis = MapConstants.DoorInRow(terrain, x, y) ? (byte)128 : (byte)255;
                }
                data[i * 4] = open ? (byte)255 : (byte)0;
                data[i * 4 + 1] = doorAxis;
                data[i * 4 + 2] = unexplored ? (byte)255 : (byte)0;
                data[i * 4 + 3] = seen ? (byte)t : (byte)TerrainKind.None;
            }
        }
        return data;
    }

    private static float[] Dilate(float[] v, ReadOnlySpan<byte> terrain)
    {
        var result = (float[])v.Clone();
        for (int y = 0; y < MapConstants.Rows; y++)
        {
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                var t = (TerrainKind)terrain[y * MapConstants.Cols + x];
                if (t != TerrainKind.None && t != TerrainKind.Stone)
                    continue;
                float m = 0.0f;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = y + dy;
                    if (ny < 0 || ny >= MapConstants.Rows) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx;
                        if (nx < 0 || nx >= MapConstants.Cols) continue;
                        float nv = v[ny * MapConstants.Cols + nx];
                        if (nv > m) m = nv;
                    }
                }
                result[y * MapConstants.Cols + x] = m;
            }
        }
        return result;
    }

    private static float[] Blur(float[] v)
    {
        var h = new float[MapConstants.TileCount];
        for (int y = 0; y < MapConstants.Rows; y++)
        {
            int row = y * MapConstants.Cols;
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                int xm = Math.Max(x - 1, 0);
                int xp = Math.Min(x + 1, MapConstants.Cols - 1);
                h[row + x] = (v[row + xm] + 2.0f * v[row + x] + v[row + xp]) * 0.25f;
            }
        }

        var result = new float[MapConstants.TileCount];
        for (int y = 0; y < MapConstants.Rows; y++)
        {
            int ym = Math.Max(y - 1, 0) * MapConstants.Cols;
            int y0 = y * MapConstants.Cols;
            int yp = Math.Min(y + 1, MapConstants.Rows - 1) * MapConstants.Cols;
            for (int x = 0; x < MapConstants.Cols; x++)
                result[y0 + x] = (h[ym + x] + 2.0f * h[y0 + x] + h[yp + x]) * 0.25f;
        }
        return result;
    }
}
