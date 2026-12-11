using System.Collections.Generic;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// The Core's messages over the 3D view: the newest at the bottom of a short
/// list in the top-right corner, right-aligned, older ones fading out. A prompt waits on its
/// own line over the bottom centre's stack, or beside a prompt's ring while one is open, until the Core gets its answer.
/// </summary>
[GlobalClass]
public partial class MessageLog : CanvasLayer
{
    public const int MAX_LINES = 6;
    private const float HOLD = 6.0f; // seconds a message stays fully readable
    private const float FADE = 3.0f; // seconds it then takes to fade away
    private const float FADE_IN = 0.14f; // seconds a new message takes to appear
    // The log's own outlined line, not Vitals.TextLabel's look (ticket 52, decision 4).
    private static readonly Color LineOutline = new(0.02f, 0.015f, 0.01f, 0.94f);
    private static readonly Color LineShadow = new(0, 0, 0, 0.65f);

    private VBoxContainer _lines = null!;
    private Label _prompt = null!;
    private readonly List<(Label Label, float Age)> _entries = new();

    /// <summary>Every message this game, for the history window.</summary>
    public MessageHistory History { get; private set; } = new();

    public void ClearHistory() => History = new MessageHistory();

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
        foreach (Node c in _lines.GetChildren())
            if (c is Label l)
                FitWidth(l);
        PlaceLines();
    }

    private float _top = HudTheme.Edge, _right = HudTheme.Edge, _maxWidth = MaxLineWidth;

    /// <summary>A line wider than the log's width wraps to it, word by word, still right-aligned.</summary>
    private void FitWidth(Label l)
    {
        float w = HudButton.SerifFont.GetStringSize(l.Text, HorizontalAlignment.Left, -1, HudTheme.TextLarge).X;
        bool wrap = w > _maxWidth;
        l.AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        l.CustomMinimumSize = new Vector2(wrap ? _maxWidth : 0, 0);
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
    }

    private Rect2? _beside;

    /// <summary>The narrowest a prompt beside a ring wraps to, even where the screen leaves it less.</summary>
    private const float MinPromptWidth = 160.0f;

    private void PlacePrompt()
    {
        if (_prompt == null)
            return;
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
        float viewW = GetViewport().GetVisibleRect().Size.X;
        float rightRoom = viewW - HudTheme.Edge - (ring.End.X + HudTheme.PanelGap);
        float leftRoom = ring.Position.X - HudTheme.PanelGap - HudTheme.Edge;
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
        AddChild(_prompt);
        PlacePrompt();
        SetProcess(false);
    }

    /// <summary>
    /// Show a Snapshot's new messages and its prompt, if any.
    /// </summary>
    public void Apply(Dictionary s)
    {
        if (s.TryGetValue("messages", out var msgsVar))
        {
            foreach (string m in msgsVar.AsStringArray())
                AddMessage(m);
        }
        string prompt = s.TryGetValue("prompt", out var pVar) ? pVar.AsString() : "";
        _prompt.Text = prompt;
        _prompt.Visible = prompt != "";
        PlacePrompt();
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

    private void AddMessage(string text)
    {
        History.Add(new[] { text });
        var l = new Label { Text = text };
        Color tint = text.Contains("hit") || text.Contains("miss") || text.Contains("kill") || text.Contains("bite")
            ? HudTheme.LogCombat
            : (text.StartsWith("You see here") || (text.Length > 4 && text[1] == ' ' && text[2] == '-')
                ? HudTheme.LogItem
                : HudTheme.ParchmentText);
        Style(l, HudTheme.TextLarge, tint);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        FitWidth(l);
        _lines.AddChild(l);
        _entries.Add((l, 0.0f));
        while (_lines.GetChildCount() > MAX_LINES)
        {
            var old = (Label)_lines.GetChild(0);
            _entries.RemoveAt(0);
            _lines.RemoveChild(old);
            old.QueueFree();
        }
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool anyVisible = false;
        for (int i = 0; i < _entries.Count; i++)
        {
            var (l, age) = _entries[i];
            age += dt;
            _entries[i] = (l, age);
            float fadeIn = Mathf.Clamp(age / FADE_IN, 0.0f, 1.0f);
            float fadeOut = Mathf.Clamp(1.0f - (age - HOLD) / FADE, 0.0f, 1.0f);
            float a = Mathf.Min(fadeIn, fadeOut);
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
