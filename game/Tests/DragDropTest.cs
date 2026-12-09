using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Drag and drop on the HUD, by real mouse events: an inventory tile onto a hotbar slot pins it,
/// a slot onto another slot moves (or swaps) it, a slot dropped off the bar unpins it, the bar's
/// frame cancels. A drag never sends the Core keys; a click still uses the slot, on release.
/// Then by finger: touch events through Input, which emulates the mouse as on a device.
/// </summary>
public static class DragDropTest
{
    private const string Rt = "user://test_runtime_dnd";
    private const string Store = "user://test_hotbar_dnd.cfg";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        string otherStore = Hotbar.StoreDefault;
        Hotbar.StoreDefault = Store; // its own: the pins and Common edits here stay out of other suites
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Store));
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Snapshot? snap = null;
        main.Bridge.SnapshotReceived += (s, _) => snap = s;
        ulong end = Time.GetTicksMsec() + 8000;
        while ((snap == null || snap.Invent.Count == 0) && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        ctx.Check("dnd: game starts with a pack", snap != null && snap.Invent.Count > 0);
        if (snap == null || snap.Invent.Count == 0)
        {
            main.QueueFree();
            Hotbar.StoreDefault = otherStore;
            return;
        }
        await ctx.WaitSeconds(0.3);

        var hb = main.Hotbar;
        var inv = main.Inventory;
        int chosen = 0;
        hb.chosen += _ => chosen++;
        inv.chosen += _ => chosen++;

        string Pin(int i)
        {
            var e = hb.Slots()[i].AsGodotDictionary();
            if (!e.TryGetValue("pinned", out var p) || !p.AsBool())
                return "";
            if (e.TryGetValue("item", out var it))
                return it.AsGodotDictionary()["letter"].AsString();
            return e["label"].AsString();
        }

        string Label(int i)
        {
            var e = hb.Slots()[i].AsGodotDictionary();
            return e.Count == 0 ? "" : e["label"].AsString();
        }

        Vector2 Mid(Control c) => c.GetGlobalRect().GetCenter();
        Vector2 offBar = new(800, 300);

        // A weapon (never auto-filled) dragged from the inventory onto slot 4, while Common shows.
        string weapon = snap.Invent.First(it => it.ItemClass == ")").Letter;
        hb.SetTab("common");
        await Drag(ctx, Mid(inv.Tile(weapon)!), Mid(hb.SlotNode(3)));
        ctx.Check("dnd: inventory tile onto a slot switches to Items", hb.Tab() == "items", hb.Tab());
        ctx.Check("dnd: inventory tile onto a slot pins it there", Pin(3) == weapon, Pin(3));
        ctx.Check("dnd: dragging opened no context list", !inv.VerbsOpen());

        await Drag(ctx, Mid(hb.SlotNode(3)), Mid(hb.SlotNode(6)));
        ctx.Check("dnd: slot onto a free slot moves the pin", Pin(6) == weapon && Pin(3) == "", $"3={Pin(3)} 6={Pin(6)}");

        string other = snap.Invent.First(it => it.Letter != weapon).Letter;
        await Drag(ctx, Mid(inv.Tile(other)!), Mid(hb.SlotNode(1)));
        await Drag(ctx, Mid(hb.SlotNode(6)), Mid(hb.SlotNode(1)));
        ctx.Check("dnd: slot onto a pinned slot swaps them", Pin(1) == weapon && Pin(6) == other, $"1={Pin(1)} 6={Pin(6)}");

        Rect2 frame = hb.GetGlobalRect();
        await Drag(ctx, Mid(hb.SlotNode(1)), new Vector2(frame.End.X - 6, frame.Position.Y + 6));
        ctx.Check("dnd: dropped on the bar's frame cancels", Pin(1) == weapon, Pin(1));

        await Drag(ctx, Mid(hb.SlotNode(1)), offBar);
        ctx.Check("dnd: slot dropped off the bar unpins it", !Enumerable.Range(0, HotbarSlots.Slots).Any(i => Pin(i) == weapon), Pin(1));

        hb.SetTab("common");
        await ctx.WaitFrame();
        string a = Label(0), c = Label(2);
        await Drag(ctx, Mid(hb.SlotNode(0)), Mid(hb.SlotNode(2)));
        ctx.Check("dnd: Common slot onto another swaps the Commands", Label(0) == c && Label(2) == a, $"0={Label(0)} 2={Label(2)}");

        await Drag(ctx, Mid(hb.SlotNode(0)), offBar);
        ctx.Check("dnd: Common slot dropped off the bar empties it", Label(0) == "", Label(0));
        ctx.Check("dnd: no drag sent the Core keys", chosen == 0, chosen.ToString());

        Vector2 at = Mid(hb.SlotNode(2));
        ctx.Root.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left });
        await ctx.WaitFrame();
        ctx.Check("dnd: a slot does nothing on press", chosen == 0, chosen.ToString());
        ctx.Root.PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false });
        await ctx.WaitFrame();
        ctx.Check("dnd: a click uses the slot on release", chosen == 1, chosen.ToString());

        // The same by finger: real touch events through Input, which makes the mouse events from them.
        await ctx.WaitSeconds(0.5); // the click's turn rebuilds the pack: no tile is freed under the finger
        chosen = 0;
        await TouchDrag(ctx, Mid(inv.Tile(weapon)!), Mid(hb.SlotNode(4)));
        ctx.Check("dnd touch: inventory tile onto a slot pins it", hb.Tab() == "items" && Pin(4) == weapon, $"{hb.Tab()} 4={Pin(4)}");
        ctx.Check("dnd touch: dragging opened no context list", !inv.VerbsOpen());
        await TouchDrag(ctx, Mid(hb.SlotNode(4)), Mid(hb.SlotNode(7)));
        ctx.Check("dnd touch: slot onto a free slot moves the pin", Pin(7) == weapon && Pin(4) == "", $"4={Pin(4)} 7={Pin(7)}");
        await TouchDrag(ctx, Mid(hb.SlotNode(7)), offBar);
        ctx.Check("dnd touch: slot dropped off the bar unpins it", !Enumerable.Range(0, HotbarSlots.Slots).Any(i => Pin(i) == weapon), Pin(7));
        ctx.Check("dnd touch: no drag sent the Core keys", chosen == 0, chosen.ToString());
        ctx.Check("dnd touch: no edit list opened", !hb.EditOpen());

        // A finger that rests first: the long press opens the edit list, the drag then closes it.
        await TouchDrag(ctx, Mid(inv.Tile(weapon)!), Mid(hb.SlotNode(4)));
        await TouchDrag(ctx, Mid(hb.SlotNode(4)), Mid(hb.SlotNode(5)), hold: Hotbar.LONG_PRESS + 0.2);
        ctx.Check("dnd touch: held, then dragged, still moves the pin", Pin(5) == weapon && Pin(4) == "", $"4={Pin(4)} 5={Pin(5)}");
        ctx.Check("dnd touch: the drag closed the long press's list", !hb.EditOpen());
        ctx.Check("dnd touch: holding sent no Core keys", chosen == 0, chosen.ToString());

        at = Mid(hb.SlotNode(2));
        hb.SetTab("common");
        await ctx.WaitFrame();
        Touch(at, true);
        await ctx.WaitFrame();
        Touch(at, false);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("dnd touch: a tap uses the slot once", chosen == 1, chosen.ToString());

        main.QueueFree();
        await ctx.WaitFrame();
        Hotbar.StoreDefault = otherStore;
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Store));
    }

    private static void Touch(Vector2 at, bool pressed)
    {
        Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = at, Pressed = pressed });
        Input.FlushBufferedEvents();
    }

    /// <summary>A finger down at `from` (resting `hold` seconds), along to `to`, up: Input makes the mouse events, as on a device.</summary>
    private static async Task TouchDrag(TestContext ctx, Vector2 from, Vector2 to, double hold = 0)
    {
        Touch(from, true);
        await ctx.WaitFrame();
        if (hold > 0)
            await ctx.WaitSeconds(hold);
        Vector2 prev = from;
        for (int s = 1; s <= 6; s++)
        {
            Vector2 p = from.Lerp(to, s / 6.0f);
            Input.ParseInputEvent(new InputEventScreenDrag { Index = 0, Position = p, Relative = p - prev });
            Input.FlushBufferedEvents();
            prev = p;
            await ctx.WaitFrame();
        }
        Touch(to, false);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
    }

    /// <summary>Press at `from`, move past the drag threshold, move to `to`, release.</summary>
    private static async Task Drag(TestContext ctx, Vector2 from, Vector2 to)
    {
        void Move(Vector2 p, Vector2 rel) => ctx.Root.PushInput(new InputEventMouseMotion
        {
            Position = p, GlobalPosition = p, Relative = rel, ButtonMask = MouseButtonMask.Left,
        });

        ctx.Root.PushInput(new InputEventMouseButton { Position = from, GlobalPosition = from, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left });
        await ctx.WaitFrame();
        Vector2 prev = from;
        for (int s = 1; s <= 6; s++)
        {
            Vector2 p = from.Lerp(to, s / 6.0f);
            Move(p, p - prev);
            prev = p;
            await ctx.WaitFrame();
        }
        ctx.Root.PushInput(new InputEventMouseButton { Position = to, GlobalPosition = to, ButtonIndex = MouseButton.Left, Pressed = false });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
    }
}
