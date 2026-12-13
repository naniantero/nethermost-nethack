using Godot;

namespace NetHack3D;

/// <summary>
/// The game's window: it opens at most of the screen (no wider than 16:9), and the HUD grows with it. The HUD is laid out for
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
    private const float MaxStartAspect = 16f / 9f; // the widest the window opens (the project's viewport's shape)
    private const float AndroidBaseDpi = 160f; // Android's dp: one point at 160 dpi

    private static readonly bool MobileDevice = OS.HasFeature("mobile"); // read once: the keyboard's height is polled per frame

    /// <summary>A test's stand-in for a phone or tablet on a desktop (the phone tester): the HUD and camera behave as on one; null reads the platform.</summary>
    public static bool? MobileForTests { get; set; }

    /// <summary>Whether the game runs on a phone or tablet (iOS, Android), or a test plays one (<see cref="MobileForTests"/>).</summary>
    public static bool Mobile => MobileForTests ?? MobileDevice;

    /// <summary>A test's stand-in for a phone's insets (a desktop run has none); null reads the screen's.</summary>
    public static SafeInsets? InsetsForTests { get; set; }

    /// <summary>
    /// The window's margins the HUD keeps clear, in HUD points: a phone's camera cutout (the Dynamic Island, at the
    /// left or right in landscape) and its home indicator at the bottom; none on a desktop.
    /// </summary>
    public static SafeInsets Insets()
    {
        if (InsetsForTests is { } t)
            return t;
        if (!Mobile || Engine.GetMainLoop() is not SceneTree { Root: { } w })
            return default;
        Rect2I safe = DisplayServer.GetDisplaySafeArea(); // pixels; the game's window is the whole screen here
        float f = w.ContentScaleFactor;
        return new SafeInsets(
            Mathf.Max(0, safe.Position.X) / f, Mathf.Max(0, safe.Position.Y) / f,
            Mathf.Max(0, w.Size.X - safe.End.X) / f, Mathf.Max(0, w.Size.Y - safe.End.Y) / f);
    }

    /// <summary>A test's stand-in for a phone's on-screen keyboard height, in HUD points; null reads the screen's.</summary>
    public static float? KeyboardForTests { get; set; }

    /// <summary>
    /// How far the on-screen keyboard (a phone's, while a text field has focus) reaches up from the window's bottom, in
    /// HUD points; 0 when it is down, and always on a desktop.
    /// </summary>
    public static float KeyboardHeight()
    {
        if (KeyboardForTests is { } t)
            return t;
        if (!MobileDevice || Engine.GetMainLoop() is not SceneTree { Root: { } w })
            return 0;
        return DisplayServer.VirtualKeyboardGetHeight() / w.ContentScaleFactor;
    }

    /// <summary>The HUD's scale for a window of `size` pixels on a screen whose points are `pointScale` pixels.</summary>
    public static float Factor(Vector2I size, float pointScale = 1f) =>
        Mathf.Max(pointScale, Mathf.Min(size.X / Reference.X, size.Y / Reference.Y));

    /// <summary>
    /// Pixels per point on a phone or tablet: iOS's own scale, Android's dp (160 dpi); 1 on a desktop.
    /// </summary>
    private static float PointScale()
    {
        if (!MobileDevice) // the real screen's points, also under MobileForTests
            return 1f;
        return OS.GetName() == "iOS" ? DisplayServer.ScreenGetScale() : DisplayServer.ScreenGetDpi() / AndroidBaseDpi;
    }

    /// <summary>
    /// The window's size as the game opens on a screen whose usable area is `usable` pixels: ScreenShare of it, no wider
    /// than MaxStartAspect (an ultrawide screen opens a 16:9 window in its middle, not a band across it).
    /// </summary>
    public static Vector2I StartSize(Vector2I usable)
    {
        var size = (Vector2)usable * ScreenShare;
        return new Vector2I(Mathf.RoundToInt(Mathf.Min(size.X, size.Y * MaxStartAspect)), Mathf.RoundToInt(size.Y));
    }

    /// <summary>Sizes and centres the window on its screen, then keeps the HUD's scale following its size.</summary>
    public static void Apply(Window w)
    {
        if (DisplayServer.GetName() != "headless" && w.Mode == Window.ModeEnum.Windowed)
        {
            var usable = DisplayServer.ScreenGetUsableRect(w.CurrentScreen);
            var size = StartSize(usable.Size);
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

/// <summary>A window's margins on each side, in HUD points (<see cref="WindowFit.Insets"/>).</summary>
public readonly record struct SafeInsets(float Left, float Top, float Right, float Bottom);
