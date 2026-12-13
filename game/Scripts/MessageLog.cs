using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Core's messages over the 3D view: the newest at the bottom of a short
/// list in the top-right corner, right-aligned, older ones fading out, the oldest dropped where they'd reach the bottom
/// centre's stack or the prompt line. A prompt waits on its own line over the stack, or beside a prompt's ring while one
/// is open, until the Core gets its answer.
/// </summary>
[GlobalClass]
public partial class MessageLog : CanvasLayer
{
    public const int MAX_LINES = 6;
    private const float HOLD = 6.0f; // seconds a message stays fully readable
    private const float ImportantHold = 20.0f; // an important line's (ImportantLines: life saving's)
    private const float FADE = 3.0f; // seconds it then takes to fade away
    private const float FADE_IN = 0.14f; // seconds a new message takes to appear
    // The log's own outlined line, not Vitals.TextLabel's look (ticket 52, decision 4).
    private static readonly Color LineOutline = new(0.02f, 0.015f, 0.01f, 0.94f);
    private static readonly Color LineShadow = new(0, 0, 0, 0.65f);

    private VBoxContainer _lines = null!;
    private Label _prompt = null!;
    // As _lines' children, oldest first; Earlier: from a Snapshot before the last one that said something (faded, issue 47);
    // Important: ImportantLines' (gold, held longer, never faded as earlier; issue 32). Earlier and important lines are
    // both "old": the log drops the plain old ones first, then the important ones, and the newest Snapshot's last.
    private readonly List<(Label Label, float Age, float Height, bool Earlier, bool Important, bool Old)> _entries = new();
    private readonly ImportantLines _important = new();
    private CanvasLayer _promptLayer = null!; // over a prompt's ring's blur while beside it

    /// <summary>Every message this game, for the history window.</summary>
    public MessageHistory History { get; private set; } = new();

    public void ClearHistory()
    {
        History = new MessageHistory();
        _important.Clear();
    }

    /// <summary>Drops every shown line and the history: the log starts empty (a runner's setup leaves no trace).</summary>
    public void Clear()
    {
        while (_entries.Count > 0)
            Drop();
        ClearHistory();
    }

    /// <summary>The widest a line goes before it wraps, at most: a reading width.</summary>
    public const float MaxLineWidth = 720.0f;
    /// <summary>The narrowest the log wraps at, however little room the top-left corner leaves: words, not letters, per line.</summary>
    public const float MinLineWidth = 320.0f;

    /// <summary>Where the log's lines go: `top` from the screen's top (under the Hub button), right-aligned `right` from the
    /// screen's right edge, wrapping at `maxWidth` (clear of the top-left corner's column) or MaxLineWidth; placed by Main.</summary>
    public void SetTopRight(float top, float right, float maxWidth = MaxLineWidth)
    {
        _top = top;
        _right = right;
        _maxWidth = Mathf.Clamp(maxWidth, MinLineWidth, MaxLineWidth);
        if (_lines == null)
            return;
        for (int i = 0; i < _entries.Count; i++)
            _entries[i] = _entries[i] with { Height = FitWidth(_entries[i].Label) };
        PlaceLines();
        QueueFit();
    }

    /// <summary>The log's lines stop `fromBottom` pixels above the screen's bottom (over the bottom centre's stack or the
    /// getpos bar, `width` wide and centred; Main) where that crosses the log's widest reach.</summary>
    public void SetBottom(float fromBottom, float width)
    {
        _bottom = fromBottom;
        _stackWidth = width;
        QueueFit();
    }

    private float _bottom, _stackWidth;

    /// <summary>Fits the lines once this frame, after the prompt line has its place (Main sets it beside the ring after Apply).</summary>
    private void QueueFit()
    {
        if (_fitQueued)
            return;
        _fitQueued = true;
        Callable.From(FitHeight).CallDeferred();
    }

    private bool _fitQueued;

    /// <summary>
    /// The oldest lines go (the history keeps them) while the lines would reach past their bottom (the stack, or on a
    /// screen so wide that the stack is clear of the log's widest reach, the screen's bottom), or the prompt line,
    /// PanelGap over it, wherever it stands across that reach.
    /// </summary>
    private void FitHeight()
    {
        _fitQueued = false;
        var vp = GetViewport().GetVisibleRect().Size;
        float reach = vp.X - _right - _maxWidth;
        float bottom = vp.Y - ((vp.X + _stackWidth) / 2 > reach ? _bottom : HudTheme.BottomEdge);
        var prompt = PromptBox(vp);
        if (_prompt.Visible && prompt.End.X > reach)
            bottom = Mathf.Min(bottom, prompt.Position.Y - HudTheme.PanelGap);
        float used = -HudTheme.RowGap;
        foreach (var e in _entries)
            used += e.Height + HudTheme.RowGap;
        while (_entries.Count > 0 && _top + used > bottom)
            used -= Drop() + HudTheme.RowGap;
    }

