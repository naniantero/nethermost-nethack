using Godot;
using Godot.Collections;
using System.Threading.Tasks;

namespace NetHack3D.Tests;

/// <summary>
/// A Core menu's keys' cursor (.scratch/keyboard-cursor/spec.md): it starts on the Primary (OK, Close);
/// Tab walks the lines then the footer, Shift-Tab back; Space presses what's under it (a line toggles),
/// Enter presses a footer button or the Primary; untouched, Enter and Space answer as before.
/// </summary>
public static class MenuKeysTest
{
    public static async Task Run(TestContext ctx)
    {
        var menu = new MenuOverlay();
        ctx.Root.AddChild(menu);
        await ctx.WaitFrame();
        int[]? picked = null;
        bool cancelled = false;
        menu.chosen += p => picked = p;
        menu.cancelled += () => cancelled = true;
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });

        // Pick-any: OK is the Primary.
        menu.Apply(Menu(MenuOverlay.PICK_ANY));
        await ctx.WaitFrame();
        ctx.Check("menu: the cursor starts on OK", menu.CursorText() == "OK", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        ctx.Check("menu: Tab from OK goes on to Cancel", menu.CursorText() == "Cancel", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        ctx.Check("menu: Tab from the last button wraps to the first line", menu._cursor == 1, menu.CursorText());
        Press(menu, Godot.Key.Space);
        ctx.Check("menu: Space on a line marks it, the menu stays", menu._selected[1] && menu.IsOpen());
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Tab, shift: true);
        ctx.Check("menu: Shift-Tab goes back", menu._cursor == 1, menu.CursorText());
        Press(menu, Godot.Key.Down);
        ctx.Check("menu: ↓ walks the lines", menu._cursor == 2, menu.CursorText());
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: Enter on a line answers with the Primary (OK)", picked is { Length: 1 } && picked[0] == 1 && !menu.IsOpen());

        picked = null;
        menu.Apply(Menu(MenuOverlay.PICK_ANY));
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: Enter on Cancel cancels", cancelled && picked == null && !menu.IsOpen());

        cancelled = false;
        menu.Apply(Menu(MenuOverlay.PICK_ANY));
        Press(menu, Godot.Key.B);
        Press(menu, Godot.Key.Space);
        ctx.Check("menu: untouched, Space answers as before (letters still mark)", picked is { Length: 1 } && picked[0] == 2);

        // Pick-one: no Primary, so the cursor starts nowhere and Tab enters the lines.
        picked = null;
        menu.Apply(Menu(MenuOverlay.PICK_ONE));
        ctx.Check("menu: pick-one starts with no cursor", menu.CursorText() == "", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: pick-one, Enter on a line picks it", picked is { Length: 1 } && picked[0] == 2, picked == null ? "null" : string.Join(",", picked));

        // A menu to read: Close is the Primary.
        cancelled = false;
        menu.Apply(Menu(MenuOverlay.PICK_NONE));
        ctx.Check("menu: a menu to read starts on Close", menu.CursorText() == "Close", menu.CursorText());
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: Enter closes it", cancelled && !menu.IsOpen());

        // The mouse hides the cursor; Tab brings it back.
        menu.Apply(Menu(MenuOverlay.PICK_ANY));
        HudButton.NoteDevice(new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left });
        ctx.Check("menu: a click hides the cursor", menu.CursorText() == "", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        ctx.Check("menu: Tab after the mouse starts at the first line", menu._cursor == 1, menu.CursorText());
        menu.Cancel();
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });
        menu.Apply(Menu(MenuOverlay.PICK_ANY));
        ctx.Check("menu: opened after a key, the cursor shows again", menu.CursorText() == "OK", menu.CursorText());
        menu.Cancel();

        menu.QueueFree();
        await ctx.WaitFrame();
    }

    private static Dictionary Menu(int how)
    {
        var items = new Godot.Collections.Array();
        items.Add(Line("Weapons", "", false));
        items.Add(Line("a dagger", "a", true));
        items.Add(Line("b dagger", "b", true));
        items.Add(Line("c dagger", "c", true));
        return new Dictionary { ["menu"] = new Dictionary { ["how"] = how, ["items"] = items, ["prompt"] = "Pick" } };
    }

    private static Dictionary Line(string text, string letter, bool selectable) =>
        new() { ["text"] = text, ["letter"] = letter, ["selectable"] = selectable, ["selected"] = false };

    private static void Press(MenuOverlay m, Godot.Key k, bool shift = false)
    {
        var e = new InputEventKey { Pressed = true, Keycode = k, ShiftPressed = shift };
        if (k is >= Godot.Key.A and <= Godot.Key.Z)
            e.Unicode = (int)'a' + (int)(k - Godot.Key.A);
        HudButton.NoteDevice(e);
        m.HandleKey(e);
    }
}
