using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using System.Collections.Generic;
using Array = Godot.Collections.Array;

namespace NetHack3D.Tests;

/// <summary>
/// The HUD on a Steam Deck-sized screen (1280×800), a small one and a wide one: the corners (≡ and ★ top left,
/// Hub and the messages top right, the minimap or its Map button bottom left); one bottom-centre layout at every
/// width (the Here panel on the bottom line, the vitals PanelGap above it, always shown); a long pack scrolls in the Items view.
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

        foreach (var size in new[] { new Vector2I(1024, 640), new Vector2I(1280, 800), new Vector2I(1600, 900) })
            await Bottom(ctx, main, size);
        ctx.Root.Size = new Vector2I(1600, 900);
        await Settle(ctx);
        main.Here.Hide();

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
        ctx.Check("layout: a hovered ★ button shows its tip", main.HoverTip.Shown() == fav.TooltipText,
            $"'{main.HoverTip.Shown()}' vs '{fav.TooltipText}'");
        ctx.Check("layout: the ★ button's hover tip sits beside it, right of the button",
            !tipR.Intersects(fav.GetGlobalRect()) && tipR.Position.X >= fav.GetGlobalRect().End.X,
            $"tip {tipR} button {fav.GetGlobalRect()}");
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

        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>
    /// The corners, and one bottom-centre layout at every width: with nothing here the vitals sit on the bottom
    /// line; with things here the Here panel is centred on the bottom line, as wide as the vitals, the vitals
    /// PanelGap above it, the minimap PanelGap clear of it. Up to seven Other… Rows go in
    /// columns, so the panel and the vitals stay below the screen's middle (the Hero).
    /// </summary>
    private static async Task Bottom(TestContext ctx, Main main, Vector2I size)
    {
        ctx.Root.Size = size;
        string at = $"{size.X}x{size.Y}";
        float bottom = size.Y - HudTheme.Edge;
        main.Here.Hide();
        await Settle(ctx);
        Rect2 vit = main.Vitals.GetGlobalRect();
        Rect2 star = main.FavButton.GetGlobalRect();
        float least = HudTheme.Edge + Mathf.Max(HudTheme.BottomRow, main.Minimap.IsCollapsed() ? 0 : main.Minimap.MapPanel.Size.Y) + HudTheme.PanelGap;
        ctx.Check($"layout {at}: nothing here, the vitals stay centred over a least-height Here panel (or the minimap, if taller)",
            main.Vitals.Visible && Mathf.Abs(vit.GetCenter().X - size.X / 2.0f) < 1 && Mathf.Abs(vit.End.Y - (size.Y - least)) < 1, $"vitals {vit}");
        ctx.Check($"layout {at}: the status icons' room clears the minimap",
            main.Minimap.IsCollapsed() || vit.End.Y <= main.Minimap.GetGlobalRect().Position.Y - HudTheme.PanelGap + 1, $"vitals {vit} minimap {main.Minimap.GetGlobalRect()}");
        Rect2 menu = main.MenuButton.GetGlobalRect();
        ctx.Check($"layout {at}: the ★ button sits SpaceM under the Menu button, the same size",
            Mathf.Abs(star.Position.X - menu.Position.X) < 1 && Mathf.Abs(star.Position.Y - menu.End.Y - HudTheme.SpaceM) < 1
                && star.Size.IsEqualApprox(menu.Size), $"star {star} menu {menu}");
        Rect2 hub = main.HubButton.GetGlobalRect();
        ctx.Check($"layout {at}: the Hub button sits in the top-right corner",
            Mathf.Abs(hub.End.X - (size.X - HudTheme.Edge)) < 1 && Mathf.Abs(hub.Position.Y - HudTheme.Edge) < 1, $"hub {hub}");
        Rect2 log = main.Messages.LinesRect();
        ctx.Check($"layout {at}: the messages are right-aligned under the Hub button",
            Mathf.Abs(log.End.X - (size.X - HudTheme.Edge)) < 1 && Mathf.Abs(log.Position.Y - hub.End.Y - HudTheme.SpaceL) < 1, $"log {log} hub {hub}");
        bool narrow = size.X < Minimap.NARROW;
        Control mapThing = narrow ? main.Minimap.MapButton : main.Minimap.MapPanel;
        Rect2 map = mapThing.GetGlobalRect();
        ctx.Check($"layout {at}: bottom left, the {(narrow ? "Map button" : "minimap")}",
            mapThing.IsVisibleInTree() && Mathf.Abs(map.Position.X - HudTheme.Edge) < 1 && Mathf.Abs(map.End.Y - bottom) < 1
                && (!narrow || map.Size.IsEqualApprox(menu.Size)), $"map {map} menu {menu}");
        await Shot(ctx, $"bottom_none_{at}");

        var scroll = new NetHack3D.Core.InventoryItem("", "?", 0, "?", 0, 1, "", "", "a scroll labeled HAPAX LEGOMENON");
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll }, HereTotal = 1 });
        await Settle(ctx);
        Rect2 here = main.Here.GetGlobalRect();
        vit = main.Vitals.GetGlobalRect();
        ctx.Check($"layout {at}: the Here panel is centred on the bottom line, as wide as the vitals",
            Mathf.Abs(here.GetCenter().X - size.X / 2.0f) < 1 && Mathf.Abs(here.End.Y - bottom) < 1 && Mathf.Abs(here.Size.X - Vitals.WIDTH) < 1,
            $"here {here}");
        ctx.Check($"layout {at}: the vitals sit PanelGap above the Here panel",
            main.Vitals.Visible && Mathf.Abs(here.Position.Y - vit.End.Y - HudTheme.PanelGap) < 1, $"vitals {vit} here {here}");
        ctx.Check($"layout {at}: the minimap keeps PanelGap from the Here panel",
            here.Position.X - main.Minimap.GetGlobalRect().End.X >= HudTheme.PanelGap - 1, $"minimap {main.Minimap.GetGlobalRect()} here {here}");
        await Shot(ctx, $"bottom_one_{at}");

        var dagger = scroll with { Name = "2 uncursed daggers" };
        var coins = scroll with { Name = "14 gold pieces" };
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll, dagger, coins }, HereTotal = 3 });
        await Settle(ctx);
        Rect2 three = main.Here.GetGlobalRect();
        vit = main.Vitals.GetGlobalRect();
        ctx.Check($"layout {at}: several things grow the Here panel upward, the vitals with it",
            three.Size.Y > here.Size.Y && Mathf.Abs(three.End.Y - bottom) < 1 && Mathf.Abs(three.Position.Y - vit.End.Y - HudTheme.PanelGap) < 1,
            $"here {three} vitals {vit}");
        await Shot(ctx, $"bottom_three_{at}");
        main.Messages.Apply(new Dictionary { ["prompt"] = "In what direction?" });
        await Settle(ctx);
        Rect2 prompt = main.Messages.PromptRect();
        ctx.Check($"layout {at}: the Core's prompt line sits PanelGap above the vitals",
            prompt.HasArea() && Mathf.Abs(main.Vitals.ShownRect().Position.Y - prompt.End.Y - HudTheme.PanelGap) < 1,
            $"prompt {prompt} vitals {main.Vitals.ShownRect()}");
        main.Messages.Apply(new Dictionary { ["prompt"] = "" });

        var cmds = new List<Dictionary>();
        foreach (string l in new[] { "Go up", "Pick up", "Search", "Look here", "Inventory", "Pray", "More…" })
            cmds.Add(new Dictionary { ["label"] = l });
        main.Here.OpenOther(cmds, false);
        await Settle(ctx);
        vit = main.Vitals.GetGlobalRect();
        ctx.Check($"layout {at}: Other… leaves Back the only button",
            main.Here.ButtonTexts().Count == 1 && main.Here.ButtonTexts()[0].StartsWith("Back"), string.Join("|", main.Here.ButtonTexts()));
        ctx.Check($"layout {at}: seven Other… Rows keep the panel and the vitals below the screen's middle",
            vit.Position.Y > size.Y / 2.0f, $"vitals {vit} here {main.Here.GetGlobalRect()}");
        await Shot(ctx, $"bottom_other_{at}");
        main.Here.CloseOther();
        main.Here.Hide();
        await Settle(ctx);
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
