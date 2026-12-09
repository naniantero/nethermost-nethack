using System;
using Godot;
using Godot.Collections;

namespace NetHack3D;

/// <summary>
/// A HUD box that takes part in Godot's drag and drop through the three hooks its owner sets:
/// what a drag from it carries (null: no drag), whether a drop fits, and the drop itself.
/// Drag data is a Dictionary: {"kind": "item", "letter"} or {"kind": "slot", "tab", "n", ...}.
/// </summary>
public partial class DragTile : Panel
{
    public Func<Vector2, Variant>? DragFrom { get; set; }
    public Func<Dictionary, bool>? Accepts { get; set; }
    public Action<Dictionary>? DropHere { get; set; }

    public override Variant _GetDragData(Vector2 atPosition) =>
        DragFrom?.Invoke(atPosition) ?? default;

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        data.VariantType == Variant.Type.Dictionary && Accepts != null && Accepts(data.AsGodotDictionary());

    public override void _DropData(Vector2 atPosition, Variant data) =>
        DropHere?.Invoke(data.AsGodotDictionary());
}

/// <summary>
/// The slot-sized copy that follows the pointer during a drag: the Glyph (or Command icon) and the
/// letter in a gold-bordered slot. With an `offBar` test it shows a red tag ("✕ Unpin", "✕ Empty") while the
/// pointer is off the hotbar.
/// </summary>
public partial class DragGhost : Control
{
    private readonly Label _tag;
    private readonly Func<bool>? _offBar;

    public DragGhost(string glyph, Color glyphColor, string letter, Func<bool>? offBar, string tag = "✕ Unpin")
    {
        _offBar = offBar;
        MouseFilter = MouseFilterEnum.Ignore;
        float s = Hotbar.SLOT, h = Hotbar.SLOT_H; // the Hotbar slot it drops into
        var p = new Panel { Size = new Vector2(s, h), Position = new Vector2(-s * 0.3f, -s * 0.3f), Modulate = new Color(1, 1, 1, 0.85f), MouseFilter = MouseFilterEnum.Ignore };
        var mat = HudTheme.ApplySlotShader(p, HudTheme.GoldAccent, filled: true, borderPx: HudTheme.SlotBorder, cornerRadius: HudTheme.SlotRadius);
        mat.SetShaderParameter("hover_t", 1.0f);
        AddChild(p);

        var g = HudText.Glyph(glyph, HudTheme.GlyphSlot, glyphColor);
        g.HorizontalAlignment = HorizontalAlignment.Center;
        g.VerticalAlignment = VerticalAlignment.Center;
        g.Size = new Vector2(s, h);
        p.AddChild(g);

        var l = HudText.Make(TextRole.Caption, letter);
        l.Position = new Vector2(s - 12, 1);
        p.AddChild(l);

        _tag = Vitals.TextLabel(HudTheme.TextBody, new Color(1.0f, 0.42f, 0.36f));
        _tag.Text = tag;
        _tag.Position = p.Position + new Vector2(0, -22);
        _tag.Visible = false;
        AddChild(_tag);
    }

    public override void _Process(double delta) => _tag.Visible = _offBar?.Invoke() ?? false;
}
