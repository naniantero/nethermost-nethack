using Godot;

namespace NetHack3D;

/// <summary>
/// The Hero's death, staged before NetHack's end-of-game questions: the camera
/// eases in on the fallen Hero and the screen fades to black over DEATH_STAGE
/// seconds, then `then` runs (the questions, the tombstone). The game is over,
/// so Commands wait meanwhile.
/// </summary>
[GlobalClass]
public partial class DeathStage : Node
{
    public const float DEATH_STAGE = 2.0f;
    public const float DEATH_ZOOM = 0.55f;
    public const float DEATH_FADE = 0.8f;

    public static float death_stage() => DEATH_STAGE;
    public static float death_zoom() => DEATH_ZOOM;

    private bool _on;
    private Tween? _tween;

    public void Start(FollowCamera cam, ColorRect fade, Callable then) =>
        StartVariant(cam, fade, Variant.From(then));

    public void start(FollowCamera cam, ColorRect fade, Variant then) =>
        StartVariant(cam, fade, then);

    private void StartVariant(FollowCamera cam, ColorRect fade, Variant then)
    {
        _on = true;
        cam.CloseIn(DEATH_ZOOM, DEATH_STAGE);
        var color = fade.Color;
        color.A = 0.0f;
        fade.Color = color;
        if (_tween != null && IsInstanceValid(_tween))
            _tween.Kill();
        _tween = CreateTween();
        _tween.TweenInterval(DEATH_STAGE - DEATH_FADE);
        _tween.TweenProperty(fade, "color:a", 1.0f, DEATH_FADE);
        _tween.TweenCallback(Callable.From(() => _on = false));
        _tween.Call("tween_callback", then);
    }

    public bool Staging() => _on;
    public bool staging() => Staging();

    /// <summary>
    /// A new game: no black, no zoom.
    /// </summary>
    public void Reset(FollowCamera cam, ColorRect fade)
    {
        if (_tween != null && IsInstanceValid(_tween))
        {
            _tween.Kill();
            _tween = null;
        }
        _on = false;
        var color = fade.Color;
        color.A = 0.0f;
        fade.Color = color;
        cam.ResetZoom();
    }

    public void reset(FollowCamera cam, ColorRect fade) => Reset(cam, fade);
}
