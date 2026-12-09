using Godot;

namespace NetHack3D;

/// <summary>
/// The one look of a hover tip: a popover frame, the first line a gold `Subtitle`, the rest `Body`.
/// Godot's own tooltip (grey box, sans font) never shows: every control with a `TooltipText` is one
/// of the Tip* classes below (or overrides `_MakeCustomTooltip` with `HudTip.Panel`).
/// </summary>
public static class HudTip
{
    public static Control Panel(string text)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        HudTheme.ApplyPopoverFrame(p);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", HudTheme.RowGap);
        p.AddChild(v);
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var l = HudText.Make(i == 0 ? TextRole.Subtitle : TextRole.Body);
            l.Text = lines[i];
            v.AddChild(l);
        }
        return p;
    }
}

/// <summary>A Button whose tooltip is a HUD tip.</summary>
public partial class TipButton : Button
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}

/// <summary>A Panel whose tooltip is a HUD tip.</summary>
public partial class TipPanel : Panel
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}

/// <summary>A PanelContainer whose tooltip is a HUD tip.</summary>
public partial class TipPanelContainer : PanelContainer
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}

/// <summary>A MarginContainer whose tooltip is a HUD tip.</summary>
public partial class TipMargin : MarginContainer
{
    public override GodotObject _MakeCustomTooltip(string forText) => HudTip.Panel(forText);
}
