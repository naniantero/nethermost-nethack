using System;
using System.Linq;
using System.Text;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Settings, a choice in the Main menu: a panel over the blurred world, in pages (developer's choice 2026-12-13).
/// It opens on its list of pages, Tips, Display and Credits (Credits stays last), each a Row with a › that opens it in
/// the panel's place. Tips: Newcomer hints On/Off and Show seen hints again. Display: the Brightness and Camera distance
/// sliders (agent-tester issue 07: a dark Level is the player's to lift, not relit; a cramped view the player's to pull
/// back, as the wheel, pinch and right stick do) and "Turn, gold and armor" On/Off (LevelInfo
/// folded to its Dlvl tile when Off, as a tap on it does), the panel at the bottom over the clear
/// view so the change shows as it is made (a phone's rows closer, the Hero clear above it); ←/→, the D-pad and the stick move the slider under the cursor. Credits: who made what the game is built
/// from, then the licenses' full texts, scrolled. Back (Esc, B, a click beside) goes from a page to the list, on that
/// page, and from the list to the Main menu; pad Start closes it from any page. While open it has the keys and the
/// pad: Tab, the arrows and the D-pad walk the buttons (the keys' cursor), Enter/Space/A press; on a scrolled page
/// ↑↓ (held, too), PgUp/PgDn, the D-pad's ↑↓, the stick and LB/RB scroll, a key hint over the divider saying so.
/// </summary>
public partial class SettingsView : CanvasLayer
{
    public enum Page { List, Tips, Display, Credits }

    /// <summary>
    /// A page: its Row's name, what it shows, the buttons the keys' cursor walks (Back is added last; the cursor starts
    /// on the first, or on Back with none), a ScrollContainer that ↑↓ scroll in place of moving the cursor, and what to
    /// do before it shows.
    /// </summary>
    private sealed record PageDef(Page Id, string Name, Control Body, Button[] Buttons, ScrollContainer? Scroll = null, Action? Showing = null);

    private const float Width = 420;
    private const float CreditsWidest = 600, CreditsWidestShare = 0.8f; // px, and of the window's width
    private const float CreditsTallest = 0.62f; // of the window's height: the scrolled texts' room
    private const float RowButtonWidth = 96; // the Toggle and Reset at the rows' right, one width
    private const float SliderWidth = 200;  // Display's sliders
    private const double HoldDelay = 0.3;     // s a held ↑↓ (key, D-pad, stick) waits before it scrolls on
    private const float HoldScrollRate = 900; // px/s a held ↑↓ scrolls at, full stick

    private readonly ColorRect _backdrop = HudTheme.Blur();
    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Label _title = HudText.Make(TextRole.Title);
    private readonly VBoxContainer _list = new();
    private readonly Button _hints = HudButton.Make(ButtonKind.Toggle, "");
    private readonly Button _forget = HudButton.Make(ButtonKind.Secondary, "Reset");
    private readonly Button _back = HudButton.Make(ButtonKind.Secondary, "Back"); // Back is Secondary everywhere (Favourites, Here panel)
    private readonly Label _seen = HudText.Make(TextRole.Hint);
    private readonly Button _brightnessRow; // the slider's Button, for the keys' cursor
    private readonly Button _levelInfo = HudButton.Make(ButtonKind.Toggle, "");
    private readonly HudSlider _brightness;
    private readonly Button _cameraRow; // the slider's Button, for the keys' cursor
    private readonly HudSlider _camera;
    private readonly VBoxContainer _display = new();
    private Tween? _blurTween;
    private bool _clear; // Display's clear view is on
    private HudSlider? _wasOnSlider; // the slider the cursor was on last frame
    private readonly ScrollContainer _creditsScroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    private readonly VBoxContainer _credits = new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
    private readonly RichTextLabel _scrollHint = HudText.KeyHint();
    private double _held; // s ↑↓ have been held on a scrolled page
    private readonly PageDef[] _pages;
    private readonly Button[] _entries; // the list's Rows, one per page
    private readonly KeyCursor _cursor;
    private PageDef? _page; // null: the list

    /// <summary>"Newcomer hints" pressed: Main flips them and calls ShowHints.</summary>
    public event Action? ToggleHints;
    /// <summary>"Show seen hints again" pressed.</summary>
    public event Action? ForgetHints;
    /// <summary>The Brightness slider moved: Main sets the gamma.</summary>
    public event Action<float>? BrightnessChanged;
    /// <summary>The Camera distance slider moved: Main moves the camera.</summary>
    public event Action<float>? CameraChanged;
    /// <summary>The player let a Display slider go (a drag ended, or Display closed): Main saves them.</summary>
    public event Action? DisplayLetGo;
    /// <summary>Display's clear view on (true) or off: Main hides the HUD under Settings meanwhile, so only the 3D view shows.</summary>
    public event Action<bool>? ClearView;
    /// <summary>"Turn, gold and armor" pressed: Main folds or unfolds LevelInfo.</summary>
    public event Action? ToggleLevelInfo;
    /// <summary>Back from the list: Main opens the Main menu again.</summary>
    public event Action? Closed;

    public SettingsView()
    {
        Layer = HudLayers.View; // where the Main menu was
        _backdrop.MouseFilter = Control.MouseFilterEnum.Stop; // the world behind takes no clicks
        HudTheme.OnClickBeside(_backdrop, Back); // a click beside the panel goes back, as Esc does
        AddChild(_backdrop);
        HudTheme.ApplyDialogFrame(_panel);
        _panel.CustomMinimumSize = new Vector2(Width, 0);

        var tips = new VBoxContainer();
        tips.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        tips.AddChild(Row("Newcomer hints", _hints));
        tips.AddChild(Row("Show seen hints again", _forget));
        tips.AddChild(_seen);
        (_brightnessRow, _brightness) = HudSlider.Make(DisplaySettings.GammaMin, DisplaySettings.GammaMax);
        _display.AddChild(Row("Brightness", _brightnessRow, SliderWidth));
        (_cameraRow, _camera) = HudSlider.Make(DisplaySettings.CameraMin, DisplaySettings.CameraMax, DisplaySettings.CameraNormal);
        _display.AddChild(Row("Camera distance", _cameraRow, SliderWidth));
        _display.AddChild(Row("Turn, gold and armor", _levelInfo));
        _credits.AddThemeConstantOverride("separation", HudTheme.GroupGap);
        _creditsScroll.AddChild(_credits);
        _pages = new PageDef[]
        {
            new(Page.Tips, "Tips", tips, new[] { _hints, _forget }),
            new(Page.Display, "Display", _display, new[] { _brightnessRow, _cameraRow, _levelInfo }),
            new(Page.Credits, "Credits", _creditsScroll, Array.Empty<Button>(), _creditsScroll, FillCredits),
        };

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", HudTheme.SectionGap);
        v.AddChild(_title);
        _list.AddThemeConstantOverride("separation", HudTheme.RowGap);
        _entries = _pages.Select(p =>
        {
            var b = Entry(p.Name);
            b.Pressed += () => ShowPage(p);
            _list.AddChild(b);
            return b;
        }).ToArray();
        v.AddChild(_list);
        foreach (var p in _pages)
            v.AddChild(p.Body);
        v.AddChild(_scrollHint);
        v.AddChild(HudTheme.Divider());
        _back.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _back.FocusMode = Control.FocusModeEnum.None;
        v.AddChild(_back);
        _panel.AddChild(v);
        AddChild(_panel);
        _cursor = new KeyCursor(0, _back);
        _hints.Pressed += () => ToggleHints?.Invoke();
        _forget.Pressed += () => ForgetHints?.Invoke();
        _brightness.Changed += g => BrightnessChanged?.Invoke(g);
        _brightness.Released += () => DisplayLetGo?.Invoke();
        _camera.Changed += z => CameraChanged?.Invoke(z);
        _camera.Released += () => DisplayLetGo?.Invoke();
        _levelInfo.Pressed += () => ToggleLevelInfo?.Invoke();
        _back.Pressed += Back;
        ShowPage(null);
        Visible = false;
    }

    public bool IsOpen() => Visible;

    /// <summary>The page on show, for tests.</summary>
    public Page Shown() => _page?.Id ?? Page.List;

    /// <summary>Opens `page` in the panel, as its Row does, for tests.</summary>
    public void OpenPage(Page page) => ShowPage(_pages.FirstOrDefault(p => p.Id == page));

    public override void _EnterTree()
    {
        HudButton.PadKeysChanged += Keys;
        GetViewport().SizeChanged += Place;
        _cursor.Attach();
        Keys();
    }

    public override void _ExitTree()
    {
        HudButton.PadKeysChanged -= Keys;
        GetViewport().SizeChanged -= Place;
        _cursor.Detach();
    }

    private void Keys()
    {
        HudButton.SetKey(_back, HudButton.BackKey());
        HudText.SetKeyHint(_scrollHint, HudButton.PadKeys() ? "{Stick} or {D-pad}: scroll" : "{Arrows}, {PgUp} {PgDn} or {wheel}: scroll");
    }

    /// <summary>Opens on the list of pages, the cursor on the first.</summary>
    public void Open()
    {
        if (Visible)
            return;
        Visible = true;
        HudTheme.SetBlur(_backdrop, 1); // opens blurred, whatever page it closed on
        ShowPage(null);
    }

    /// <summary>Closes it from any page, as Back from the list does.</summary>
    public void Close()
    {
        if (!Visible)
            return;
        SetClear(false);
        Visible = false;
        Closed?.Invoke();
    }

    /// <summary>Back: from a page to the list, on that page; from the list, closes.</summary>
    private void Back()
    {
        if (_page == null)
            Close();
        else
            ShowPage(null, from: _page);
    }

    /// <summary>Shows `page` (null: the list, the cursor on `from`'s Row or the first).</summary>
    private void ShowPage(PageDef? page, PageDef? from = null)
    {
        _page = page;
        _title.Text = page?.Name ?? "Settings";
        _list.Visible = page == null;
        foreach (var p in _pages)
            p.Body.Visible = p == page;
        _scrollHint.Visible = page?.Scroll != null;
        SetClear(page?.Id == Page.Display);
        page?.Showing?.Invoke();
        if (page?.Scroll is { } scroll)
            scroll.ScrollVertical = 0;
        if (page == null)
            _cursor.Replace(from == null ? 0 : Array.IndexOf(_pages, from), _entries.Append(_back).ToArray());
        else
            _cursor.Replace(0, page.Buttons.Append(_back).ToArray());
        _cursor.Open();
        CallDeferred(MethodName.Place);
    }

    /// <summary>Shows the hints' state: On/Off and how many were seen.</summary>
    public void ShowHints(bool on, int seen, int total)
    {
        HudButton.SetToggle(_hints, on, on ? "On" : "Off");
        if (Visible)
            _cursor.Frame();
        _seen.Text = $"{seen} of {total} hints seen";
    }

    /// <summary>Shows the saved gamma on the Brightness slider.</summary>
    public void ShowBrightness(float gamma) => _brightness.Show(gamma);

    /// <summary>Shows the camera's distance on its slider (the saved one, or the wheel's, pinch's or stick's).</summary>
    public void ShowCamera(float zoom) => _camera.Show(zoom);

    /// <summary>Shows whether LevelInfo shows every tile (On) or only Dlvl (Off).</summary>
    public void ShowLevelInfo(bool on)
    {
        HudButton.SetToggle(_levelInfo, on, on ? "On" : "Off");
        if (Visible)
            _cursor.Frame(); // SetToggle redrew the face the cursor frame is drawn on
    }

    /// <summary>"Turn, gold and armor"'s On / Off, for tests.</summary>
    public string LevelInfoText() => _levelInfo.Text;
    /// <summary>Presses "Turn, gold and armor" as the player does, for tests.</summary>
    public void PressLevelInfo() => _levelInfo.EmitSignal(BaseButton.SignalName.Pressed);

    /// <summary>Display's clear view: the blur fades out (or back in), Main hides (or shows) the HUD; leaving it lets the sliders go.</summary>
    private void SetClear(bool clear)
    {
        if (clear == _clear)
            return;
        _clear = clear;
        _blurTween?.Kill();
        _blurTween = CreateTween();
        HudTheme.FadeBlur(_backdrop, _blurTween, HudTheme.BlurAmount(_backdrop), clear ? 0 : 1);
        ClearView?.Invoke(clear);
        if (!clear)
            DisplayLetGo?.Invoke();
    }

    /// <summary>The Brightness slider's value, for tests.</summary>
    public float BrightnessValue() => _brightness.Value;
    /// <summary>The keys' cursor is on the Brightness slider, for tests.</summary>
    public bool CursorOnBrightness() => _cursor.At == _brightnessRow;
    /// <summary>Moves Brightness as the player does, for tests and previews.</summary>
    public void SetBrightness(float gamma) => _brightness.Set(gamma);
    /// <summary>The Camera distance slider's value, for tests.</summary>
    public float CameraValue() => _camera.Value;
    /// <summary>The keys' cursor is on the Camera distance slider, for tests.</summary>
    public bool CursorOnCamera() => _cursor.At == _cameraRow;
    /// <summary>Moves Camera distance as the player does, for tests and previews.</summary>
    public void SetCamera(float zoom) => _camera.Set(zoom);
    /// <summary>The backdrop's blur, 0 (the clear view) to 1, for tests.</summary>
    public float BlurAmount() => HudTheme.BlurAmount(_backdrop);

    public string HintsText() => _hints.Text;
    public void PressHints() => _hints.EmitSignal(BaseButton.SignalName.Pressed);

    /// <summary>The words on the button under the keys' cursor.</summary>
    public string CursorText() => _cursor.At?.Text ?? "";

    /// <summary>Credits' texts, for tests.</summary>
    public string CreditsText() => string.Join("\n", _credits.GetChildren().SelectMany(s => s.GetChildren()).OfType<Label>().Select(l => l.Text));

    /// <summary>How far the page on show is scrolled, for tests.</summary>
    public int Scrolled() => _page?.Scroll?.ScrollVertical ?? 0;

    /// <summary>A key while open; always taken.</summary>
    public void HandleKey(InputEventKey k)
    {
        if (k.Keycode == Key.Escape)
            Back();
        else if (CursorSlider() is { } slider && k.Keycode is Key.Left or Key.Right)
            slider.Nudge(k.Keycode == Key.Left ? -1 : 1);
        else if (_page?.Scroll is not { } scroll || !HudTheme.ScrollKey(scroll, k.Keycode))
            _cursor.Key(k);
    }

    /// <summary>A pad button while open; always taken.</summary>
    public void PadButton(JoyButton b)
    {
        var scroll = _page?.Scroll;
        switch (b)
        {
            case JoyButton.B: Back(); break;
            case JoyButton.Start: Close(); break;
            case JoyButton.DpadUp when scroll != null: HudTheme.ScrollKey(scroll, Key.Up); break;
            case JoyButton.DpadDown when scroll != null: HudTheme.ScrollKey(scroll, Key.Down); break;
            case JoyButton.LeftShoulder when scroll != null: HudTheme.ScrollKey(scroll, Key.Pageup); break;
            case JoyButton.RightShoulder when scroll != null: HudTheme.ScrollKey(scroll, Key.Pagedown); break;
            case JoyButton.DpadLeft when CursorSlider() is { } slider: slider.Nudge(-1); break;
            case JoyButton.DpadRight when CursorSlider() is { } slider: slider.Nudge(1); break;
            case JoyButton.DpadUp or JoyButton.DpadLeft: _cursor.Step(-1); break;
            case JoyButton.DpadDown or JoyButton.DpadRight: _cursor.Step(1); break;
            case JoyButton.A: _cursor.Press(); break;
        }
    }

    /// <summary>The slider under the keys' cursor, or null: ←/→ move it, not the cursor.</summary>
    private HudSlider? CursorSlider() =>
        _page?.Id != Page.Display ? null : _cursor.At == _brightnessRow ? _brightness : _cursor.At == _cameraRow ? _camera : null;

    /// <summary>
    /// A held ↑↓ on a scrolled page, or ←/→ on the slider under the cursor: the arrow keys, the D-pad or the stick, after `HoldDelay`
    /// (a press has stepped once), scroll or slide on (Main hands Settings key presses, not their echoes).
    /// </summary>
    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        var onSlider = CursorSlider();
        if (onSlider != _wasOnSlider)
            _held = 0; // an arrow held onto a slider waits again before it slides
        _wasOnSlider = onSlider;
        if (onSlider != null)
        {
            float stick = PadInput.Stick(true).X;
            if (stick != 0)
                onSlider.Slide(stick, delta);
            else if (Held(HeldAxis(Key.Left, Key.Right, JoyButton.DpadLeft, JoyButton.DpadRight), delta) is int x and not 0)
                onSlider.Slide(x, delta);
            return;
        }
        if (_page?.Scroll is not { } scroll)
            return;
        float y = PadInput.Stick(true).Y;
        if (y == 0)
            y = Held(HeldAxis(Key.Up, Key.Down, JoyButton.DpadUp, JoyButton.DpadDown), delta);
        else
            _held = HoldDelay; // the stick scrolls at once
        if (y != 0 && _held >= HoldDelay)
            scroll.ScrollVertical += Mathf.RoundToInt(y * HoldScrollRate * (float)delta);
    }

    /// <summary>-1, 0 or +1: the key or D-pad of that side held.</summary>
    private static int HeldAxis(Key negKey, Key posKey, JoyButton negPad, JoyButton posPad) =>
        Input.IsKeyPressed(posKey) || PadInput.Held(posPad) ? 1
        : Input.IsKeyPressed(negKey) || PadInput.Held(negPad) ? -1 : 0;

    /// <summary>Counts how long `axis` has been held; it only acts (returned) after `HoldDelay`, a press having stepped once.</summary>
    private int Held(int axis, double delta)
    {
        if (axis == 0)
        {
            _held = 0;
            return 0;
        }
        _held += delta;
        return _held >= HoldDelay ? axis : 0;
    }

    private void Place()
    {
        if (!Visible)
            return;
        var view = _panel.GetViewport().GetVisibleRect().Size;
        _creditsScroll.CustomMinimumSize = new Vector2(Mathf.Min(CreditsWidest, view.X * CreditsWidestShare), Mathf.Round(view.Y * CreditsTallest));
        bool compact = HudTheme.Compact(view);
        _title.Visible = _page?.Id != Page.Display || !compact; // a phone keeps more of the view clear
        _display.AddThemeConstantOverride("separation", compact ? HudTheme.RowGap : HudTheme.SectionGap); // and the Hero above the panel
        var size = _panel.GetCombinedMinimumSize();
        _panel.Size = size;
        _panel.Position = _page?.Id == Page.Display // at the bottom, the view clear above it
            ? new Vector2((view.X - size.X) / 2, view.Y - size.Y - HudTheme.BottomEdge)
            : (view - size) / 2;
    }

    /// <summary>A page in the list: a Row of its name, a › at its right.</summary>
    private static Button Entry(string name)
    {
        var b = HudButton.Make(ButtonKind.Row, name);
        b.Alignment = HorizontalAlignment.Left;
        b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        b.CustomMinimumSize = new Vector2(0, HudTheme.ButtonHeight(HudTheme.TextLarge));
        b.FocusMode = Control.FocusModeEnum.None;
        var chevron = HudTheme.MakeIconRect("ui_chevron_right", new Vector2(HudTheme.IconCommand, HudTheme.IconCommand), HudTheme.BronzeBright)!;
        chevron.MouseFilter = Control.MouseFilterEnum.Ignore;
        chevron.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.RightWide);
        chevron.OffsetLeft = -HudTheme.IconCommand - HudButton.RowInset;
        chevron.OffsetRight = -HudButton.RowInset;
        b.AddChild(chevron);
        return b;
    }

    private static Control Row(string label, Button b, float width = RowButtonWidth)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", HudTheme.SpaceXl);
        var l = HudText.Make(TextRole.Row);
        l.Text = label;
        l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        h.AddChild(l);
        b.CustomMinimumSize = new Vector2(width, b.CustomMinimumSize.Y); // Make gave the height
        b.FocusMode = Control.FocusModeEnum.None;
        h.AddChild(b);
        return h;
    }

    // ── Credits ──

    private static readonly string[] FontLicenses =
    {
        "res://Assets/Fonts/Cinzel-OFL.txt", "res://Assets/Fonts/CinzelDecorative-OFL.txt",
        "res://Assets/Fonts/Alegreya-OFL.txt", "res://Assets/Fonts/JetBrainsMono-OFL.txt",
    };
    private const string OflStart = "This Font Software is licensed"; // where a font's license file turns from its copyright lines to the license

    /// <summary>Builds Credits the first time it opens: the texts are long, and most runs never look.</summary>
    private void FillCredits()
    {
        if (_credits.GetChildCount() > 0)
            return;
        var fonts = FontLicenses.Select(FileText).ToArray();
        Section("Nethermost", "By Matkala Studios.");
        Section("NetHack", "NetHack, Copyright 1985–2026 by Stichting Mathematisch Centrum and M. Stephenson.\n"
            + "By the NetHack DevTeam, under the NetHack General Public License (below).");
        Section("Godot Engine", "Copyright (c) 2014-present Godot Engine contributors.\nCopyright (c) 2007-2014 Juan Linietsky, Ariel Manzur.\n"
            + "Under the MIT License, with its third-party parts (below).");
        Section("godot-cpp", "Copyright (c) 2017-present Godot Engine contributors. Under the MIT License.");
        Section(".NET", "Copyright (c) .NET Foundation and Contributors. Under the MIT License (below).");
        Section("Fonts", "Cinzel, Cinzel Decorative, Alegreya and JetBrains Mono, under the SIL Open Font License 1.1 (below).\n"
            + string.Join("\n", fonts.Select(f => Before(f, OflStart))));
        Section("NetHack General Public License", FileText("res://Credits/NetHack-license.txt"));
        Section("SIL Open Font License 1.1", After(fonts[0], OflStart));
        Section("Godot Engine (MIT License)", Engine.GetLicenseText());
        Section("Godot Engine's third-party parts", GodotParts());
        foreach (var (name, text) in Engine.GetLicenseInfo())
            Section($"License: {name.AsString()}", text.AsString());
        Section(".NET (MIT License)", FileText("res://Credits/dotnet-MIT.txt"));
    }

    /// <summary>A heading over its text, a Label per paragraph so no one Label is long.</summary>
    private void Section(string heading, string text)
    {
        var section = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        section.AddThemeConstantOverride("separation", HudTheme.HeadingGap);
        section.AddChild(HudText.Make(TextRole.Heading, heading));
        foreach (var paragraph in text.Trim().Split("\n\n"))
        {
            var l = HudText.Make(TextRole.Body, paragraph.Trim('\n'));
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            section.AddChild(l);
        }
        _credits.AddChild(section);
    }

    private static string FileText(string path)
    {
        if (Godot.FileAccess.FileExists(path))
            return Godot.FileAccess.GetFileAsString(path);
        GD.PushError($"Settings: Credits' {path} is missing");
        return "";
    }

    private static string Before(string text, string mark) => text.IndexOf(mark) is var i and >= 0 ? text[..i].Trim() : text.Trim();
    private static string After(string text, string mark) => text.IndexOf(mark) is var i and >= 0 ? text[i..] : text;

    /// <summary>Godot's third-party parts: who holds each one's copyright, under which license (whose text follows).</summary>
    private static string GodotParts()
    {
        var sb = new StringBuilder();
        foreach (var component in Engine.GetCopyrightInfo())
        {
            if (sb.Length > 0)
                sb.Append("\n\n");
            sb.Append(component["name"].AsString());
            foreach (var part in component["parts"].AsGodotArray<Godot.Collections.Dictionary>())
            {
                foreach (var holder in part["copyright"].AsStringArray())
                    sb.Append("\n  © ").Append(holder);
                sb.Append("\n  License: ").Append(part["license"].AsString());
            }
        }
        return sb.ToString();
    }
}
