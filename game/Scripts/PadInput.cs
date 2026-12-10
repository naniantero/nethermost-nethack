using Godot;
using NetHack3D.Core;

namespace NetHack3D;

public static class PadInput
{
    public const float DeadZone = PadDirection.DeadZone;
    public const double RepeatSeconds = PadDirection.RepeatSeconds;
    /// <summary>How far a trigger goes down before it counts as held.</summary>
    public const float TriggerHeldAt = 0.5f;

    public static int Device()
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

    public static Vector2 Dpad()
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
