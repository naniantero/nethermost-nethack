using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Looks down at the Hero from the south, easing after them.
/// </summary>
[GlobalClass]
public partial class FollowCamera : Camera3D
{
    [Export] public Vector3 Offset { get; set; } = new(0, 13, 6);
    [Export] public float Stiffness { get; set; } = 6.0f;
    [Export] public float ShakeDecay { get; set; } = 1.6f;
    [Export] public Vector3 ShakeMaxOffset { get; set; } = new(0.45f, 0.30f, 0.45f);
    [Export] public float ShakeMaxRoll { get; set; } = 0.045f;
    [Export(PropertyHint.Range, "0,1,0.05")] public float ShakeStrength { get; set; } = 1.0f;

    /// <summary>The camera's distance on a phone or tablet, as a share of Offset: its screen is a few centimetres tall (developer's choice 2026-12-11).</summary>
    private const float MobileDistance = 0.42f;

    /// <summary>Scales the offset for the screen: 1 on a desktop, <see cref="MobileDistance"/> on a phone or tablet.</summary>
    private readonly float _distance = WindowFit.Mobile ? MobileDistance : 1.0f;

    /// <summary>
    /// Scales the offset on top of the screen's distance: below 1 the camera is closer (the Hero's death).
    /// </summary>
    public float Zoom { get; set; } = 1.0f;

    /// <summary>The player's own zoom (wheel, pinch, the right stick, Settings' Camera distance) on top of the screen's
    /// distance: over 1 pulls back to see more of the Level (agent-tester issue 07, developer's choices 2026-12-12 and -13).</summary>
    public float PlayerZoom { get; private set; } = DisplaySettings.CameraNormal;

    /// <summary>Sets <see cref="PlayerZoom"/> (the saved distance, Settings' slider), within its bounds.</summary>
    public void SetPlayerZoom(float zoom) => PlayerZoom = DisplaySettings.ClampCamera(zoom);

    /// <summary>Scales <see cref="PlayerZoom"/> by <paramref name="factor"/> (over 1 pulls back), within its bounds.</summary>
    public void ZoomBy(float factor) => SetPlayerZoom(PlayerZoom * factor);

    /// <summary>Current shake trauma in [0, 1]; shake amplitude scales with trauma^2.</summary>
    public float Trauma { get; private set; }

    private Tween? _zoomTween;
    private Vector3 _focus = Vector3.Zero;
    private Vector3 _target = Vector3.Zero;
    private bool _placed;
    private float _shakeTime;

    public void Follow(Vector3 target)
    {
        _target = target;
        if (!_placed)
        {
            // first Snapshot: jump, don't fly in from the origin
            _placed = true;
            _focus = target;
        }
    }

    /// <summary>
    /// Eases the zoom to `to` over `secs`.
    /// </summary>
    public void CloseIn(float to, float secs)
    {
        if (_zoomTween != null && IsInstanceValid(_zoomTween))
            _zoomTween.Kill();
        _zoomTween = CreateTween();
        _zoomTween.TweenProperty(this, new NodePath(PropertyName.Zoom), to, secs)
            .SetEase(Tween.EaseType.InOut)
            .SetTrans(Tween.TransitionType.Sine);
    }

    public void ResetZoom()
    {
        if (_zoomTween != null && IsInstanceValid(_zoomTween))
        {
            _zoomTween.Kill();
            _zoomTween = null;
        }
        Zoom = 1.0f;
    }

    /// <summary>Adds trauma in [0, 1]; hits accumulate rather than resetting.</summary>
    public void AddTrauma(float amount)
    {
        if (amount <= 0.0f)
            return;
        Trauma = Mathf.Clamp(Trauma + amount, 0.0f, 1.0f);
    }

    public void ResetShake()
    {
        Trauma = 0.0f;
        _shakeTime = 0.0f;
    }

    public override void _Process(double delta)
    {
        _focus = _focus.Lerp(_target, 1.0f - Mathf.Exp(-Stiffness * (float)delta));
        Vector3 restPos = _focus + Offset * (_distance * Zoom * PlayerZoom);
        Position = restPos;
        LookAt(_focus, Vector3.Up);

        if (Trauma <= 0.0f)
            return;

        // Real time so shake keeps decaying during hit-stop instead of freezing off-centre.
        float realDt = (float)(delta / Mathf.Max(Engine.TimeScale, 0.0001));
        Trauma = Mathf.Max(Trauma - ShakeDecay * realDt, 0.0f);
        if (Trauma == 0.0f)
        {
            _shakeTime = 0.0f;
            return;
        }

        float shake = Trauma * Trauma * Mathf.Clamp(ShakeStrength, 0.0f, 1.0f);
        if (shake <= 0.0f)
            return;

        _shakeTime += realDt * 32.0f;
        // Summed sines at unrelated rates: smooth motion, never a per-frame random buzz.
        float sx = 0.65f * Mathf.Sin(_shakeTime * 1.7f) + 0.35f * Mathf.Sin(_shakeTime * 3.1f + 0.8f);
        float sy = 0.65f * Mathf.Sin(_shakeTime * 2.3f + 1.4f) + 0.35f * Mathf.Sin(_shakeTime * 4.3f + 2.1f);
        float sz = 0.65f * Mathf.Sin(_shakeTime * 1.9f + 2.7f) + 0.35f * Mathf.Sin(_shakeTime * 3.7f + 0.4f);
        float roll = 0.7f * Mathf.Sin(_shakeTime * 1.3f) + 0.3f * Mathf.Sin(_shakeTime * 2.9f + 1.9f);

        Basis b = Basis;
        Position = restPos
            + b.X * (ShakeMaxOffset.X * shake * sx)
            + b.Y * (ShakeMaxOffset.Y * shake * sy)
            + b.Z * (ShakeMaxOffset.Z * shake * sz);
        RotateObjectLocal(Vector3.Forward, ShakeMaxRoll * shake * roll);
    }
}
