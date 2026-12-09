using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Item questions with the real Core: i shows and hides the pack column without the Core's i menu,
/// and "What do you want to wield?" is a Menu that ItemQuestion takes for the pack column.
/// </summary>
public static class ItemQuestionTest
{
    private const string Rt = "user://test_runtime_itemq";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) => count++;
        ulong end = Time.GetTicksMsec() + 5000;
        while (count == 0 && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        await ctx.WaitSeconds(0.3);
        ctx.Check("itemq: Core starts", count > 0);

        bool wasCollapsed = main.Inventory.IsCollapsed();
        await Key(ctx, Godot.Key.I);
        ctx.Check("itemq: i hides the pack column", main.Inventory.IsCollapsed() != wasCollapsed);
        ctx.Check("itemq: i opens no Core menu", !main.Menu.IsOpen());
        await Key(ctx, Godot.Key.I);
        ctx.Check("itemq: i again shows it", main.Inventory.IsCollapsed() == wasCollapsed);
        bool Letter(string l) => main.Inventory.Tile(l)?.GetNodeOrNull<Control>(ItemTile.KeycapName)?.Visible == true;
        ctx.Check("itemq: no letters on the pack's tiles when nothing asks", !Letter("a") && !Letter("b"));

        main.SendKey('w');
        await ctx.WaitSeconds(0.5);
        var snap = main.CurrentSnapshot!;
        ctx.Check("itemq: the wield Menu is an ItemQuestion",
            snap.Menu != null && ItemQuestion.From(snap.Menu, snap.Invent) is { } q && q.Letters.Any());
        ctx.Check("itemq: w asks in the pack column, no dialog", main.Inventory.Asking() && !main.Menu.IsOpen());
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift }); // keyboard keycaps, whatever ran before
        ctx.Check("itemq: the extras and Cancel are buttons",
            string.Join("|", main.Inventory.AskButtonTexts()) == "Bare hands [-]|Cancel [Esc]",
            string.Join("|", main.Inventory.AskButtonTexts()));
        HudButton.NoteDevice(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
        ctx.Check("itemq: on the pad, Cancel's keycap turns to Ⓑ",
            main.Inventory.AskButtonTexts()[^1] == "Cancel [Ⓑ]", string.Join("|", main.Inventory.AskButtonTexts()));
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });
        ctx.Check("itemq: the shield is dimmed, the dagger lit",
            main.Inventory.Tile("c")!.Modulate.A < 0.5f && main.Inventory.Tile("b")!.Modulate.A > 0.9f);
        ctx.Check("itemq: while asking, the tiles show their letters", Letter("b") && Letter("c"));
        await Shot(ctx, "itemq_ask");

        await Key(ctx, Godot.Key.Escape);
        await ctx.WaitSeconds(0.4);
        ctx.Check("itemq: Esc cancels the question", !main.Inventory.Asking() && main.CurrentSnapshot!.Menu == null);
        ctx.Check("itemq: the tiles are plain again, without letters", main.Inventory.Tile("c")!.Modulate.A > 0.9f && !Letter("c"));

        main.SendKey('w');
        await ctx.WaitSeconds(0.5);
        ctx.Check("itemq: a dimmed tile answers too", main.Inventory.AskAnswer("c") is { Again: true });
        main.Inventory.Activate("c");
        await ctx.WaitSeconds(0.8);
        snap = main.CurrentSnapshot!;
        ctx.Check("itemq: clicking the dimmed shield goes through list everything, no list left open",
            !main.Inventory.Asking() && snap.Menu == null && !main.Menu.IsOpen(), snap.Menu?.Prompt ?? "");
        if (snap.Prompt.Length > 0)
            await Key(ctx, Godot.Key.Escape);
        await ctx.WaitSeconds(0.3);

        if (!main.Inventory.IsCollapsed())
            main.Inventory.Toggle();
        main.SendKey('w');
        await ctx.WaitSeconds(0.5);
        ctx.Check("itemq: a question opens a collapsed column", !main.Inventory.IsCollapsed());
        main.Inventory.Activate("b");
        await ctx.WaitSeconds(0.5);
        var dagger = main.CurrentSnapshot!.Invent.FirstOrDefault(it => it.Letter == "b");
        ctx.Check("itemq: clicking the dagger wields it", dagger?.Slot == "weapon", dagger?.Name ?? "-");
        ctx.Check("itemq: the column collapses again after", main.Inventory.IsCollapsed() && !main.Inventory.Asking());
        await Shot(ctx, "itemq_tab");

        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>With ITEMQ_SHOTS set to a folder (and a window, not --headless), saves the screen there.</summary>
    private static async Task Shot(TestContext ctx, string name)
    {
        string dir = OS.GetEnvironment("ITEMQ_SHOTS");
        if (dir == "")
            return;
        await ctx.WaitSeconds(0.3);
        ctx.Root.GetTexture().GetImage().SavePng($"{dir}/{name}.png");
    }

    private static async Task Key(TestContext ctx, Key k, char ch = '\0')
    {
        if (ch == '\0' && k >= Godot.Key.A && k <= Godot.Key.Z)
            ch = (char)('a' + (k - Godot.Key.A));
        Input.ParseInputEvent(new InputEventKey { Keycode = k, Unicode = ch, Pressed = true });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventKey { Keycode = k, Pressed = false });
        await ctx.WaitSeconds(0.2);
    }
}
