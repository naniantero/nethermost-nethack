using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The first gamepad's sticks and D-pad read as directions (dead zone applied), for Main.PadStep and the Command ring.
/// Buttons are Main.PadButton's.
/// </summary>
public static class PadInput
{
    public const double RepeatSeconds = PadDirection.RepeatSeconds;
    /// <summary>How far a trigger goes down, or a stick over, before it counts as held (and as the pad being used).</summary>
    public const float TriggerHeldAt = 0.5f;

    private static int Device()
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
}
