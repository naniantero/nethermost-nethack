using Godot;

namespace NetHack3D;

/// <summary>
/// NetHack's 16-colour glyph palette, for glyphs on the HUD and colours in the 3D view.
/// </summary>
public static class NetHackPalette
{
    public static readonly Color[] Colors =
    {
        new(0.35f, 0.35f, 0.5f),  new(0.8f, 0.15f, 0.15f), new(0.2f, 0.7f, 0.2f),  new(0.6f, 0.4f, 0.15f),
        new(0.25f, 0.35f, 0.9f),  new(0.7f, 0.2f, 0.7f),   new(0.2f, 0.7f, 0.7f),  new(0.75f, 0.75f, 0.75f),
        new(1.0f, 1.0f, 1.0f),    new(1.0f, 0.55f, 0.1f),  new(0.4f, 1.0f, 0.4f),  new(1.0f, 1.0f, 0.3f),
        new(0.45f, 0.6f, 1.0f),   new(1.0f, 0.45f, 1.0f),  new(0.45f, 1.0f, 1.0f), new(1.0f, 1.0f, 1.0f),
    };

    /// <summary>NetHack's CLR_GRAY (7): the colour a menu glyph takes when the Core sends none.</summary>
    public const int Gray = 7;

    public static Color At(int index) => Colors[index & 15];
}
