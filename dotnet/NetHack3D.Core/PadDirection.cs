namespace NetHack3D.Core;

/// <summary>
/// Pure gamepad direction math (dead zone and 8-way screen vector -> NetHack direction key).
/// </summary>
public static class PadDirection
{
    public const float DeadZone = 0.5f;
    public const double RepeatSeconds = 0.18;

    /// <summary>A held direction's wait before its next step: twice <see cref="RepeatSeconds"/> before the first repeat,
    /// so a tap stays one step, then one each.</summary>
    public static double RepeatAfter(bool first) => first ? 2 * RepeatSeconds : RepeatSeconds;

    /// <summary>A stick held this long on the Map view steps its cursor <see cref="MapFastStep"/> Tiles a step (agent-tester issue 81).</summary>
    public const double MapFastAfterSeconds = 0.5;

    /// <summary>The Map cursor's step once held <see cref="MapFastAfterSeconds"/>: a Level is 80 Tiles wide.</summary>
    public const int MapFastStep = 3;

    /// <summary>A held Ⓨ searches on after this long (seconds), <see cref="HeldSearchCount"/> turns.</summary>
    public const double SearchHoldSeconds = 0.5;

    /// <summary>The turns a held Ⓨ searches, as a keyboard player's count (<c>20s</c>); the Core stops it for a monster.</summary>
    public const int HeldSearchCount = 20;

    public static (float X, float Y) ApplyDeadZone(float x, float y) =>
        MathF.Sqrt(x * x + y * y) >= DeadZone ? (x, y) : (0f, 0f);

    /// <summary>
    /// One step along the stick's stronger axis, (dx, dy) each -1, 0 or 1 (up is -1); a tie goes to the vertical,
    /// or with `tieToY` false to the horizontal. No tilt, no step.
    /// </summary>
    public static (int Dx, int Dy) Step4(float x, float y, bool tieToY = true)
    {
        float ax = MathF.Abs(x), ay = MathF.Abs(y);
        bool horizontal = tieToY ? ax > ay : ax >= ay;
        return horizontal ? (MathF.Sign(x), 0) : (0, MathF.Sign(y));
    }

    /// <summary>How far a stick tilts before it aims a ring's entry: a full diagonal is 1, its half on the way back 0.71.</summary>
    public const float AimTilt = 0.8f;

    /// <summary>
    /// Whether the stick at (<paramref name="x"/>, <paramref name="y"/>) aims: tilted past <see cref="AimTilt"/>. The axes
    /// come back one at a time, so a NE push passes N on its way home; that half doesn't re-aim.
    /// </summary>
    public static bool Aims(float x, float y) => MathF.Sqrt(x * x + y * y) >= AimTilt;

    /// <summary>How far an axis tilts before <see cref="Step8"/> counts it.</summary>
    public const float AxisTilt = 0.38f;

    /// <summary>
    /// One step in eight directions, each axis on its own: -1, 0 or 1 once it tilts past <see cref="AxisTilt"/>
    /// (up is -1). For a cursor that moves on the map's grid.
    /// </summary>
    public static (int Dx, int Dy) Step8(float x, float y) =>
        (MathF.Abs(x) > AxisTilt ? MathF.Sign(x) : 0, MathF.Abs(y) > AxisTilt ? MathF.Sign(y) : 0);

    /// <summary>The NetHack direction key for a screen direction (up is north), or 0.</summary>
    /// <summary>The run key that way: the move key in upper case, as Shift+arrow sends (KeyMap.Command); 0 for no tilt.</summary>
    public static int RunKey(float x, float y) => DirKey(x, y) is var k and not 0 ? char.ToUpperInvariant((char)k) : 0;

    public static int DirKey(float x, float y)
    {
        if (x == 0f && y == 0f)
            return 0;
        float angle = MathF.Atan2(y, x);
        int k = MapConstants.PosMod((int)MathF.Round(angle / (MathF.PI / 4f)), 8); // 0 east, clockwise on screen
        return TileCommands.MoveKeys[(k + 2) % 8].Key; // MoveKeys start at north, two eighths before east
    }
}