    /// <summary>The prompt line's box on screen: over the stack it's laid out on the next frame, so it's worked out here.</summary>
    private Rect2 PromptBox(Vector2 vp)
    {
        if (_beside != null)
            return _prompt.GetRect();
        var size = _prompt.GetCombinedMinimumSize();
        return new Rect2((vp.X - size.X) / 2, vp.Y - _promptBottom - size.Y, size);
    }

    /// <summary>A line leaves the log: the oldest plain one from an earlier Snapshot, else the oldest important one from
    /// one, else the oldest; its height.</summary>
    private float Drop()
    {
        int i = _entries.FindIndex(e => e.Old && !e.Important);
        if (i < 0)
            i = _entries.FindIndex(e => e.Old);
        if (i < 0)
            i = 0;
        var (old, _, h, _, _, _) = _entries[i];
        _entries.RemoveAt(i);
        _lines.RemoveChild(old);
        old.QueueFree();
        return h;
    }


    private float _top = HudTheme.Edge, _right = HudTheme.Edge, _maxWidth = MaxLineWidth;

    /// <summary>A line wider than the log's width wraps to it, word by word, still right-aligned; its height on screen.</summary>
    private float FitWidth(Label l)
    {
        float w = HudButton.SerifFont.GetStringSize(l.Text, HorizontalAlignment.Left, -1, HudTheme.TextLarge).X;
        bool wrap = w > _maxWidth;
        l.AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        l.CustomMinimumSize = new Vector2(wrap ? _maxWidth : 0, 0);
        return HudText.WrappedHeight(l, wrap ? _maxWidth : -1);
    }

    private void PlaceLines()
    {
        _lines.OffsetTop = _top;
        _lines.OffsetRight = -_right;
        _lines.OffsetLeft = -_right; // grows leftward to its widest line
    }

    /// <summary>The prompt line's bottom, `fromBottom` pixels above the screen's bottom (over the vitals; Main.LayoutBottom).</summary>
    public void SetPromptBottom(float fromBottom)
    {
        _promptBottom = fromBottom;
        PlacePrompt();
        QueueFit();
    }

    private float _promptBottom = 152; // until Main places it (SetPromptBottom)

    /// <summary>
    /// The prompt line beside `ring`, a prompt's ring on screen (null: back over the bottom stack): `PanelGap`
    /// right of it, centred on it, or left of it when the right has no room for the line (the ring would hide it).
    /// </summary>
    public void PromptBeside(Rect2? ring)
    {
        _beside = ring;
        PlacePrompt();
        QueueFit();
    }

    private Rect2? _beside;

    /// <summary>The narrowest a prompt beside a ring wraps to, even where the screen leaves it less.</summary>
    private const float MinPromptWidth = 160.0f;

    private void PlacePrompt()
    {
        if (_prompt == null)
            return;
        _promptLayer.Layer = _beside == null ? Layer : HudLayers.Prompt; // over a prompt's ring's blur, else with the log
        _prompt.AutowrapMode = TextServer.AutowrapMode.Off;
        _prompt.CustomMinimumSize = Vector2.Zero;
        if (_beside is not Rect2 ring)
        {
            _prompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
            _prompt.GrowHorizontal = Control.GrowDirection.Both;
            _prompt.GrowVertical = Control.GrowDirection.Begin;
            _prompt.OffsetBottom = -_promptBottom;
            _prompt.HorizontalAlignment = HorizontalAlignment.Center;
            return;
        }
        var screen = HudTheme.ScreenRect(GetViewport().GetVisibleRect().Size);
        float rightRoom = screen.End.X - (ring.End.X + HudTheme.PanelGap);
        float leftRoom = ring.Position.X - HudTheme.PanelGap - screen.Position.X;
        float w = _prompt.GetCombinedMinimumSize().X;
        bool right = w <= rightRoom || rightRoom >= leftRoom;
        float room = Mathf.Max(right ? rightRoom : leftRoom, MinPromptWidth);
        if (w > room)
        {
            _prompt.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _prompt.CustomMinimumSize = new Vector2(room, 0);
            w = room;
        }
        _prompt.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _prompt.HorizontalAlignment = right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        _prompt.Size = new Vector2(w, 0);
        float h = _prompt.GetCombinedMinimumSize().Y;
        _prompt.Size = new Vector2(w, h);
        _prompt.Position = new Vector2(right ? ring.End.X + HudTheme.PanelGap : ring.Position.X - HudTheme.PanelGap - w,
            ring.GetCenter().Y - h / 2);
    }

    /// <summary>The prompt's answer is on its way: the line hides until the Core's next Snapshot (which may ask again).</summary>
    public void EndPrompt()
    {
        _prompt.Text = "";
        _prompt.Hide();
        QueueFit();
    }

    /// <summary>The prompt line on screen, for tests (empty while hidden).</summary>
    public Rect2 PromptRect() => _prompt.Visible ? _prompt.GetGlobalRect() : new Rect2();

