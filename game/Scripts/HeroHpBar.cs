using Godot;

namespace NetHack3D;

/// <summary>
/// A small bar floating over the Hero: hit points from the Snapshot, green when
/// full through yellow to red when nearly gone. Main places it every frame.
/// </summary>
[GlobalClass]
public partial class HeroHpBar : Control
{
    private const float WIDTH = 48.0f;
    private const float HEIGHT = 6.0f;
    private const float GAP = 4.0f; // pixels between the bar and the point it floats over
    private static readonly Color GREEN = new(0.3f, 0.85f, 0.3f);
    private static readonly Color YELLOW = new(0.95f, 0.85f, 0.2f);
    private static readonly Color RED = new(0.9f, 0.2f, 0.15f);
    private static readonly Color Back = new(0, 0, 0, 0.7f); // the dark frame round the bar

    private readonly ColorRect _fill;

    public HeroHpBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(WIDTH, HEIGHT);
        var back = new ColorRect
        {
            Color = Back,
            Size = new Vector2(WIDTH + 2, HEIGHT + 2),
            Position = new Vector2(-1, -1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(back);
        _fill = new ColorRect
        {
            Size = new Vector2(WIDTH, HEIGHT),
            Color = GREEN,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_fill);
    }

    /// <summary>
    /// Green at 1, yellow at 0.5, red at 0; straight between.
    /// </summary>
    private static Color HpColor(float frac)
    {
        float f = Mathf.Clamp(frac, 0.0f, 1.0f);
        return f < 0.5f ? RED.Lerp(YELLOW, f * 2.0f) : YELLOW.Lerp(GREEN, (f - 0.5f) * 2.0f);
    }

    public void SetHp(int hp, int hpMax)
    {
        float f = hpMax > 0 ? Mathf.Clamp((float)hp / hpMax, 0.0f, 1.0f) : 0.0f;
        _fill.Size = new Vector2(WIDTH * f, _fill.Size.Y);
        _fill.Color = HpColor(f);
    }

    /// <summary>
    /// Centres the bar just above a screen point.
    /// </summary>
    public void Place(Vector2 screenPos)
    {
        Position = screenPos - new Vector2(WIDTH / 2.0f, HEIGHT + GAP);
    }
}
