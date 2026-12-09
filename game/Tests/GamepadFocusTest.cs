using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Gamepad focus, end to end with the real Core: LB/RB step through map → hotbar → inventory →
/// minimap, the D-pad moves inside the focused area, A acts on what is focused, B goes back.
/// Hotbar Chords: a held trigger and a face button use a slot; trigger + D-pad turns the page.
/// </summary>
public static class GamepadFocusTest
{
    private const string Rt = "user://test_runtime_focus";
    private const string Store = "user://test_hotbar_focus.cfg";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        string otherStore = Hotbar.StoreDefault;
        Hotbar.StoreDefault = Store; // its own: harmless Commands, and a 13th gives Common a second page
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Store));
        var store = new HotbarStore(ProjectSettings.GlobalizePath(Store));
        store.SetCommon(2, "Look here"); // F3
        store.SetCommon(5, "Pick up"); // F6
        store.SetCommon(12, "Rest"); // page 2, F1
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
        string picked = "";
        main.Hotbar.chosen += e =>
        {
            hotbarPicks++;
            picked = e["label"].AsString();
        };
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
        var vitals = main.Vitals.ShownRect();
        ctx.Check("focus: the hotbar tip clears the HP and Pw bars",
            !main.Focus.ShownTipRect().Intersects(vitals), $"tip {main.Focus.ShownTipRect()} vitals {vitals}");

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
        var ring = (main.GetViewport().GuiGetFocusOwner() as Button)?.GetThemeStylebox("focus") as StyleBoxFlat;
        ctx.Check("focus: the focused verb has a gold frame",
            ring != null && ring.BorderWidthTop > 0 && ring.BorderColor == MinimapView.CursorColor,
            ring?.BorderColor.ToString() ?? "no flat focus box");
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
        ctx.Check("focus: A on the map shows the Tile's commands in the Here panel, Back the only button",
            main.Here.OtherOpen() && !main.Ring.IsOpen() && main.Here.OtherLabels().Contains("Search")
                && main.Here.ButtonTexts().Count == 1 && main.Here.ButtonTexts()[0].StartsWith("Back"),
            string.Join("|", main.Here.ButtonTexts()));
        ctx.Check("focus: the list's first line has the pad focus",
            main.GetViewport().GuiGetFocusOwner() is Button fb && fb.Text == main.Here.OtherLabels()[0].AsString());
        await Pad(JoyButton.B);
        ctx.Check("focus: B goes back to the Here panel's things and buttons",
            !main.Here.OtherOpen() && main.Here.ButtonTexts()[^1].StartsWith("Other…"));

        async Task Trigger(JoyAxis t, bool held)
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = t, AxisValue = held ? 1f : 0f });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
        }
        var hb = main.Hotbar;
        hb.SetTab("common");
        await ctx.WaitFrame();
        ctx.Check("chord: no badges with no trigger held", hb.Badge(0) == "" && hb.Badge(4) == "");
        await Trigger(JoyAxis.TriggerLeft, true);
        ctx.Check("chord: LT shows A B X Y on F1-F4",
            (hb.Badge(0), hb.Badge(3), hb.Badge(4)) == ("A", "Y", ""), $"{hb.Badge(0)} {hb.Badge(3)} {hb.Badge(4)}");
        picks = hotbarPicks;
        await Pad(JoyButton.X);
        ctx.Check("chord: LT+X uses F3", hotbarPicks == picks + 1 && picked == "Look here", picked);
        await Pad(JoyButton.A);
        ctx.Check("chord: LT+A uses F1, not the Command ring", picked == "Search" && !main.Ring.IsOpen(), picked);
        await NextSnap(2.0);
        var heroBefore = snap!.Hero;
        await Pad(JoyButton.DpadRight);
        ctx.Check("chord: LT+D-pad right turns to the next page", hb.Page() == 1, hb.Page().ToString());
        await NextSnap(1.0);
        ctx.Check("chord: a held trigger's D-pad does not walk", snap!.Hero == heroBefore, snap.Hero.ToString());
        await Pad(JoyButton.A);
        ctx.Check("chord: a chord uses the page shown", picked == "Rest", picked);
        await Pad(JoyButton.DpadLeft);
        ctx.Check("chord: LT+D-pad left turns back", hb.Page() == 0, hb.Page().ToString());
        await Trigger(JoyAxis.TriggerRight, true);
        ctx.Check("chord: LT+RT shows A on F9", hb.Badge(8) == "A" && hb.Badge(0) == "", hb.Badge(8));
        await Trigger(JoyAxis.TriggerLeft, false);
        ctx.Check("chord: RT shows Y on F8", hb.Badge(7) == "Y" && hb.Badge(8) == "", hb.Badge(7));
        await Pad(JoyButton.B);
        ctx.Check("chord: RT+B uses F6", picked == "Pick up", picked);
        await Trigger(JoyAxis.TriggerRight, false);
        ctx.Check("chord: badges go when the triggers are let go", hb.Badge(7) == "");

        await Pad(JoyButton.RightShoulder);
        for (int i = 0; i < 12; i++)
            await Pad(JoyButton.DpadRight);
        ctx.Check("focus: D-pad right past F12 turns to the next page's F1",
            hb.Page() == 1 && main.Focus.Model.Slot == 0, $"page {hb.Page()} slot {main.Focus.Model.Slot}");
        await Pad(JoyButton.DpadLeft);
        ctx.Check("focus: D-pad left past F1 turns back to F12",
            hb.Page() == 0 && main.Focus.Model.Slot == 11, $"page {hb.Page()} slot {main.Focus.Model.Slot}");
        await Pad(JoyButton.B);

        // A narrow screen: the minimap is a map button; the focus lands on it and A opens the full map.
        ctx.Root.Size = new Vector2I(1000, 620);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        await Pad(JoyButton.LeftShoulder);
        ctx.Check("focus: LB reaches the collapsed minimap", main.Focus.Area == HudArea.Minimap, main.Focus.Area.ToString());
        ctx.Check("focus: the frame is on the map button",
            main.Focus.ItemRect() == main.Minimap.MapButton.GetGlobalRect(), $"{main.Focus.ItemRect()}");
        ctx.Check("focus: no minimap cursor while collapsed", main.Minimap.View.Cursor == null);
        await Pad(JoyButton.A);
        ctx.Check("focus: A on the map button opens the full map", main.MapScreen.IsOpen());
        var at = snap!.Hero;
        ctx.Check("full map: the pad cursor starts on the Hero", main.MapScreen.PadCursor == at, $"{main.MapScreen.PadCursor} vs {at}");
        ctx.Check("full map: no tip before the cursor rests", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        await ctx.WaitSeconds(PadFocus.TipDelay + 0.2);
        string atName = TileCommands.Describe(snap!, at, NetHack3D.Bridge.NetHackBridgeClient.GlyphName);
        ctx.Check("full map: a resting cursor shows the tile's tip",
            atName != "" && main.MapScreen.ShownTip().StartsWith(atName), $"'{main.MapScreen.ShownTip()}' vs '{atName}'");
        ctx.Check("full map: the tip's hint line has no A: (A travels)", !main.MapScreen.ShownTip().Contains("A:"), main.MapScreen.ShownTip());
        await Pad(JoyButton.DpadLeft);
        ctx.Check("full map: moving the cursor hides the tip", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        ctx.Check("full map: the D-pad moves the cursor",
            main.MapScreen.PadCursor == new TilePos(at.X - 1, at.Y), $"{main.MapScreen.PadCursor}");
        await NextSnap(0.5);
        ctx.Check("full map: the D-pad does not walk", snap!.Hero == at, snap.Hero.ToString());
        await Pad(JoyButton.RightShoulder);
        ctx.Check("full map: RB does nothing while it is open", main.MapScreen.IsOpen() && main.Focus.Area == HudArea.Minimap,
            main.Focus.Area.ToString());
        await Pad(JoyButton.B);
        ctx.Check("full map: B closes it", !main.MapScreen.IsOpen());
        ctx.Check("full map: closing it hides the tip", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        await Pad(JoyButton.Back);
        ctx.Check("focus: Back opens the full map", main.MapScreen.IsOpen() && main.MapScreen.PadCursor == at,
            $"{main.MapScreen.PadCursor}");
        // A travels to a free neighbouring floor tile.
        TilePos? step = null;
        foreach (var (dx, dy, b) in new[] { (-1, 0, JoyButton.DpadLeft), (1, 0, JoyButton.DpadRight), (0, -1, JoyButton.DpadUp), (0, 1, JoyButton.DpadDown) })
        {
            int i = (at.Y + dy) * MapConstants.Cols + at.X + dx;
            if (snap.Terrain[i] == (byte)TerrainKind.Floor && snap.GClass[i] == (byte)GlyphClass.Terrain)
            {
                await Pad(b);
                step = new TilePos(at.X + dx, at.Y + dy);
                break;
            }
        }
        if (step is TilePos target)
        {
            await Pad(JoyButton.A);
            ctx.Check("full map: A closes it", !main.MapScreen.IsOpen());
            for (int i = 0; i < 10 && snap!.Hero != target; i++)
                if (!await NextSnap(1.0))
                    break;
            ctx.Check("full map: A travels to the cursor", snap!.Hero == target, $"{snap.Hero} vs {target}");
        }
        else
        {
            GD.Print("skipped full map: A travels (no free floor beside the Hero)");
            await Pad(JoyButton.Back);
        }
        ctx.Check("focus: Back closes the full map", !main.MapScreen.IsOpen());
        ctx.Root.Size = new Vector2I(1600, 900);

        main.QueueFree();
        await ctx.WaitFrame();
        Hotbar.StoreDefault = otherStore;
    }
}
