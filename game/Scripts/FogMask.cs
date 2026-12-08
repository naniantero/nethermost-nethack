using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The fog-of-war mask the block shader samples by world position: R in view
/// (F_CANSEE), G lit (F_LIT and F_SEEN), B and A reserved. Blurred so the values
/// blend roundly across Tile edges instead of switching per Tile.
/// </summary>
[GlobalClass]
public partial class FogMask : RefCounted
{
    public const int Res = FogMaskLogic.Res;
    public const int Cols = FogMaskLogic.Cols;
    public const int Rows = FogMaskLogic.Rows;

    // GDScript-compatible constant getters
    public static int res() => Res;

    public static Image Build(byte[] terrain, byte[] flags)
    {
        var data = FogMaskLogic.BuildBaseRgba8(terrain, flags);
        var img = Image.CreateFromData(Cols, Rows, false, Image.Format.Rgba8, data);
        img.Resize(Cols * Res, Rows * Res, Image.Interpolation.Cubic);
        return img;
    }

    public static Image build(byte[] terrain, byte[] flags) => Build(terrain, flags);

    /// <summary>
    /// The mask value at a Tile's centre.
    /// </summary>
    public static Color AtTile(Image img, Vector2I tile) =>
        img.GetPixel(tile.X * Res + Res / 2, tile.Y * Res + Res / 2);

    public static Color at_tile(Image img, Vector2I tile) => AtTile(img, tile);

    /// <summary>
    /// Crisp per-Tile visibility mask (Cols x Rows, nearest-filtered in the shader):
    /// R = 255 for seen open ground, G = 128/255 for closed door axis, B = 255 for unexplored.
    /// </summary>
    public static Image BuildVisibility(byte[] terrain, byte[] flags)
    {
        var data = FogMaskLogic.BuildVisibilityRgba8(terrain, flags);
        return Image.CreateFromData(Cols, Rows, false, Image.Format.Rgba8, data);
    }

    public static Image build_visibility(byte[] terrain, byte[] flags) => BuildVisibility(terrain, flags);

    public static Color VisAtTile(Image img, Vector2I tile) =>
        img.GetPixel(tile.X, tile.Y);

    public static Color vis_at_tile(Image img, Vector2I tile) => VisAtTile(img, tile);
}
