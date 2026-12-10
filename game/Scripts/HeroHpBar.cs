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

    private ColorRect Fill { get; set; }
    public ColorRect fill => Fill;

    public HeroHpBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(WIDTH, HEIGHT);
        var back = new ColorRect
        {
            Color = new Color(0, 0, 0, 0.7f),
            Size = new Vector2(WIDTH + 2, HEIGHT + 2),
            Position = new Vector2(-1, -1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(back);
        Fill = new ColorRect
        {
            Size = new Vector2(WIDTH, HEIGHT),
            Color = GREEN,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(Fill);
    }

    /// <summary>
    /// Green at 1, yellow at 0.5, red at 0; straight between.
    /// </summary>
    private static Color HpColor(float frac)
    {
        float f = Mathf.Clamp(frac, 0.0f, 1.0f);
        return f < 0.5f ? RED.Lerp(YELLOW, f * 2.0f) : YELLOW.Lerp(GREEN, (f - 0.5f) * 2.0f);
    }

    public static float width() => WIDTH;
    public static Color hp_color(float frac) => HpColor(frac);

    public void SetHp(int hp, int hpMax)
    {
        float f = hpMax > 0 ? Mathf.Clamp((float)hp / hpMax, 0.0f, 1.0f) : 0.0f;
        Fill.Size = new Vector2(WIDTH * f, Fill.Size.Y);
        Fill.Color = HpColor(f);
    }

    public void set_hp(int hp, int hpMax) => SetHp(hp, hpMax);

    /// <summary>
    /// Centres the bar just above a screen point.
    /// </summary>
    public void Place(Vector2 screenPos)
    {
        Position = screenPos - new Vector2(WIDTH / 2.0f, HEIGHT + GAP);
    }

    public void place(Vector2 screenPos) => Place(screenPos);
}
