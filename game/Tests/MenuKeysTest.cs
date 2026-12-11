using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// A Core menu's keys' cursor (.scratch/keyboard-cursor/spec.md): it starts on the Primary (OK, Close);
/// Tab walks the lines then the footer, Shift-Tab back; Space presses what's under it (a line toggles),
/// Enter presses a footer button or the Primary; untouched, Enter and Space answer as before.
/// A long menu on a short screen, or one resized while it shows, scrolls its lines and keeps the title,
/// the footer, the marks and the cursor's line on screen.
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
        TestContext.UseKeys();

        // Pick-any: OK is the Primary.
        menu.Apply(Menu(MenuHow.Any));
        await ctx.WaitFrame();
        ctx.Check("menu: the cursor starts on OK", menu.CursorText() == "OK", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        ctx.Check("menu: Tab from OK goes on to Cancel", menu.CursorText() == "Cancel", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        ctx.Check("menu: Tab from the last button wraps to the first line", menu.CursorLine() == 1, menu.CursorText());
        Press(menu, Godot.Key.Space);
        ctx.Check("menu: Space on a line marks it, the menu stays", menu.IsMarked(1) && menu.IsOpen());
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Tab, shift: true);
        ctx.Check("menu: Shift-Tab goes back", menu.CursorLine() == 1, menu.CursorText());
        Press(menu, Godot.Key.Down);
        ctx.Check("menu: ↓ walks the lines", menu.CursorLine() == 2, menu.CursorText());
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: Enter on a line answers with the Primary (OK)", picked is { Length: 1 } && picked[0] == 1 && !menu.IsOpen());

        picked = null;
        menu.Apply(Menu(MenuHow.Any));
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: Enter on Cancel cancels", cancelled && picked == null && !menu.IsOpen());

        cancelled = false;
        menu.Apply(Menu(MenuHow.Any));
        Press(menu, Godot.Key.B);
        Press(menu, Godot.Key.Space);
        ctx.Check("menu: untouched, Space answers as before (letters still mark)", picked is { Length: 1 } && picked[0] == 2);

        // Pick-one: no Primary, so the cursor starts nowhere and Tab enters the lines.
        picked = null;
        menu.Apply(Menu(MenuHow.One));
        ctx.Check("menu: pick-one starts with no cursor", menu.CursorText() == "", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Tab);
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: pick-one, Enter on a line picks it", picked is { Length: 1 } && picked[0] == 2, picked == null ? "null" : string.Join(",", picked));

        // A menu to read: Close is the Primary.
        cancelled = false;
        menu.Apply(Menu(MenuHow.None));
        ctx.Check("menu: a menu to read starts on Close", menu.CursorText() == "Close", menu.CursorText());
        Press(menu, Godot.Key.Enter);
        ctx.Check("menu: Enter closes it", cancelled && !menu.IsOpen());

        // The mouse hides the cursor; Tab brings it back.
        menu.Apply(Menu(MenuHow.Any));
        TestContext.UsePointer();
        ctx.Check("menu: a click hides the cursor", menu.CursorText() == "", menu.CursorText());
        Press(menu, Godot.Key.Tab);
        ctx.Check("menu: Tab after the mouse starts at the first line", menu.CursorLine() == 1, menu.CursorText());
        menu.Cancel();
        TestContext.UseKeys();
        menu.Apply(Menu(MenuHow.Any));
        ctx.Check("menu: opened after a key, the cursor shows again", menu.CursorText() == "OK", menu.CursorText());
        menu.Cancel();

        // A long menu on a short screen: the lines scroll, the title and the footer stay on it.
        foreach (var size in new[] { new Vector2I(800, 360), new Vector2I(1280, 500), new Vector2I(640, 280) })
        {
            ctx.Root.Size = size;
            foreach (bool objects in new[] { false, true })
            {
                menu.Apply(Long(objects));
                await ctx.WaitFrame();
                await ctx.WaitFrame();
                var screen = new Rect2(Vector2.Zero, size);
                var (title, ok) = (menu.TitleRect(), menu.FooterRect());
                ctx.Check($"menu: {(objects ? "item grid" : "list")} at {size.X}x{size.Y}, title and OK on screen",
                    screen.Encloses(title) && screen.Encloses(ok), $"title {title}, OK {ok}");
                menu.Cancel();
            }
        }
        ctx.Root.Size = TestContext.DefaultSize;

        // Resized while it shows: narrower (laid out again), then only shorter (the list fits again).
        var small = new Vector2I(800, 360);
        menu.Apply(Long(true));
        await ctx.WaitFrame();
        Press(menu, Godot.Key.A);
        Press(menu, Godot.Key.Tab, shift: true); // from OK back onto the last line
        int last = menu.CursorLine();
        foreach (var size in new[] { small, new Vector2I(small.X, 300) })
        {
            ctx.Root.Size = size;
            await ctx.WaitFrame();
            await ctx.WaitFrame();
            await ctx.WaitFrame();
            var screen = new Rect2(Vector2.Zero, size);
            ctx.Check($"menu: resized to {size.X}x{size.Y} while it shows, title and OK stay on screen",
                screen.Encloses(menu.FooterRect()) && screen.Encloses(menu.TitleRect()),
                $"title {menu.TitleRect()}, OK {menu.FooterRect()}");
            ctx.Check($"menu: resized to {size.X}x{size.Y}, the mark still shows", menu.MarkShown(1));
            var line = menu.LineRect(last);
            ctx.Check($"menu: resized to {size.X}x{size.Y}, the cursor's line stays in view",
                menu.CursorLine() == last && line.Position.Y >= 0 && line.End.Y <= menu.FooterRect().Position.Y,
                $"line {last} at {line}, OK {menu.FooterRect()}");
        }
        menu.Cancel();
        ctx.Root.Size = TestContext.DefaultSize;

        // A grid (object lines as tiles, in groups): the arrows walk the tiles (MenuCursor.GridStep).
        menu.Apply(Long(objects: true));
        await ctx.WaitFrame();
        Press(menu, Godot.Key.Right);
        ctx.Check("menu: in a grid → from the footer goes to the first tile", menu.CursorLine() == 1, menu.CursorText());
        Press(menu, Godot.Key.Right);
        ctx.Check("menu: in a grid → walks to the next tile", menu.CursorLine() == 2, menu.CursorText());
        Press(menu, Godot.Key.Down);
        int below = menu.CursorLine();
        ctx.Check("menu: in a grid ↓ goes a row down", below > 3 && below <= 17, menu.CursorText()); // a row of 2+ tiles on; 17: Long's group 1 ends
        Press(menu, Godot.Key.Up);
        ctx.Check("menu: in a grid ↑ comes back up the column", menu.CursorLine() == 2, menu.CursorText());
        menu.Cancel();

        // GDScript's way in (the ux-reviewer's screenshot recipe): a Snapshot Dictionary in the Bridge's keys.
        menu.Apply(new Godot.Collections.Dictionary
        {
            ["menu"] = new Godot.Collections.Dictionary
            {
                ["how"] = (int)MenuHow.Any,
                ["prompt"] = "Pick up what?",
                ["items"] = new Godot.Collections.Array
                {
                    new Godot.Collections.Dictionary { ["text"] = "Potions", ["selectable"] = false, ["selected"] = false },
                    new Godot.Collections.Dictionary { ["text"] = "a sky blue potion", ["selectable"] = true, ["is_object"] = true, ["glyph_ch"] = "!", ["glyph_color"] = 14, ["letter"] = "b", ["selected"] = false },
                },
            },
        });
        ctx.Check("menu: a Snapshot Dictionary (GDScript) opens it", menu.IsOpen() && menu.CursorText() == "OK", menu.CursorText());
        menu.Cancel();

        menu.QueueFree();
        await ctx.WaitFrame();
    }

    private static MenuData Long(bool objects)
    {
        var items = new List<MenuLine>();
        for (int i = 0; i < 40; i++)
        {
            if (i % 8 == 0)
                items.Add(Line($"Group {i / 8}", "", false));
            var l = Line($"{(char)('a' + i % 26)} - thing {i}", ((char)('a' + i % 26)).ToString(), true);
            if (objects)
                l = l with { IsObject = true, GlyphCh = ")", GlyphColor = NetHackPalette.Gray };
            items.Add(l);
        }
        return new MenuData(MenuHow.Any, "Pick up what?", items);
    }

    private static MenuData Menu(MenuHow how) => new(how, "Pick", new[]
    {
        Line("Weapons", "", false),
        Line("a dagger", "a", true),
        Line("b dagger", "b", true),
        Line("c dagger", "c", true),
    });

    private static MenuLine Line(string text, string letter, bool selectable) =>
        new(letter, text, selectable, Selected: false, GlyphCh: "", GlyphColor: NetHackPalette.Gray, IsObject: false);

    private static void Press(MenuOverlay m, Godot.Key k, bool shift = false)
    {
        var e = TestContext.KeyEvent(k, shift: shift);
        HudButton.NoteDevice(e);
        m.HandleKey(e);
    }
}
