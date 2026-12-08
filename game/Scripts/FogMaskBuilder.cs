using Godot;
using NetHack3D.Core;

namespace NetHack3D;

public static class FogMaskBuilder
{
    public static Image Build(byte[] terrain, byte[] flags)
    {
        var data = FogMaskLogic.BuildBaseRgba8(terrain, flags);
        var img = Image.CreateFromData(FogMaskLogic.Cols, FogMaskLogic.Rows, false, Image.Format.Rgba8, data);
        img.Resize(FogMaskLogic.Cols * FogMaskLogic.Res, FogMaskLogic.Rows * FogMaskLogic.Res, Image.Interpolation.Cubic);
        return img;
    }

    public static Color AtTile(Image img, Vector2I tile) =>
        img.GetPixel(tile.X * FogMaskLogic.Res + FogMaskLogic.Res / 2, tile.Y * FogMaskLogic.Res + FogMaskLogic.Res / 2);

    public static Image BuildVisibility(byte[] terrain, byte[] flags)
    {
        var data = FogMaskLogic.BuildVisibilityRgba8(terrain, flags);
        return Image.CreateFromData(FogMaskLogic.Cols, FogMaskLogic.Rows, false, Image.Format.Rgba8, data);
    }

    public static Color VisAtTile(Image img, Vector2I tile) =>
        img.GetPixel(tile.X, tile.Y);
}
