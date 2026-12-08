namespace NetHack3D.Core;

/// <summary>
/// Pure RGBA8 mask computation for FogMask:
/// - Base fog mask (C x R, upscaled by Godot Image cubic resize): R in view, G lit &amp; seen.
/// - Crisp visibility mask (C x R): R open seen ground, G closed door axis (128 X / 255 Z), B unexplored.
/// </summary>
public static class FogMaskLogic
{
    public const int Res = 4;
    public const int Cols = MapConstants.Cols;
    public const int Rows = MapConstants.Rows;

    public static byte[] BuildBaseRgba8(ReadOnlySpan<byte> terrain, ReadOnlySpan<byte> flags)
    {
        int n = Cols * Rows;
        var view = new float[n];
        var lit = new float[n];
        for (int i = 0; i < n; i++)
        {
            byte f = flags[i];
            view[i] = (f & (byte)TileFlags.CanSee) != 0 ? 1.0f : 0.0f;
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
        var data = new byte[Cols * Rows * 4];
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Cols; x++)
            {
                int i = y * Cols + x;
                var t = (TerrainKind)terrain[i];
                byte f = flags[i];
                bool seen = (f & ((byte)TileFlags.Seen | (byte)TileFlags.CanSee)) != 0;
                bool open = t != TerrainKind.Stone
                    && t != TerrainKind.Wall
                    && t != TerrainKind.DoorClosed
                    && (t != TerrainKind.None || seen);
                bool unexplored = (t == TerrainKind.Stone || t == TerrainKind.None) && !seen;
                byte doorAxis = 0;
                if (t == TerrainKind.DoorClosed)
                {
                    bool inRow = MapConstants.IsWall(terrain, x - 1, y) || MapConstants.IsWall(terrain, x + 1, y);
                    doorAxis = inRow ? (byte)128 : (byte)255;
                }
                data[i * 4] = open ? (byte)255 : (byte)0;
                data[i * 4 + 1] = doorAxis;
                data[i * 4 + 2] = unexplored ? (byte)255 : (byte)0;
                data[i * 4 + 3] = 255;
            }
        }
        return data;
    }

    private static float[] Dilate(float[] v, ReadOnlySpan<byte> terrain)
    {
        var result = (float[])v.Clone();
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Cols; x++)
            {
                var t = (TerrainKind)terrain[y * Cols + x];
                if (t != TerrainKind.None && t != TerrainKind.Stone)
                    continue;
                float m = 0.0f;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = y + dy;
                    if (ny < 0 || ny >= Rows) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx;
                        if (nx < 0 || nx >= Cols) continue;
                        float nv = v[ny * Cols + nx];
                        if (nv > m) m = nv;
                    }
                }
                result[y * Cols + x] = m;
            }
        }
        return result;
    }

    private static float[] Blur(float[] v)
    {
        var h = new float[Cols * Rows];
        for (int y = 0; y < Rows; y++)
        {
            int row = y * Cols;
            for (int x = 0; x < Cols; x++)
            {
                int xm = Math.Max(x - 1, 0);
                int xp = Math.Min(x + 1, Cols - 1);
                h[row + x] = (v[row + xm] + 2.0f * v[row + x] + v[row + xp]) * 0.25f;
            }
        }

        var result = new float[Cols * Rows];
        for (int y = 0; y < Rows; y++)
        {
            int ym = Math.Max(y - 1, 0) * Cols;
            int y0 = y * Cols;
            int yp = Math.Min(y + 1, Rows - 1) * Cols;
            for (int x = 0; x < Cols; x++)
                result[y0 + x] = (h[ym + x] + 2.0f * h[y0 + x] + h[yp + x]) * 0.25f;
        }
        return result;
    }
}
