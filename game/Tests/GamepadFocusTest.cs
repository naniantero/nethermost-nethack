using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Gamepad focus, end to end with the real Core: LB/RB step through map → hotbar → inventory →
/// minimap, the D-pad moves inside the focused area, A acts on what is focused, B goes back.
/// </summary>
public static class GamepadFocusTest
{
    private const string Rt = "user://test_runtime_focus";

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
        int hotbarPicks = 0;
        main.Hotbar.chosen += _ => hotbarPicks++;
        int itemVerbs = 0;
        main.Inventory.chosen += _ => itemVerbs++;

        async Task<bool> NextSnap(double timeout = 5.0)
        {
            int before = count;
            ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
            while ((count == before || (snap != null && snap.Step) || main.IsStepping()) && Time.GetTicksMsec() < end)
                await ctx.WaitFrame();
            await ctx.WaitFrame();
            return count != before && snap != null && !snap.Step;
        }

        async Task Pad(JoyButton b)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
        }

        ctx.Check("focus: Core starts", await NextSnap());
        await ctx.WaitSeconds(0.3);
        ctx.Check("focus: starts on the map", main.Focus.Area == HudArea.Map);
        ctx.Check("focus: no frame on the map", !main.Focus.FrameShown());

        var start = snap!.Hero;
        await Pad(JoyButton.RightShoulder);
        ctx.Check("focus: RB steps to the hotbar", main.Focus.Area == HudArea.Hotbar, main.Focus.Area.ToString());
        ctx.Check("focus: the frame is on a hotbar slot",
            main.Focus.FrameShown() && main.Hotbar.SlotNode(0).GetGlobalRect().Encloses(main.Focus.ItemRect()),
            main.Focus.ItemRect().ToString());
        ctx.Check("focus: no tip before the focus rests", main.Focus.ShownTip() == "", main.Focus.ShownTip());
        await ctx.WaitSeconds(PadFocus.TipDelay + 0.2);
        string slotTip = main.Hotbar.SlotNode(0).TooltipText;
        ctx.Check("focus: a resting focus shows the hotbar slot's tip",
            slotTip != "" && main.Focus.ShownTip() == slotTip, $"'{main.Focus.ShownTip()}' vs '{slotTip}'");

        await Pad(JoyButton.DpadRight);
        ctx.Check("focus: moving the focus hides the tip", main.Focus.ShownTip() == "", main.Focus.ShownTip());
        ctx.Check("focus: the D-pad moves along the hotbar", main.Focus.Model.Slot == 1, main.Focus.Model.Slot.ToString());
        await ctx.WaitSeconds(0.4);
        ctx.Check("focus: the D-pad on the hotbar does not walk", snap!.Hero == start, snap.Hero.ToString());
        await Pad(JoyButton.DpadDown);
        ctx.Check("focus: D-pad down shows the next hotbar tab", main.Hotbar.Tab() == "items", main.Hotbar.Tab());
        await Pad(JoyButton.DpadUp);
        await Pad(JoyButton.DpadLeft);
        int picks = hotbarPicks;
        await Pad(JoyButton.A);
        ctx.Check("focus: A uses the focused slot", hotbarPicks == picks + 1, $"{hotbarPicks}");
        await NextSnap();
        await Pad(JoyButton.Y);
        ctx.Check("focus: Y opens the slot's edit list", main.Hotbar.EditOpen());
        await Pad(JoyButton.B);
        ctx.Check("focus: B closes the edit list and keeps the focus",
            !main.Hotbar.EditOpen() && main.Focus.Area == HudArea.Hotbar);

        await Pad(JoyButton.RightShoulder);
        ctx.Check("focus: RB steps on to the inventory", main.Focus.Area == HudArea.Inventory, main.Focus.Area.ToString());
        string first = main.Inventory.Groups()[0].AsGodotArray()[1].AsGodotArray()[0].AsString();
        ctx.Check("focus: the frame is on the first item",
            main.Inventory.Tile(first)!.GetGlobalRect().Encloses(main.Focus.ItemRect()), main.Focus.ItemRect().ToString());
        await Pad(JoyButton.DpadRight);
        string second = main.Inventory.Groups()[0].AsGodotArray()[1].AsGodotArray()[1].AsString();
        ctx.Check("focus: the D-pad moves to the next item",
            main.Inventory.Tile(second)!.GetGlobalRect().Encloses(main.Focus.ItemRect()), main.Focus.ItemRect().ToString());
        await ctx.WaitSeconds(PadFocus.TipDelay + 0.2);
        string fullName = System.Linq.Enumerable.First(snap!.Invent, i => i.Letter == second).Name;
        ctx.Check("focus: a resting focus shows the item's tip with its full name",
            main.Focus.ShownTip().StartsWith(fullName + "\n"), $"'{main.Focus.ShownTip()}' vs '{fullName}'");
        await Pad(JoyButton.A);
        ctx.Check("focus: A opens the item's context list", main.Inventory.VerbsOpen());
        int verbs = itemVerbs;
        await Pad(JoyButton.A);
        ctx.Check("focus: A in the context list picks its first verb", itemVerbs == verbs + 1 && !main.Inventory.VerbsOpen(),
            $"{itemVerbs - verbs}");
        await NextSnap();
        await Pad(JoyButton.A);
        await Pad(JoyButton.DpadDown);
        string focused = (main.GetViewport().GuiGetFocusOwner() as Button)?.Text ?? "";
        ctx.Check("focus: the D-pad moves down the context list",
            main.Inventory.VerbLabels().Count > 1 && focused == main.Inventory.VerbLabels()[1].AsString(), focused);
        await Pad(JoyButton.B);
        ctx.Check("focus: B closes the list and keeps the focus",
            !main.Inventory.VerbsOpen() && main.Focus.Area == HudArea.Inventory);

        await Pad(JoyButton.RightShoulder);
        ctx.Check("focus: RB steps on to the minimap", main.Focus.Area == HudArea.Minimap, main.Focus.Area.ToString());
        var hero = snap!.Hero;
        ctx.Check("focus: the minimap cursor starts on the Hero", main.Minimap.View.Cursor == hero,
            main.Minimap.View.Cursor.ToString());
        await ctx.WaitSeconds(PadFocus.TipDelay + 0.2);
        string heroName = TileCommands.Describe(snap!, hero, NetHack3D.Bridge.NetHackBridgeClient.GlyphName);
        ctx.Check("focus: a resting minimap cursor shows the map's Tile Tip text",
            heroName != "" && main.Focus.ShownTip().StartsWith(heroName), $"'{main.Focus.ShownTip()}' vs '{heroName}'");
        await Pad(JoyButton.DpadLeft);
        ctx.Check("focus: the D-pad moves the minimap cursor",
            main.Minimap.View.Cursor == new TilePos(hero.X - 1, hero.Y), main.Minimap.View.Cursor.ToString());

        await Pad(JoyButton.RightShoulder);
        ctx.Check("focus: RB wraps round to the map", main.Focus.Area == HudArea.Map, main.Focus.Area.ToString());
        ctx.Check("focus: the minimap cursor goes with the focus", main.Minimap.View.Cursor == null);
        await Pad(JoyButton.LeftShoulder);
        ctx.Check("focus: LB steps back to the minimap", main.Focus.Area == HudArea.Minimap, main.Focus.Area.ToString());
        await Pad(JoyButton.B);
        ctx.Check("focus: B goes back to the map", main.Focus.Area == HudArea.Map && !main.Focus.FrameShown());
        await ctx.WaitSeconds(PadFocus.TipDelay + 0.2);
        ctx.Check("focus: no tip on the map", main.Focus.ShownTip() == "", main.Focus.ShownTip());

        await Pad(JoyButton.A);
        ctx.Check("focus: A on the map opens the Command ring", main.Ring.IsOpen());
        await Pad(JoyButton.B);

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
