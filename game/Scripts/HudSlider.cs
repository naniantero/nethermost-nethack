using System;
using Godot;

namespace NetHack3D;

/// <summary>
/// A stepless slider (Settings' Brightness and Camera distance, developer's choices 2026-12-13): a recessed bronze track
/// and a gold dial. A press or a drag on it sets the value (mouse; a touch comes as the mouse); the surface hands
/// it ←/→, the D-pad and the stick (<see cref="Nudge"/>, <see cref="Slide"/>). It sits in a Row-kind Button
/// (<see cref="Make"/>), so the keys' cursor frames it like any other button.
/// </summary>
public partial class HudSlider : Control
{
    private const float KnobRadius = 10;
    private const float NudgeShare = 0.05f; // of the range, a ←/→ press
    private const float SlideRate = 0.6f;   // of the range per second, held or full stick
    private const float TickWidth = 2, TickHeight = 14; // the mark at the normal value

    private readonly float _min, _max;
    private readonly float? _normal; // a value marked on the track, the player's way back to it
    private bool _dragging;

    /// <summary>The value, min..max.</summary>
    public float Value { get; private set; }

    /// <summary>The player moved it (not <see cref="Show"/>).</summary>
    public event Action<float>? Changed;
    /// <summary>The player let it go: a drag ended (keys and the pad end with their page).</summary>
    public event Action? Released;

    private HudSlider(float min, float max, float? normal)
    {
        _min = min;
        _max = max;
        _normal = normal;
        Value = normal ?? min;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    /// <summary>A slider in its Row-kind Button, which the keys' cursor walks to (the surface sizes it); returns both.
    /// A `normal` inside the range is marked on the track (a default that isn't an end).</summary>
    public static (Button Row, HudSlider Slider) Make(float min, float max, float? normal = null)
    {
        var row = HudButton.Make(ButtonKind.Row, "");
        var slider = new HudSlider(min, max, normal);
        slider.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        slider.OffsetLeft = HudButton.RowInset;
        slider.OffsetRight = -HudButton.RowInset;
        row.AddChild(slider);
        return (row, slider);
    }

    /// <summary>Shows `value` without raising <see cref="Changed"/> (the saved value, read back).</summary>
    public void Show(float value)
    {
        Value = Mathf.Clamp(value, _min, _max);
        QueueRedraw();
    }

    /// <summary>One ←/→ press: `dir` -1 or +1 a step of the range.</summary>
    public void Nudge(int dir) => Set(Value + dir * NudgeShare * (_max - _min));

    /// <summary>A held ←/→ or the stick, `x` -1..1, over `delta` seconds.</summary>
    public void Slide(float x, double delta) => Set(Value + x * SlideRate * (_max - _min) * (float)delta);

    /// <summary>Sets it as the player did, for tests and previews.</summary>
    public void Set(float value)
    {
        float v = Mathf.Clamp(value, _min, _max);
        if (v == Value)
            return;
        Value = v;
        QueueRedraw();
        Changed?.Invoke(v);
    }

    public override void _GuiInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b:
                if (b.Pressed)
                    SetAt(b.Position.X);
                else if (_dragging)
                    Released?.Invoke();
                _dragging = b.Pressed;
                QueueRedraw();
                AcceptEvent();
                break;
            case InputEventMouseMotion m when _dragging:
                SetAt(m.Position.X);
                AcceptEvent();
                break;
        }
    }

    public override void _Draw()
    {
        float y = Size.Y / 2, x0 = KnobRadius, x1 = Size.X - KnobRadius;
        float x = Mathf.Lerp(x0, x1, (Value - _min) / (_max - _min));
        // A dark upper lip and a lit lower lip cut the channel into the panel.
        void Band(float end, float top, float height, Color color) =>
            DrawRect(new Rect2(x0, y + top, end - x0, height), color);
        Band(x1, -5, 10, HudTheme.BronzeMid);
        Band(x1, -5, 9, HudTheme.BronzeDark);
        Band(x1, -4, 7, HudTheme.FieldWell);
        Band(x1, -2, 4, HudTheme.BronzeDark);
        Band(x, -2, 5, HudTheme.BronzeMid);
        Band(x, -2, 3, HudTheme.BronzeBright);
        Band(x, -2, 1, HudTheme.GoldAccent);
        void EndCap(float position, Color stud)
        {
            Vector2 p = new(position, y);
            DrawCircle(p, 5, HudTheme.BronzeMid, antialiased: true);
            DrawCircle(p, 4, HudTheme.ObsidianDeep, antialiased: true);
            DrawCircle(p, 2, stud, antialiased: true);
        }
        EndCap(x0, HudTheme.GoldAccent);
        EndCap(x1, HudTheme.BronzeMid);
        if (_normal is float n)
        {
            float nx = Mathf.Lerp(x0, x1, (n - _min) / (_max - _min));
            DrawRect(new Rect2(nx - TickWidth / 2, y - TickHeight / 2, TickWidth, TickHeight), HudTheme.BronzeBright);
        }
        var centre = new Vector2(x, y + (_dragging ? 1 : 0));
        DrawCircle(new Vector2(x, y + 2), KnobRadius, new Color(Colors.Black, 0.7f), antialiased: true);
        DrawCircle(centre, KnobRadius, HudTheme.BronzeDark, antialiased: true);
        DrawCircle(centre, 9, HudTheme.BronzeMid, antialiased: true);
        DrawArc(centre, 8, 2.7f, 5.9f, 24, HudTheme.GoldAccent, 2, true);
        DrawCircle(centre, 7, HudTheme.BronzeDark, antialiased: true);
        DrawCircle(centre, 6, HudTheme.BronzeBright, antialiased: true);
        DrawCircle(centre - Vector2.One, 5, HudTheme.GoldAccent, antialiased: true);
        DrawColoredPolygon(new[] { centre + Vector2.Up * 4, centre + Vector2.Right * 3,
            centre + Vector2.Down * 4, centre + Vector2.Left * 3 }, HudTheme.BronzeDark);
    }

    private void SetAt(float px) =>
        Set(Mathf.Lerp(_min, _max, Mathf.Clamp((px - KnobRadius) / Mathf.Max(1, Size.X - 2 * KnobRadius), 0, 1)));
}
