using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The fog-of-war mask the block shader samples by world position: R in view
/// (TileFlags.CanSee), G lit (TileFlags.Lit and Seen), B and A reserved. Blurred so the values
/// blend roundly across Tile edges instead of switching per Tile.
/// </summary>
public static class FogMask
{
    public const int Res = FogMaskLogic.Res;

    public static Image Build(byte[] terrain, byte[] flags)
    {
        var data = FogMaskLogic.BuildBaseRgba8(terrain, flags);
        var img = Image.CreateFromData(MapConstants.Cols, MapConstants.Rows, false, Image.Format.Rgba8, data);
        img.Resize(MapConstants.Cols * Res, MapConstants.Rows * Res, Image.Interpolation.Cubic);
        return img;
    }

    /// <summary>
    /// The mask value at a Tile's centre.
    /// </summary>
    public static Color AtTile(Image img, Vector2I tile) =>
        img.GetPixel(tile.X * Res + Res / 2, tile.Y * Res + Res / 2);

    /// <summary>
    /// Crisp per-Tile visibility mask (Cols x Rows, nearest-filtered in the shader):
    /// R = 255 for seen open ground, G = 128/255 for closed door axis, B = 255 for unexplored, A = known TerrainKind byte.
    /// </summary>
    public static Image BuildVisibility(byte[] terrain, byte[] flags)
    {
        var data = FogMaskLogic.BuildVisibilityRgba8(terrain, flags);
        return Image.CreateFromData(MapConstants.Cols, MapConstants.Rows, false, Image.Format.Rgba8, data);
    }

    public static Color VisAtTile(Image img, Vector2I tile) =>
        img.GetPixel(tile.X, tile.Y);
}
