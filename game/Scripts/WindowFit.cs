using Godot;

namespace NetHack3D;

/// <summary>
/// The game's window: it opens at most of the screen, and the HUD grows with it. The HUD is laid out for
/// <see cref="Reference"/> (1280×800, the size its tests and shots use); a bigger window scales the 2D
/// (content scale factor, fonts drawn at the new size, the 3D still at full resolution), so a Retina screen
/// or a big monitor shows it at the same proportion. It never shrinks under 1: a small window keeps the HUD's
/// own small-window layout. On a phone or tablet the screen's own point scale is the floor instead (3 on a
/// recent iPhone: the size other iOS apps draw at), since a desktop-sized HUD there is a few millimetres tall.
/// Only the real game does this; tests and previews keep their pixel sizes.
/// </summary>
public static class WindowFit
{
    public static readonly Vector2 Reference = new(1280, 800);
    private const float ScreenShare = 0.85f; // the window's share of the screen's usable area at start
    private const float AndroidBaseDpi = 160f; // Android's dp: one point at 160 dpi

    /// <summary>Whether the game runs on a phone or tablet (iOS, Android).</summary>
    public static bool Mobile => OS.HasFeature("mobile");

    /// <summary>The HUD's scale for a window of `size` pixels on a screen whose points are `pointScale` pixels.</summary>
    public static float Factor(Vector2I size, float pointScale = 1f) =>
        Mathf.Max(pointScale, Mathf.Min(size.X / Reference.X, size.Y / Reference.Y));

    /// <summary>
    /// Pixels per point on a phone or tablet: iOS's own scale, Android's dp (160 dpi); 1 on a desktop.
    /// </summary>
    private static float PointScale()
    {
        if (!Mobile)
            return 1f;
        return OS.GetName() == "iOS" ? DisplayServer.ScreenGetScale() : DisplayServer.ScreenGetDpi() / AndroidBaseDpi;
    }

    /// <summary>Sizes and centres the window on its screen, then keeps the HUD's scale following its size.</summary>
    public static void Apply(Window w)
    {
        if (DisplayServer.GetName() != "headless" && w.Mode == Window.ModeEnum.Windowed)
        {
            var usable = DisplayServer.ScreenGetUsableRect(w.CurrentScreen);
            var size = (Vector2I)((Vector2)usable.Size * ScreenShare);
            w.Size = size;
            w.Position = usable.Position + (usable.Size - size) / 2;
        }
        Fit(w);
        w.SizeChanged += () => Fit(w);
    }

    private static void Fit(Window w)
    {
        float f = Factor(w.Size, PointScale());
        if (Mathf.IsEqualApprox(w.ContentScaleFactor, f))
            return;
        w.ContentScaleFactor = f;
        if (OS.IsDebugBuild())
            GD.Print($"window {w.Size.X}×{w.Size.Y} px, HUD scale {f:0.00}");
    }
}
