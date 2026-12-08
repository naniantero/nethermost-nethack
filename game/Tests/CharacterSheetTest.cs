using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Character sheet, end to end with the real Core: Ctrl-X opens our sheet instead of the
/// Core's text window, filled from the starting Valkyrie's inventory and status.
/// </summary>
public static class CharacterSheetTest
{
    private const string Rt = "user://test_runtime_sheet";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Snapshot? snap = null;
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            count++;
        };

        async Task<bool> NextSnap(double timeout = 5.0)
        {
            int before = count;
            ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
            while ((count == before || (snap != null && snap.Step) || main.IsStepping()) && Time.GetTicksMsec() < end)
                await ctx.WaitFrame();
            await ctx.WaitFrame();
            return count != before && snap != null && !snap.Step;
        }

        ctx.Check("sheet: Core starts", await NextSnap());
        ctx.Check("sheet: closed in normal play", !main.Sheet.IsOpen());

        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.X, CtrlPressed = true });
        await NextSnap(); // the Core's attributes window
        await NextSnap(); // the Core's answer after the sheet dismissed that window
        ctx.Check("sheet: Ctrl-X opens the Character sheet", main.Sheet.IsOpen());
        ctx.Check("sheet: not the Core's text window", !main.Menu.IsOpen());
        ctx.Check("sheet: the Core is not left waiting on its window", snap?.Menu == null,
            $"menu={snap?.Menu?.Items.Count}");

        // A Valkyrie starts wielding a weapon and wearing a small shield; no helmet.
        string weapon = main.Sheet.SlotTip("weapon");
        ctx.Check("sheet: the wielded weapon fills its slot", weapon.Contains("weapon in"), weapon);
        ctx.Check("sheet: the shield fills the off-hand", main.Sheet.SlotTip("offhand").Contains("shield"),
            main.Sheet.SlotTip("offhand"));
        ctx.Check("sheet: the helmet slot is empty", main.Sheet.SlotEmpty("helmet"));
        ctx.Check("sheet: the attributes text is shown", main.Sheet.AttributesText().Contains("Valkyrie"),
            main.Sheet.AttributesText());

        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.Escape });
        await ctx.WaitFrame();
        ctx.Check("sheet: Esc closes it", !main.Sheet.IsOpen());

        // Ctrl-X toggles: open it again, then close it with the same key.
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.X, CtrlPressed = true });
        await NextSnap();
        await NextSnap();
        ctx.Check("sheet: Ctrl-X opens it again", main.Sheet.IsOpen());
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.X, CtrlPressed = true });
        await ctx.WaitFrame();
        ctx.Check("sheet: Ctrl-X again closes it", !main.Sheet.IsOpen());

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
