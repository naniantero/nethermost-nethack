using Godot;

namespace NetHack3D;

/// <summary>
/// The keys' place among a surface's buttons, shown as the gold cursor frame (`HudButton.SetCursor`):
/// Tab / Shift-Tab and the arrows walk the buttons, Space and Enter press the one under it. It starts on
/// the Primary, shown when keys or the pad were used last; after the mouse or a touch it hides until Tab
/// or an arrow (.scratch/keyboard-cursor/spec.md, developer's choice 2026-12-10). Hidden, Enter and Space
/// press the Primary, as before the cursor. A surface calls Attach/Detach from its _EnterTree/_ExitTree.
/// </summary>
public sealed class KeyCursor
{
    private Button[] _buttons = System.Array.Empty<Button>();
    private int _primary;
    private int _at;
    private bool _shown;

    public KeyCursor(int primary, params Button[] buttons) => Set(primary, buttons);

    /// <summary>The buttons in Tab order and the Primary's place among them; puts the cursor on the Primary.</summary>
    public void Set(int primary, params Button[] buttons)
    {
        _buttons = buttons;
        _primary = Mathf.Clamp(primary, 0, System.Math.Max(0, buttons.Length - 1));
        _at = _primary;
        Frame();
    }

    /// <summary>New buttons in place of the old (a surface rebuilt them): the cursor keeps its place and whether it shows.</summary>
    public void Replace(int primary, params Button[] buttons)
    {
        _buttons = buttons;
        _primary = Mathf.Clamp(primary, 0, System.Math.Max(0, buttons.Length - 1));
        _at = Mathf.Clamp(_at, 0, System.Math.Max(0, buttons.Length - 1));
        Frame();
    }

    /// <summary>Shows the cursor on the Primary (Tab brought the keys here).</summary>
    public void Show()
    {
        _shown = true;
        _at = _primary;
        Frame();
    }

    public void Attach() => HudButton.PointerUsed += Hide;
    public void Detach() => HudButton.PointerUsed -= Hide;

    /// <summary>The surface opened: the cursor on the Primary, shown unless the mouse or a touch was used last.</summary>
    public void Open()
    {
        _at = _primary;
        _shown = !HudButton.PointerLast();
        Frame();
    }

    public bool Shown => _shown;

    /// <summary>The button under the cursor (the Primary while it hides), or null with no buttons.</summary>
    public Button? At => _buttons.Length > 0 ? _buttons[_at] : null;

    /// <summary>The next (+1) or previous (-1) button that can be pressed; hidden, it only shows where it is.</summary>
    public void Step(int d)
    {
        if (_buttons.Length == 0)
            return;
        if (!_shown)
            _shown = true;
        else
        {
            for (int n = 0; n < _buttons.Length; n++)
            {
                _at = Mathf.PosMod(_at + d, _buttons.Length);
                if (Usable(_buttons[_at]))
                    break;
            }
        }
        Frame();
    }

    /// <summary>Presses the button under the cursor (the Primary while it hides).</summary>
    public void Press()
    {
        if (At is Button b && Usable(b))
            b.EmitSignal(BaseButton.SignalName.Pressed);
    }

    /// <summary>Hides the cursor and puts it back on the Primary.</summary>
    public void Hide()
    {
        _shown = false;
        _at = _primary;
        Frame();
    }

    /// <summary>Tab, Shift-Tab, the arrows, Enter and Space; false for any other key.</summary>
    public bool Key(InputEventKey k)
    {
        switch (k.Keycode)
        {
            case Godot.Key.Tab: Step(k.ShiftPressed ? -1 : 1); return true;
            case Godot.Key.Up or Godot.Key.Left: Step(-1); return true;
            case Godot.Key.Down or Godot.Key.Right: Step(1); return true;
            case Godot.Key.Enter or Godot.Key.KpEnter or Godot.Key.Space: Press(); return true;
        }
        return false;
    }

    /// <summary>Draws the frame again (after a button's look changed, e.g. a Toggle flipped).</summary>
    public void Frame()
    {
        for (int i = 0; i < _buttons.Length; i++)
            if (GodotObject.IsInstanceValid(_buttons[i]))
                HudButton.SetCursor(_buttons[i], _shown && i == _at);
    }

    private static bool Usable(Button b) => GodotObject.IsInstanceValid(b) && b.IsVisibleInTree() && !b.Disabled;
}
