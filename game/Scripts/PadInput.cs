using System.Linq;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The first gamepad's sticks and D-pad read as directions (dead zone applied), for Main.PadStep and the Command ring;
/// and what a key or D-pad button means in any view: an accept key, an arrow's or D-pad button's step; which entry a
/// face button stands for (<see cref="FaceButtonOf"/>). Buttons' other meanings are Main.PadButton's.
/// </summary>
public static class PadInput
{
    public const double RepeatSeconds = PadDirection.RepeatSeconds;
    /// <summary>How far a trigger goes down, or a stick over, before it counts as held (and as the pad being used).</summary>
    public const float TriggerHeldAt = TriggerPulls.HeldAt;

    private static int? _device; // the first pad's id, asked again when a pad connects or goes (the query allocates)

    static PadInput() => Input.JoyConnectionChanged += (_, _) => _device = null;

    private static int Device() => _device ??= FirstPad();

    private static int FirstPad()
    {
        var pads = Input.GetConnectedJoypads();
        return pads.Count > 0 ? pads[0] : 0;
    }

    public static Vector2 Stick(bool left)
    {
        int d = Device();
        float x = Input.GetJoyAxis(d, left ? JoyAxis.LeftX : JoyAxis.RightX);
        float y = Input.GetJoyAxis(d, left ? JoyAxis.LeftY : JoyAxis.RightY);
        var (rx, ry) = PadDirection.ApplyDeadZone(x, y);
        return new Vector2(rx, ry);
    }

    private static Vector2 Dpad()
    {
        int d = Device();
        float x = (Input.IsJoyButtonPressed(d, JoyButton.DpadRight) ? 1f : 0f)
            - (Input.IsJoyButtonPressed(d, JoyButton.DpadLeft) ? 1f : 0f);
        float y = (Input.IsJoyButtonPressed(d, JoyButton.DpadDown) ? 1f : 0f)
            - (Input.IsJoyButtonPressed(d, JoyButton.DpadUp) ? 1f : 0f);
        return new Vector2(x, y);
    }

    public static Vector2 Move()
    {
        var v = Dpad();
        return v != Vector2.Zero ? v : Stick(true);
    }

    public static int DirKey(Vector2 v) => PadDirection.DirKey(v.X, v.Y);

    /// <summary>
    /// The face button that runs <paramref name="e"/>'s Command by itself on the map (Main.PadButton: Ⓨ Search), as its
    /// keycap, or null.
    /// </summary>
    public static string? FaceButtonOf(CommandEntry e) =>
        e.Travel == null && e.Keys != null && e.Keys.SequenceEqual(Commands.Search.Keys!) ? "Ⓨ" : null;

    /// <summary>The run key the stick points (the move key in upper case, as Shift+arrow).</summary>
    public static int RunKey(Vector2 v) => PadDirection.RunKey(v.X, v.Y);

    /// <summary>Whether the first pad's <paramref name="b"/> is down now.</summary>
    public static bool Held(JoyButton b) => Input.IsJoyButtonPressed(Device(), b);

    /// <summary>Whether the first pad's right trigger is down past <see cref="TriggerHeldAt"/>.</summary>
    public static bool RightTriggerHeld() => Input.GetJoyAxis(Device(), JoyAxis.TriggerRight) >= TriggerHeldAt;

    /// <summary>A list's step along the stick's stronger axis, a tie to the vertical (Main's views; <see cref="PadDirection.Step4"/>).</summary>
    public static (int Dx, int Dy) Step4(Vector2 v) => PadDirection.Step4(v.X, v.Y);

    /// <summary>A map cursor's step: each axis on its own, once it tilts past <see cref="PadDirection.AxisTilt"/>.</summary>
    public static (int Dx, int Dy) Step8(Vector2 v) => PadDirection.Step8(v.X, v.Y);

    /// <summary>A trigger's motion read as a pull (<see cref="TriggerPulls.Pulled"/>): -1 LT, 1 RT; 0 for any other axis.</summary>
    public static int Pulled(this TriggerPulls pulls, JoyAxis axis, float value) =>
        axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight ? pulls.Pulled(axis == JoyAxis.TriggerRight, value) : 0;

    /// <summary>Enter, keypad Enter or Space: the keys that accept or confirm (Items and Spells take Enter only).</summary>
    public static bool IsAccept(Key k) => k is Key.Enter or Key.KpEnter or Key.Space;

    /// <summary>An arrow key's step on screen (y down); zero for any other key.</summary>
    public static Vector2I Dir(Key k) => k switch
    {
        Key.Left => new Vector2I(-1, 0),
        Key.Right => new Vector2I(1, 0),
        Key.Up => new Vector2I(0, -1),
        Key.Down => new Vector2I(0, 1),
        _ => Vector2I.Zero,
    };

    /// <summary>A D-pad button's step on screen (y down); zero for any other button.</summary>
    public static Vector2I Dir(JoyButton b) => b switch
    {
        JoyButton.DpadLeft => new Vector2I(-1, 0),
        JoyButton.DpadRight => new Vector2I(1, 0),
        JoyButton.DpadUp => new Vector2I(0, -1),
        JoyButton.DpadDown => new Vector2I(0, 1),
        _ => Vector2I.Zero,
    };
}
