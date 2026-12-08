using Godot;

namespace NetHack3D;

/// <summary>
/// Looks down at the Hero from the south, easing after them.
/// </summary>
[GlobalClass]
public partial class FollowCamera : Camera3D
{
    [Export] public Vector3 Offset { get; set; } = new(0, 13, 6);
    [Export] public float Stiffness { get; set; } = 6.0f;

    /// <summary>
    /// Scales the offset: below 1 the camera is closer (the Hero's death).
    /// </summary>
    public float Zoom { get; set; } = 1.0f;

    // GDScript-compatible aliases
    public Vector3 offset { get => Offset; set => Offset = value; }
    public float stiffness { get => Stiffness; set => Stiffness = value; }
    public float zoom { get => Zoom; set => Zoom = value; }

    private Tween? _zoomTween;
    private Vector3 _focus = Vector3.Zero;
    private Vector3 _target = Vector3.Zero;
    private bool _placed;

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

    public void follow(Vector3 target) => Follow(target);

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

    public void close_in(float to, float secs) => CloseIn(to, secs);

    public void ResetZoom()
    {
        if (_zoomTween != null && IsInstanceValid(_zoomTween))
        {
            _zoomTween.Kill();
            _zoomTween = null;
        }
        Zoom = 1.0f;
    }

    public void reset_zoom() => ResetZoom();

    public override void _Process(double delta)
    {
        _focus = _focus.Lerp(_target, 1.0f - Mathf.Exp(-Stiffness * (float)delta));
        Position = _focus + Offset * Zoom;
        LookAt(_focus, Vector3.Up);
    }
}
