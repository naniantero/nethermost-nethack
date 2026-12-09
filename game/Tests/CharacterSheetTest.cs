using System.Linq;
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

        // Throw on the wielded sword: the Core's item Menu leaves it out as unlikely, behind
        // "* (list everything)"; the verb goes through both Menus straight to the direction question.
        main.Items.Open();
        main.Items.SelectLetter("a");
        main.Items.PickVerb(System.Array.IndexOf(main.Items.VerbLabels(), "Throw"));
        for (int i = 0; i < 6 && (snap == null || snap.Prompt.Length == 0); i++)
            await NextSnap();
        ctx.Check("sheet: Throw on an unlikely item asks the direction, no item Menu left",
            snap != null && snap.Prompt.Contains("direction") && snap.Menu == null && !main.Menu.IsOpen(),
            $"prompt='{snap?.Prompt}' menu={snap?.Menu?.Prompt}");
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.Escape });
        await NextSnap();

        async Task OpenSheet()
        {
            ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.X, CtrlPressed = true });
            await NextSnap();
            await NextSnap();
        }

        async Task Click(Vector2 at)
        {
            ctx.Root.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            await ctx.WaitFrame();
            ctx.Root.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left });
            await ctx.WaitFrame();
            ctx.Root.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false });
            await ctx.WaitFrame();
        }

        // A filled slot opens the same Context list as its inventory tile; an empty one doesn't.
        await OpenSheet();
        await Click(main.Sheet.SlotRect("helmet").GetCenter());
        ctx.Check("sheet: an empty slot opens no Context list", !main.Sheet.VerbsOpen());
        await Click(main.Sheet.SlotRect("weapon").GetCenter());
        ctx.Check("sheet: clicking the weapon slot opens its Context list", main.Sheet.VerbsOpen());
        var invLabels = string.Join("|", NetHack3D.Core.ItemVerbs.ForItem(snap!.Invent.First(i => i.Letter == "a")).Select(v => v.Label));
        ctx.Check("sheet: the same verbs as the item's in the Items view",
            string.Join("|", main.Sheet.VerbLabels()) == invLabels, main.Sheet.VerbLabels().ToString());

        // A pick closes the sheet and the keys go out.
        main.Sheet.PickVerb(main.Sheet.VerbLabels().IndexOf("Unwield"));
        ctx.Check("sheet: a pick closes the sheet", !main.Sheet.IsOpen());
        await NextSnap();
        ctx.Check("sheet: the pick reached the Core",
            snap!.Invent.Any(it => it.Letter == "a" && it.Slot == ""), "weapon still wielded");

        async Task Pad(JoyButton b)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
        }

        // On the pad the D-pad moves over the slots, A opens a filled one's list, B backs out.
        await OpenSheet();
        ctx.Check("sheet: the pad cursor starts on the weapon slot", main.Sheet.FocusedSlot() == "weapon",
            main.Sheet.FocusedSlot());
        await Pad(JoyButton.DpadUp);
        ctx.Check("sheet: up leaves the weapon row for the body", main.Sheet.IsOpen() && main.Sheet.FocusedSlot() == "boots",
            main.Sheet.FocusedSlot());
        await Pad(JoyButton.DpadRight);
        ctx.Check("sheet: right in a row with one slot stays", main.Sheet.FocusedSlot() == "boots", main.Sheet.FocusedSlot());
        await Pad(JoyButton.DpadDown);
        ctx.Check("sheet: down goes to the nearest slot below", main.Sheet.FocusedSlot() == "offhand",
            main.Sheet.FocusedSlot());
        await Pad(JoyButton.DpadLeft);
        ctx.Check("sheet: left moves along the row", main.Sheet.FocusedSlot() == "weapon", main.Sheet.FocusedSlot());
        await Pad(JoyButton.DpadRight);
        await Pad(JoyButton.A);
        ctx.Check("sheet: A opens the shield's Context list", main.Sheet.VerbsOpen());
        await Pad(JoyButton.B);
        ctx.Check("sheet: B closes the list, the sheet stays", !main.Sheet.VerbsOpen() && main.Sheet.IsOpen());
        await Pad(JoyButton.A);
        int takeOff = main.Sheet.VerbLabels().IndexOf("Take off");
        for (int i = 0; i < takeOff; i++)
            await Pad(JoyButton.DpadDown);
        await Pad(JoyButton.A);
        ctx.Check("sheet: D-pad and A pick in the list", !main.Sheet.IsOpen(), main.Sheet.VerbLabels().ToString());
        await NextSnap();
        ctx.Check("sheet: the pad pick reached the Core",
            snap!.Invent.All(it => it.Slot != "offhand"), "shield still worn");

        await OpenSheet();
        await Pad(JoyButton.B);
        ctx.Check("sheet: B with no list closes the sheet", !main.Sheet.IsOpen());

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