    /// <summary>The lines' box on screen, for tests.</summary>
    public Rect2 LinesRect() => _lines.GetGlobalRect();

    public override void _Ready()
    {
        _lines = new VBoxContainer();
        _lines.AddThemeConstantOverride("separation", HudTheme.RowGap);
        AddChild(_lines);
        _lines.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _lines.GrowHorizontal = Control.GrowDirection.Begin;
        PlaceLines();

        _prompt = new Label();
        Style(_prompt, HudTheme.TextTitle, HudTheme.GoldAccent);
        _prompt.Hide();
        _promptLayer = new CanvasLayer { Layer = Layer };
        AddChild(_promptLayer);
        _promptLayer.AddChild(_prompt);
        VisibilityChanged += () => _promptLayer.Visible = Visible; // a layer's Visible doesn't reach the layers in it
        PlacePrompt();
        SetProcess(false);
    }

    /// <summary>
    /// Show a Snapshot's new messages and its prompt, if any.
    /// </summary>
    public void Apply(Snapshot s)
    {
        if (s.Messages.Count > 0)
            MarkEarlier();
        foreach (string m in s.Messages)
            AddMessage(m, _important.Note(m));
        if (s.Messages.Count == 0 && _prompt.Text == s.Prompt)
            return; // nothing new: most travel steps
        _prompt.Text = s.Prompt;
        _prompt.Visible = s.Prompt != "";
        PlacePrompt();
        QueueFit();
    }

    /// <summary>The lines shown so far drop to <see cref="HudTheme.FadedAlpha"/>: this Snapshot's new lines stand out.</summary>
    private void MarkEarlier()
    {
        for (int i = 0; i < _entries.Count; i++)
            _entries[i] = _entries[i] with { Earlier = !_entries[i].Important, Old = true };
    }

    /// <summary>The texts now in the log that came before the last Snapshot's, oldest first (for tests).</summary>
    public string[] EarlierLines() => _entries.Where(e => e.Earlier).Select(e => e.Label.Text).ToArray();

    /// <summary>A line of the HUD's own, among the Core's (a wall bump named, <see cref="NetHack3D.Core.WallBumps"/>).</summary>
    public void Say(string text)
    {
        MarkEarlier(); // a bump's own press: its Snapshot brought no line
        AddMessage(text, important: false);
        QueueFit();
    }

    /// <summary>
    /// The texts now in the log, oldest first.
    /// </summary>
    public Godot.Collections.Array Lines()
    {
        var result = new Godot.Collections.Array();
        foreach (Node child in _lines.GetChildren())
        {
            if (child is Label l)
                result.Add(l.Text);
        }
        return result;
    }

    /// <summary>The texts now in the log that are important (gold, held longer), oldest first (for tests).</summary>
    public string[] ImportantShown() => _entries.Where(e => e.Important).Select(e => e.Label.Text).ToArray();

    private void AddMessage(string text, bool important)
    {
        History.Add(new[] { text });
        var l = new Label { Text = text };
        Color tint = important ? HudTheme.GoldAccent : MessageHistory.KindOf(text) switch
        {
            MessageKind.Combat => HudTheme.LogCombat,
            MessageKind.Item => HudTheme.LogItem,
            _ => HudTheme.ParchmentText,
        };
        Style(l, HudTheme.TextLarge, tint);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        float h = FitWidth(l);
        _lines.AddChild(l);
        _entries.Add((l, 0.0f, h, false, important, false));
        while (_entries.Count > MAX_LINES)
            Drop();
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool anyVisible = false;
        for (int i = 0; i < _entries.Count; i++)
        {
            var (l, age, h, earlier, important, old) = _entries[i];
            age += dt;
            _entries[i] = (l, age, h, earlier, important, old);
            float fadeIn = Mathf.Clamp(age / FADE_IN, 0.0f, 1.0f);
            float fadeOut = Mathf.Clamp(1.0f - (age - (important ? ImportantHold : HOLD)) / FADE, 0.0f, 1.0f);
            float a = Mathf.Min(fadeIn, fadeOut) * (earlier ? HudTheme.FadedAlpha : 1.0f);
            var mod = l.Modulate;
            if (mod.A != a)
            {
                mod.A = a;
                l.Modulate = mod;
            }
            if (a > 0.0f)
                anyVisible = true;
        }
        if (!anyVisible)
            SetProcess(false);
    }

    private static void Style(Label l, int size, Color color)
    {
        l.AddThemeFontOverride("font", HudButton.SerifFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        l.AddThemeColorOverride("font_outline_color", LineOutline);
        l.AddThemeConstantOverride("outline_size", 4);
        l.AddThemeColorOverride("font_shadow_color", LineShadow);
        l.AddThemeConstantOverride("shadow_offset_x", 1);
        l.AddThemeConstantOverride("shadow_offset_y", 2);
    }
}
