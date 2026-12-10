using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using System.Collections.Generic;
using Array = Godot.Collections.Array;

namespace NetHack3D.Tests;

/// <summary>
/// The HUD on a Steam Deck-sized screen (1280×800) and a wide one: the ★ button at the bottom centre under
/// the vitals, the Here panel PanelGap left of the vitals on the bottom line, the Hub button under the
/// minimap; a long pack scrolls in the Items view. (The bottom row is interim until issue 04.)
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

        await Settle(ctx);
        ctx.Root.Size = new Vector2I(1600, 900);
        await Settle(ctx);
        Rect2 star = main.FavButton.GetGlobalRect();
        Rect2 vit = main.Vitals.GetGlobalRect();
        ctx.Check("layout: the ★ button sits at the bottom centre, under the vitals",
            Mathf.Abs(star.GetCenter().X - ctx.Root.Size.X / 2.0f) < 1 && Mathf.Abs(star.End.Y - (ctx.Root.Size.Y - HudTheme.Edge)) < 1
                && star.Position.Y > vit.End.Y, $"star {star} vitals {vit}");
        var scroll = new NetHack3D.Core.InventoryItem("", "?", 0, "?", 0, 1, "", "", "a scroll labeled HAPAX LEGOMENON");
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll }, HereTotal = 1 });
        await Settle(ctx);
        Rect2 here = main.Here.GetGlobalRect();
        ctx.Check("layout: the Here panel ends PanelGap left of the vitals, on the bottom line",
            !main.Here.IsStrip() && Mathf.Abs(vit.Position.X - here.End.X - HudTheme.PanelGap) < 1
                && Mathf.Abs(here.End.Y - (ctx.Root.Size.Y - HudTheme.Edge)) < 1,
            $"here {here} vitals {vit}");
        ctx.Check("layout: docked, the Here panel leaves the vitals showing", main.Here.Visible && main.Vitals.Visible);
        main.Here.Hide();
        Rect2 hubB = main.HubButton.GetGlobalRect();
        Rect2 mini = main.Minimap.GetGlobalRect();
        ctx.Check("layout: the Hub button sits under the minimap at the right edge",
            Mathf.Abs(hubB.End.X - (ctx.Root.Size.X - HudTheme.Edge)) < 1 && Mathf.Abs(hubB.Position.Y - mini.End.Y - Minimap.GAP_BELOW) < 1,
            $"hub {hubB} minimap {mini}");

        // A long pack in the Items view: the last row scrolls into view, the view fits the Deck's screen.
        ctx.Root.Size = new Vector2I(1280, 800);
        await Settle(ctx);
        var pack = new List<NetHack3D.Core.InventoryItem>();
        var invent = LongPack(raw["invent"].AsGodotArray());
        foreach (var v in invent)
            pack.Add(ItemText.ToInventoryItem(v.AsGodotDictionary()));
        main.Items.Apply(pack);
        main.OpenView(NetHack3D.Core.HubTab.Items);
        await Settle(ctx);
        string last = Letters[^1].ToString();
        main.Items.SelectLetter(last);
        await Settle(ctx);
        Rect2 row = main.Items.Row(last)!.GetGlobalRect();
        ctx.Check("layout: selecting the last row scrolls it into view, above the screen's bottom",
            row.End.Y <= ctx.Root.Size.Y - HudTheme.Edge && row.Position.Y >= ViewTabs.ViewRect(ctx.Root.Size).Position.Y,
            $"row {row}");
        main.CloseViews();
        await Settle(ctx);

        // The mouse's hover tip sits beside what it describes, never on it, and under the vitals clears the bars.
        var fav = main.FavButton;
        Vector2 at = fav.GetGlobalRect().GetCenter();
        ctx.Root.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await ctx.WaitSeconds(HoverTip.Delay + 0.3);
        Rect2 tipR = main.HoverTip.ShownRect();
        Rect2 bars = main.Vitals.ShownRect();
        ctx.Check("layout: a hovered ★ button shows its tip", main.HoverTip.Shown() == fav.TooltipText,
            $"'{main.HoverTip.Shown()}' vs '{fav.TooltipText}'");
        ctx.Check("layout: the hover tip covers neither its button nor the HP/Pw bars",
            !tipR.Intersects(fav.GetGlobalRect()) && !tipR.Intersects(bars),
            $"tip {tipR} button {fav.GetGlobalRect()} bars {bars}");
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

        await NarrowHere(ctx, main);

        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>
    /// 1024 wide, no room beside the vitals: the Here panel is a strip as wide as the vitals, over them,
    /// PanelGap above the bottom row; one thing in the title's line, several under it.
    /// </summary>
    private static async Task NarrowHere(TestContext ctx, Main main)
    {
        ctx.Root.Size = new Vector2I(1024, 768);
        await Settle(ctx);
        var scroll = new NetHack3D.Core.InventoryItem("", "?", 0, "?", 0, 1, "", "", "a scroll labeled HAPAX LEGOMENON");
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll }, HereTotal = 1 });
        await Settle(ctx);
        float left = (ctx.Root.Size.X - Vitals.WIDTH) / 2.0f;
        Rect2 here = main.Here.GetGlobalRect();
        float barTop = ctx.Root.Size.Y - HudTheme.Edge - HudTheme.BottomRow; // the strip covers the vitals: it ends PanelGap above the bottom row
        ctx.Check("layout: at 1024 the Here panel is a strip over the vitals' columns",
            main.Here.IsStrip() && Mathf.Abs(here.Position.X - left) < 1 && Mathf.Abs(here.Size.X - Vitals.WIDTH) < 1,
            $"here {here} left {left}");
        ctx.Check("layout: the strip ends PanelGap above the bottom row, over the vitals",
            Mathf.Abs(barTop - here.End.Y - HudTheme.PanelGap) < 1, $"here {here} row top {barTop}");
        ctx.Check("layout: the vitals hide under the strip", !main.Vitals.Visible);
        float oneLine = here.Size.Y;
        ctx.Check("layout: with one thing the strip is one line, lower than the bottom row", oneLine < HudTheme.BottomRow,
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

        main.Here.CloseOther();
        main.Here.Hide();
        ctx.Check("layout: without the strip the vitals show again", main.Vitals.Visible);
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
