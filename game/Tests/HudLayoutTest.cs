using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using System.Collections.Generic;
using Array = Godot.Collections.Array;

namespace NetHack3D.Tests;

/// <summary>
/// The HUD on a Steam Deck-sized screen (1280×800) with a long pack: the inventory column and its
/// context list stop above the hotbar instead of running under it. On a wide screen the Here panel,
/// hotbar and column share one bottom line with PanelGap between them.
/// </summary>
public static class HudLayoutTest
{
    private const string Rt = "user://test_runtime_layout";
    private const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJ";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1280, 800);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Dictionary? raw = null;
        main.Bridge.SnapshotReceived += (s, d) => { if (s.Invent.Count > 0) raw = d; };
        ulong end = Time.GetTicksMsec() + 8000;
        while (raw == null && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        ctx.Check("layout: game starts with a pack", raw != null);
        if (raw == null)
        {
            main.QueueFree();
            return;
        }

        var inv = main.Inventory;
        if (inv.IsCollapsed())
            inv.Toggle();
        inv.Apply(new Dictionary { ["invent"] = LongPack(raw["invent"].AsGodotArray()) });
        await Settle(ctx);

        float barTop = main.Hotbar.GetGlobalRect().Position.Y;
        foreach (string t in Hotbar.TABS)
        {
            Rect2 tab = main.Hotbar.TabNode(t).GetGlobalRect();
            ctx.Check($"layout: the {t} tab is TAB_H tall, not grown past its neighbour", Mathf.Abs(tab.Size.Y - Hotbar.TAB_H) < 0.5f,
                $"tab {tab}");
        }
        Rect2 col = inv.ShownRect();
        ctx.Check("layout: on a Deck the column stops above the hotbar",
            col.End.Y <= barTop - 8 + 0.5f, $"column {col} hotbar top {barTop}");

        ctx.Root.Size = new Vector2I(1600, 900);
        await Settle(ctx);
        Rect2 wide = inv.ShownRect();
        Rect2 bar = main.Hotbar.GetGlobalRect();
        ctx.Check("layout: on a wide screen the hotbar and column share no columns", bar.End.X < wide.Position.X,
            $"column {wide} hotbar {bar}");
        ctx.Check("layout: on a wide screen the column ends on the hotbar's bottom line", Mathf.Abs(wide.End.Y - bar.End.Y) < 1,
            $"column {wide} hotbar {bar}");
        ctx.Check("layout: on a wide screen the hotbar sits PanelGap from the column",
            Mathf.Abs(wide.Position.X - bar.End.X - HudTheme.PanelGap) < 1, $"column {wide} hotbar {bar}");
        main.Here.Show();
        main.Here.SetRight(bar.Position.X - HudTheme.PanelGap);
        await Settle(ctx);
        Rect2 here = main.Here.GetGlobalRect();
        ctx.Check("layout: the Here panel ends PanelGap from the hotbar, on its bottom line",
            Mathf.Abs(bar.Position.X - here.End.X - HudTheme.PanelGap) < 1 && Mathf.Abs(here.End.Y - bar.End.Y) < 1,
            $"here {here} hotbar {bar}");
        ctx.Check("layout: docked beside the Hotbar, the Here panel leaves the vitals showing",
            main.Here.Visible && main.Vitals.Visible);
        main.Here.Hide();

        ctx.Root.Size = new Vector2I(1280, 800);
        await Settle(ctx);
        col = inv.ShownRect();
        ctx.Check("layout: back on a Deck the column stops above the hotbar again",
            col.End.Y <= barTop - 8 + 0.5f, $"column {col} hotbar top {barTop}");

        string last = Letters[^1].ToString();
        inv.OpenVerbs(last);
        await Settle(ctx);
        Rect2 tile = inv.Tile(last)!.GetGlobalRect();
        ctx.Check("layout: opening the last tile's verbs scrolls it into view",
            col.Encloses(tile), $"tile {tile} column {col}");
        Rect2 list = inv.VerbsRect();
        ctx.Check("layout: its context list ends above the hotbar", inv.VerbsOpen() && list.End.Y <= barTop - 8 + 0.5f,
            $"list {list} hotbar top {barTop}");
        inv.CloseVerbs();

        // The mouse's hover tip sits beside what it describes, never on it, and over the Hotbar clears the bars.
        var slot = main.Hotbar.SlotNode(1);
        Vector2 at = slot.GetGlobalRect().GetCenter();
        ctx.Root.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await ctx.WaitSeconds(HoverTip.Delay + 0.3);
        Rect2 tipR = main.HoverTip.ShownRect();
        Rect2 bars = main.Vitals.ShownRect();
        ctx.Check("layout: a hovered Hotbar slot shows its tip", main.HoverTip.Shown() == slot.TooltipText,
            $"'{main.HoverTip.Shown()}' vs '{slot.TooltipText}'");
        ctx.Check("layout: the hover tip covers neither its slot nor the HP/Pw bars",
            !tipR.Intersects(slot.GetGlobalRect()) && !tipR.Intersects(bars) && tipR.End.Y <= bars.Position.Y,
            $"tip {tipR} slot {slot.GetGlobalRect()} bars {bars}");
        ctx.Root.PushInput(new InputEventMouseMotion { Position = Vector2.Zero, GlobalPosition = Vector2.Zero });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("layout: moving off hides the hover tip", main.HoverTip.Shown() == "", main.HoverTip.Shown());

        // A status icon above the HP bar tells what it is on hover.
        main.Vitals.Apply(new Godot.Collections.Dictionary
        {
            ["status"] = new Godot.Collections.Dictionary { ["hp"] = "16", ["hpmax"] = "16", ["hunger"] = "Hungry" },
        });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        var icon = main.Vitals.IconTile(0);
        ctx.Check("layout: Hungry shows a status icon", icon != null && icon.IsVisibleInTree());
        if (icon != null)
        {
            at = icon.GetGlobalRect().GetCenter();
            ctx.Root.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            await ctx.WaitSeconds(HoverTip.Delay + 0.3);
            Rect2 hp = main.Vitals.GetGlobalRect();
            ctx.Check("layout: the status icon stands in the bars' row, before the HP bar",
                icon.GetGlobalRect().End.X < hp.Position.X && icon.GetGlobalRect().Position.Y >= hp.Position.Y
                    && main.Vitals.ShownRect().Encloses(icon.GetGlobalRect()),
                $"icon {icon.GetGlobalRect()} vitals {hp} shown {main.Vitals.ShownRect()}");
            ctx.Check("layout: a hovered status icon shows its tip", main.HoverTip.Shown().Contains("Hungry"),
                $"'{main.HoverTip.Shown()}' hovered {main.GetViewport().GuiGetHoveredControl()?.GetPath()} icon {icon.GetGlobalRect()}");
            ctx.Root.PushInput(new InputEventMouseMotion { Position = Vector2.Zero, GlobalPosition = Vector2.Zero });
            await ctx.WaitFrame();
        }

        main.Hotbar.OpenEdit(2);
        await Settle(ctx);
        Rect2 edit = main.Hotbar.EditRect();
        ctx.Check("layout: the Hotbar edit list opens above the HP/Pw bars",
            edit.HasArea() && edit.End.Y <= bars.Position.Y, $"edit {edit} bars {bars}");
        main.Hotbar.CloseEdit();

        await NarrowHere(ctx, main);

        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>
    /// 1024 wide, no room beside the Hotbar: the Here panel is a strip as wide as the Hotbar, over its columns,
    /// PanelGap above the Hotbar over the vitals; one thing in the title's line, several under it.
    /// </summary>
    private static async Task NarrowHere(TestContext ctx, Main main)
    {
        if (!main.Inventory.IsCollapsed())
            main.Inventory.Toggle();
        ctx.Root.Size = new Vector2I(1024, 768);
        await Settle(ctx);
        var scroll = new NetHack3D.Core.InventoryItem("", "?", 0, "?", 0, 1, "", "", "a scroll labeled HAPAX LEGOMENON");
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll }, HereTotal = 1 });
        await Settle(ctx);
        Rect2 bar = main.Hotbar.GetGlobalRect();
        Rect2 here = main.Here.GetGlobalRect();
        float barTop = ctx.Root.Size.Y - Hotbar.BELOW - Hotbar.HEIGHT; // the strip covers the vitals: it ends PanelGap above the Hotbar
        ctx.Check("layout: at 1024 the Here panel is a strip over the Hotbar's columns",
            main.Here.IsStrip() && Mathf.Abs(here.Position.X - bar.Position.X) < 1 && Mathf.Abs(here.Size.X - bar.Size.X) < 1,
            $"here {here} hotbar {bar}");
        ctx.Check("layout: the strip ends PanelGap above the Hotbar, over the vitals",
            Mathf.Abs(barTop - here.End.Y - HudTheme.PanelGap) < 1, $"here {here} hotbar top {barTop}");
        ctx.Check("layout: the vitals hide under the strip", !main.Vitals.Visible);
        float oneLine = here.Size.Y;
        ctx.Check("layout: with one thing the strip is one line, lower than the Hotbar", oneLine < Hotbar.HEIGHT,
            $"height {oneLine}");
        await Shot(ctx, "here_strip_one");

        var dagger = scroll with { Name = "2 uncursed daggers" };
        var coins = scroll with { Name = "14 gold pieces" };
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll, dagger, coins }, HereTotal = 3 });
        await Settle(ctx);
        here = main.Here.GetGlobalRect();
        ctx.Check("layout: several things grow the strip upward, its bottom staying put",
            here.Size.Y > oneLine && Mathf.Abs(barTop - here.End.Y - HudTheme.PanelGap) < 1, $"here {here}");
        await Shot(ctx, "here_strip_three");

        // The Hero's own Tile has up to 7 commands: in columns, the strip stays below the screen's middle (the Hero).
        var cmds = new List<Dictionary>();
        foreach (string l in new[] { "Go up", "Pick up", "Search", "Look here", "Inventory", "Pray", "More…" })
            cmds.Add(new Dictionary { ["label"] = l });
        main.Here.OpenOther(cmds, false);
        await Settle(ctx);
        here = main.Here.GetGlobalRect();
        ctx.Check("layout: Other… in the strip leaves Back the only button",
            main.Here.ButtonTexts().Count == 1 && main.Here.ButtonTexts()[0].StartsWith("Back"),
            string.Join("|", main.Here.ButtonTexts()));
        ctx.Check("layout: seven Other… Rows keep the strip below the screen's middle",
            here.Position.Y > ctx.Root.Size.Y / 2.0f, $"here {here}");
        await Shot(ctx, "here_strip_other");

        main.Inventory.Toggle();
        await Settle(ctx);
        here = main.Here.GetGlobalRect();
        Rect2 col = main.Inventory.ShownRect();
        ctx.Check("layout: with the pack open the strip ends PanelGap short of it",
            !main.Inventory.IsCollapsed() && Mathf.Abs(col.Position.X - here.End.X - HudTheme.PanelGap) < 1.5f,
            $"here {here} column {col}");
        await Shot(ctx, "here_strip_pack");
        main.Inventory.Toggle();
        main.Here.CloseOther();
        main.Here.Hide();
        ctx.Check("layout: without the strip the vitals show again", main.Vitals.Visible);
        ctx.Check("layout: the Hotbar draws over the Here panel (its Change to… grid)",
            main.Hotbar.GetIndex() > main.Here.GetIndex());
    }

    /// <summary>With HUD_SHOTS set to a folder (and a window, not --headless), saves the screen there.</summary>
    private static async Task Shot(TestContext ctx, string name)
    {
        string dir = OS.GetEnvironment("HUD_SHOTS");
        if (dir == "")
            return;
        await ctx.WaitSeconds(0.3);
        ctx.Root.GetTexture().GetImage().SavePng($"{dir}/{name}.png");
    }

    /// <summary>36 copies of the start pack's items under distinct letters: more than a Deck's height of tiles.</summary>
    private static Array LongPack(Array src)
    {
        var big = new Array();
        for (int i = 0; i < Letters.Length; i++)
        {
            var e = src[i % src.Count].AsGodotDictionary().Duplicate();
            e["letter"] = Letters[i].ToString();
            if (i >= src.Count)
                e.Remove("worn");
            big.Add(e);
        }
        return big;
    }

    private static async Task Settle(TestContext ctx)
    {
        for (int i = 0; i < 4; i++)
            await ctx.WaitFrame();
    }
}
