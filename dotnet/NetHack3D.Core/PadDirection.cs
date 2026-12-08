namespace NetHack3D.Core;

/// <summary>
/// Pure gamepad direction math (dead zone and 8-way screen vector -> NetHack direction key).
/// </summary>
public static class PadDirection
{
    public const float DeadZone = 0.5f;
    public const double RepeatSeconds = 0.18;

    private const string DirKeys = "lnjbhyku"; // 0 east, clockwise on screen

    public static (float X, float Y) ApplyDeadZone(float x, float y) =>
        MathF.Sqrt(x * x + y * y) >= DeadZone ? (x, y) : (0f, 0f);

    /// <summary>The NetHack direction key for a screen direction (up is north), or 0.</summary>
    public static int DirKey(float x, float y)
    {
        if (x == 0f && y == 0f)
            return 0;
        float angle = MathF.Atan2(y, x);
        int k = MapConstants.PosMod((int)MathF.Round(angle / (MathF.PI / 4f)), 8);
        return DirKeys[k];
    }
}
