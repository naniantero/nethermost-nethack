using System.Threading.Tasks;
using Godot;
using System.Collections.Generic;

namespace NetHack3D.Tests;

/// <summary>
/// The HUD on a Steam Deck-sized screen (1280×800), a small one and a wide one: the corners (the Hub button and ★ top left,
/// the messages top right; no minimap, ADR 0008); one bottom-centre layout at every
/// width (the vitals on the bottom line, always shown, the Here panel PanelGap above them); on a phone the Here panel
/// folds to its title row on a new Tile; a long pack scrolls in the Items view.
/// </summary>
public static class HudLayoutTest
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJ";

    /// <summary>Seven Commands for the Here panel's Other…: a tall stack.</summary>
    private static readonly List<NetHack3D.Core.CommandEntry> OtherCmds = new[] { "Go up", "Dig down", "Pick up", "Search", "Look here", "Inventory", "More…" }
        .Select(l => new NetHack3D.Core.CommandEntry(l)).ToList();

    public static async Task Run(TestContext ctx)
    {
        ctx.Check("window fit: 1280×800 is scale 1", WindowFit.Factor(new Vector2I(1280, 800)) == 1f);
        ctx.Check("window fit: a small window never shrinks the HUD", WindowFit.Factor(new Vector2I(900, 600)) == 1f);
        ctx.Check("window fit: a Retina window doubles it", WindowFit.Factor(new Vector2I(2560, 1600)) == 2f);
        ctx.Check("window fit: the shorter side decides (wide window)", Mathf.IsEqualApprox(WindowFit.Factor(new Vector2I(3840, 1200)), 1.5f));
        ctx.Check("window fit: an iPhone draws the HUD in points, not by its size", WindowFit.Factor(new Vector2I(2556, 1179), 3f) == 3f);
        ctx.Check("window fit: a big window on a point-scaled screen still grows", Mathf.IsEqualApprox(WindowFit.Factor(new Vector2I(5120, 3200), 2f), 4f));
        ctx.Check("window start: 85 % of a 16:10 screen", WindowFit.StartSize(new Vector2I(2560, 1600)) == new Vector2I(2176, 1360));
        ctx.Check("window start: an ultrawide screen opens no wider than 16:9", WindowFit.StartSize(new Vector2I(5120, 1415)) == new Vector2I(2138, 1203));
        TouchHidesKeys(ctx);
        var g = await ctx.StartGame("layout", ctx.Rt("test_runtime_layout"), TestContext.DefaultSize);
        if (g == null)
            return;
        var main = g.Main;
        bool packed = await g.Until(() => g.Snap.Invent.Count > 0);
        ctx.Check("layout: game starts with a pack", packed);
        if (!packed)
        {
            await g.End();
            return;
        }
        // No more real Snapshots: the Here, Messages and Vitals fixtures below stay as set until the assert reads them.
        main.GetNode("Bridge").ProcessMode = Node.ProcessModeEnum.Disabled;

        foreach (var size in new[] { new Vector2I(1024, 640), new Vector2I(1280, 800), new Vector2I(1600, 900), new Vector2I(1920, 1080) })
            await Bottom(ctx, main, size);
        await WideLog(ctx, main);
        await PhoneHere(ctx, main);
        await PhoneTopRow(ctx, main);
        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.Settle();
        main.Here.Hide();

        // A long pack in the Items view: the last row scrolls into view, the view fits the Deck's screen.
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Settle();
        main.Items.Apply(LongPack(g.Snap.Invent));
        main.OpenView(NetHack3D.Core.HubTab.Items);
        await ctx.Settle();
        string last = Letters[^1].ToString();
        main.Items.SelectLetter(last);
        await ctx.Settle();
        Rect2 row = main.Items.Row(last)!.GetGlobalRect();
        ctx.Check("layout: selecting the last row scrolls it into view, above the screen's bottom",
            row.End.Y <= ctx.Root.Size.Y - HudTheme.Edge && row.Position.Y >= ViewTabs.ViewRect(ctx.Root.Size).Position.Y,
            $"row {row}");
        main.CloseViews();
        await ctx.Settle();

        // The mouse's hover tip sits beside what it describes, never on it, and under the vitals clears the bars.
        var fav = main.FavButton;
        Vector2 at = fav.GetGlobalRect().GetCenter();
        ctx.Hover(at);
        await ctx.WaitSeconds(HoverTip.Delay + 0.3);
        Rect2 tipR = main.HoverTip.ShownRect();
        ctx.Check("layout: a hovered ★ button shows its tip", main.HoverTip.Shown() == fav.TooltipText,
            $"'{main.HoverTip.Shown()}' vs '{fav.TooltipText}'");
        ctx.Check("layout: the ★ button's hover tip sits under it, off the button and LevelInfo",
            !tipR.Intersects(fav.GetGlobalRect()) && !tipR.Intersects(main.LevelInfo.GetGlobalRect())
                && tipR.Position.Y >= fav.GetGlobalRect().End.Y,
            $"tip {tipR} button {fav.GetGlobalRect()} levelinfo {main.LevelInfo.GetGlobalRect()}");
        ctx.Hover(Vector2.Zero);
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        ctx.Check("layout: moving off hides the hover tip", main.HoverTip.Shown() == "", main.HoverTip.Shown());

        // A status icon above the HP bar tells what it is on hover.
        main.Vitals.Apply(new NetHack3D.Core.Snapshot
        {
            Status = new System.Collections.Generic.Dictionary<string, string> { ["hp"] = "16", ["hpmax"] = "16", ["hunger"] = "Hungry" },
        });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        var icon = main.Vitals.IconTile(0);
        ctx.Check("layout: Hungry shows a status icon", icon != null && icon.IsVisibleInTree());
        if (icon != null)
        {
            Rect2 pic = icon.GetChildren().OfType<TextureRect>().FirstOrDefault()?.GetGlobalRect() ?? default;
            ctx.Check("layout: the status icon's picture is centred in its tile",
                pic.Size.X > 0 && pic.GetCenter().DistanceTo(icon.GetGlobalRect().GetCenter()) < 0.5f,
                $"picture {pic} tile {icon.GetGlobalRect()}");
            at = icon.GetGlobalRect().GetCenter();
            ctx.Hover(at);
            await ctx.WaitSeconds(HoverTip.Delay + 0.3);
            Rect2 hp = main.Vitals.GetGlobalRect();
            ctx.Check("layout: the status icon stands in the bars' row, before the HP bar",
                icon.GetGlobalRect().End.X < hp.Position.X && icon.GetGlobalRect().Position.Y >= hp.Position.Y
                    && main.Vitals.ShownRect().Encloses(icon.GetGlobalRect()),
                $"icon {icon.GetGlobalRect()} vitals {hp} shown {main.Vitals.ShownRect()}");
            ctx.Check("layout: a hovered status icon shows its tip", main.HoverTip.Shown().Contains("Hungry"),
                $"'{main.HoverTip.Shown()}' hovered {main.GetViewport().GuiGetHoveredControl()?.GetPath()} icon {icon.GetGlobalRect()}");
            ctx.Hover(Vector2.Zero);
            await ctx.WaitFrame();
        }
        else
        {
            const string why = "no status icon to hover (see the check above)";
            ctx.Skip("layout: the status icon stands in the bars' row, before the HP bar", why);
            ctx.Skip("layout: a hovered status icon shows its tip", why);
        }

        await g.End();
    }

    /// <summary>
    /// The corners, and one bottom-centre layout at every width: the vitals on the bottom line whatever is
    /// here; with things here the Here panel centred PanelGap above them, as wide. Up to seven Other… Rows go in columns, so the
    /// panel stays below the screen's middle (the Hero).
    /// </summary>
    private static async Task Bottom(TestContext ctx, Main main, Vector2I size)
    {
        ctx.Root.Size = size;
        string at = $"{size.X}x{size.Y}";
        float bottom = size.Y - HudTheme.Edge;
        main.Here.Hide();
        await ctx.Settle();
        Rect2 vit = main.Vitals.GetGlobalRect();
        Rect2 star = main.FavButton.GetGlobalRect();
        ctx.Check($"layout {at}: the vitals sit centred on the bottom line",
            main.Vitals.Visible && Mathf.Abs(vit.GetCenter().X - size.X / 2.0f) < 1 && Mathf.Abs(vit.End.Y - bottom) < 1, $"vitals {vit}");
        Rect2 hub = main.HubButton.GetGlobalRect();
        ctx.Check($"layout {at}: the Hub button sits in the top-left corner",
            Mathf.Abs(hub.Position.X - HudTheme.Edge) < 1 && Mathf.Abs(hub.Position.Y - HudTheme.Edge) < 1, $"hub {hub}");
        Rect2 lvl = main.LevelInfo.GetGlobalRect();
        ctx.Check($"layout {at}: one top row: the Hub button, the ★ button SpaceM right of it (the same size), LevelInfo SpaceM right of that",
            Mathf.Abs(star.Position.Y - hub.Position.Y) < 1 && Mathf.Abs(star.Position.X - hub.End.X - HudTheme.SpaceM) < 1
                && star.Size.IsEqualApprox(hub.Size)
                && Mathf.Abs(lvl.Position.Y - hub.Position.Y) < 1 && Mathf.Abs(lvl.Position.X - star.End.X - HudTheme.SpaceM) < 1,
            $"hub {hub} star {star} levelinfo {lvl}");
        Rect2 log = main.Messages.LinesRect();
        ctx.Check($"layout {at}: the messages are right-aligned in the top-right corner",
            Mathf.Abs(log.End.X - (size.X - HudTheme.Edge)) < 1 && Mathf.Abs(log.Position.Y - HudTheme.Edge) < 1, $"log {log}");
        if (size.X == 1024)
        {
            string longLine = "You hear the footsteps of a guard on patrol, and somewhere far below a door slams shut while the dog sniffs at a pile of rotting corpses.";
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Messages = new[] { "You hit the gecko.", "The gecko bites!" } });
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Messages = new[] { longLine } });
            await ctx.Settle();
            ctx.Check($"layout {at}: a Snapshot's new lines fade the earlier ones",
                main.Messages.EarlierLines().Contains("The gecko bites!") && !main.Messages.EarlierLines().Contains(longLine),
                string.Join(" | ", main.Messages.EarlierLines()));
            const string push = "With great effort you move the boulder.";
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Status = new Dictionary<string, string> { [NetHack3D.Core.StatusLine.TurnKey] = "7" }, Messages = new[] { push } });
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Status = new Dictionary<string, string> { [NetHack3D.Core.StatusLine.TurnKey] = "7" }, Prompt = "In what direction?" });
            await ctx.Settle();
            bool samePress = !main.Messages.EarlierLines().Contains(push);
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Status = new Dictionary<string, string> { [NetHack3D.Core.StatusLine.TurnKey] = "8" } });
            await ctx.Settle();
            ctx.Check($"layout {at}: a step that says nothing fades the turn before's lines; a Snapshot in the same turn doesn't (issue 47)",
                samePress && main.Messages.EarlierLines().Contains(push), string.Join(" | ", main.Messages.EarlierLines()));
            main.Messages.Apply(new NetHack3D.Core.Snapshot
            {
                Messages = new[] { "But wait...", "Your medallion begins to glow!", "You feel much better!", "The medallion crumbles to dust!" },
            });
            for (int i = 0; i < MessageLog.MAX_LINES; i++)
                main.Messages.Apply(new NetHack3D.Core.Snapshot { Messages = new[] { "The quasit stings!", "You miss the quasit." } });
            await ctx.Settle();
            ctx.Check($"layout {at}: life saving's lines stay through a fight's lines, unfaded (issue 32)",
                main.Messages.ImportantShown().Contains("Your medallion begins to glow!") && main.Messages.ImportantShown().Contains("You feel much better!")
                    && !main.Messages.EarlierLines().Contains("Your medallion begins to glow!"),
                string.Join(" | ", main.Messages.Lines()));
            await ctx.Shot($"life_saving_{at}");

            main.Messages.Clear();
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Messages = new[] { longLine } });
            await ctx.Settle();
            Rect2 info = main.LevelInfo.GetGlobalRect();
            log = main.Messages.LinesRect();
            ctx.Check($"layout {at}: a long message wraps, clear of the top-left column, still right-aligned",
                log.Position.X >= info.End.X + HudTheme.PanelGap - 1 && Mathf.Abs(log.End.X - (size.X - HudTheme.Edge)) < 1,
                $"log {log} levelinfo {info} len {longLine.Length}");
            await ctx.Shot($"long_message_{at}");
        }
        await ctx.Shot($"bottom_none_{at}");

        var scroll = new NetHack3D.Core.InventoryItem("", "?", 0, "?", 0, 1, NetHack3D.Core.Buc.Unknown, "", "a scroll labeled HAPAX LEGOMENON");
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll }, HereTotal = 1 });
        await ctx.Settle();
        Rect2 here = main.Here.GetGlobalRect();
        vit = main.Vitals.GetGlobalRect();
        ctx.Check($"layout {at}: the Here panel is centred PanelGap above the vitals, as wide",
            Mathf.Abs(here.GetCenter().X - size.X / 2.0f) < 1 && Mathf.Abs(vit.Position.Y - here.End.Y - HudTheme.PanelGap) < 1
                && Mathf.Abs(here.Size.X - Vitals.WIDTH) < 1, $"here {here} vitals {vit}");
        ctx.Check($"layout {at}: the vitals stay on the bottom line", Mathf.Abs(vit.End.Y - bottom) < 1, $"vitals {vit}");
        await ctx.Shot($"bottom_one_{at}");

        var dagger = scroll with { Name = "2 uncursed daggers" };
        var coins = scroll with { Name = "14 gold pieces" };
        main.Here.Apply(new NetHack3D.Core.Snapshot { Here = new[] { scroll, dagger, coins }, HereTotal = 3 });
        await ctx.Settle();
        Rect2 three = main.Here.GetGlobalRect();
        vit = main.Vitals.GetGlobalRect();
        ctx.Check($"layout {at}: several things grow the Here panel upward, the vitals stay put",
            three.Size.Y > here.Size.Y && Mathf.Abs(three.End.Y - here.End.Y) < 1 && Mathf.Abs(vit.End.Y - bottom) < 1,
            $"here {three} vitals {vit}");
        await ctx.Shot($"bottom_three_{at}");
        main.Messages.Apply(new NetHack3D.Core.Snapshot { Prompt = "In what direction?" });
        await ctx.Settle();
        Rect2 prompt = main.Messages.PromptRect();
        ctx.Check($"layout {at}: the Core's prompt line sits PanelGap above the Here panel",
            prompt.HasArea() && Mathf.Abs(three.Position.Y - prompt.End.Y - HudTheme.PanelGap) < 1,
            $"prompt {prompt} here {three}");
        main.Messages.Apply(new NetHack3D.Core.Snapshot());

        main.Here.OpenOther(OtherCmds, false);
        await ctx.Settle();
        Rect2 other = main.Here.GetGlobalRect();
        ctx.Check($"layout {at}: Other… leaves Back the only button",
            main.Here.ButtonTexts().Count == 1 && main.Here.ButtonTexts()[0].StartsWith("Back"), string.Join("|", main.Here.ButtonTexts()));
        ctx.Check($"layout {at}: seven Other… Rows keep the panel below the screen's middle",
            other.Position.Y > size.Y / 2.0f, $"here {other}");
        await ctx.Shot($"bottom_other_{at}");
        main.Here.CloseOther();
        main.Here.Hide();
        await ctx.Settle();
    }

    /// <summary>
    /// A tall stack (Other… open) under six long lines: where the log's widest reach crosses the stack its oldest lines go;
    /// on a screen so wide that the stack is clear of that reach, the log keeps them all.
    /// </summary>
    private static async Task WideLog(TestContext ctx, Main main)
    {
        string[] lines = Enumerable.Range(1, MessageLog.MAX_LINES)
            .Select(i => $"{i}: You hear the footsteps of a guard on patrol, and somewhere far below a door slams shut while the dog sniffs.").ToArray();
        foreach (var (size, keeps) in new[] { (new Vector2I(1280, 420), false), (new Vector2I(2400, 420), true) })
        {
            ctx.Root.Size = size;
            main.Here.Apply(new NetHack3D.Core.Snapshot { HereFeature = "fountain" });
            main.Here.OpenOther(OtherCmds, false);
            main.Messages.Clear();
            main.Messages.Apply(new NetHack3D.Core.Snapshot { Messages = lines });
            await ctx.Settle();
            int shown = main.Messages.Lines().Count;
            Rect2 log = main.Messages.LinesRect(), here = main.Here.GetGlobalRect();
            string at = $"{size.X}x{size.Y}";
            await ctx.Shot($"log_over_tall_stack_{at}");
            if (keeps)
                ctx.Check($"layout {at}: the stack clear of the log's reach, the log keeps every line", shown == lines.Length,
                    $"{shown} lines, log {log} here {here}");
            else
                ctx.Check($"layout {at}: the log's oldest lines go, PanelGap over the stack",
                    shown < lines.Length && log.End.Y <= here.Position.Y - HudTheme.PanelGap + 1, $"{shown} lines, log {log} here {here}");
        }
        main.Here.CloseOther();
        main.Here.Hide();
        main.Messages.Clear();
        await ctx.Settle();
    }

    /// <summary>The top-left row at TopRowCompactScale on a phone, full size on a wide screen; a tap on LevelInfo folds
    /// it to Dlvl and back.</summary>
    private static async Task PhoneTopRow(TestContext ctx, Main main)
    {
        ctx.Root.Size = TestContext.PhoneSize;
        await ctx.Settle();
        Rect2 info = main.LevelInfo.GetGlobalRect();
        Rect2 hub = main.HubButton.GetGlobalRect();
        Rect2 fav = main.FavButton.GetGlobalRect();
        float scale = HudTheme.TopRowCompactScale;
        ctx.Check("phone top row: LevelInfo drawn at the compact scale, the buttons as tall as it",
            main.LevelInfo.Scale.X == scale && Mathf.Abs(hub.Size.Y - info.Size.Y) < 1 && Mathf.Abs(fav.Size.Y - info.Size.Y) < 1,
            $"info {info} hub {hub}");
        ctx.Check("phone top row: buttons, ★ and LevelInfo in one row, SpaceM apart",
            Mathf.Abs(fav.Position.X - hub.End.X - HudTheme.SpaceM) < 1 && Mathf.Abs(info.Position.X - fav.End.X - HudTheme.SpaceM) < 1);
        await ctx.Shot("phone_top_row");

        float wide = info.Size.X;
        await ctx.Click(info.GetCenter());
        await ctx.Settle();
        ctx.Check("phone top row: a tap folds LevelInfo to Dlvl", main.LevelInfo.Folded() && main.LevelInfo.GetGlobalRect().Size.X < wide / 2,
            $"{main.LevelInfo.GetGlobalRect()}");
        await ctx.Click(main.LevelInfo.GetGlobalRect().GetCenter());
        await ctx.Settle();
        ctx.Check("phone top row: and a tap unfolds it", !main.LevelInfo.Folded());

        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.Settle();
        ctx.Check("wide top row: full size", main.LevelInfo.Scale.X == 1 && Mathf.Abs(main.HubButton.Size.Y - main.LevelInfo.Size.Y) < 1);
    }

    /// <summary>
    /// On a phone the Here panel folds to its title row, centred PanelGap above the vitals, on every new Tile;
    /// a tap opens it, a tap on its title row folds it, and it stays as it is while the Hero stays on the Tile.
    /// A desktop folds it only on stairs (agent-tester issue 99).
    /// </summary>
    private static async Task PhoneHere(TestContext ctx, Main main)
    {
        var size = TestContext.PhoneSize;
        ctx.Root.Size = size;
        var stairs = new NetHack3D.Core.Snapshot { Hero = new NetHack3D.Core.TilePos(10, 5), HereFeature = "staircase up out of the dungeon" };
        bool was = main.Here.Folds;
        try
        {
            main.Here.Folds = true;
            main.Here.Apply(stairs);
            await ctx.Settle();
            Rect2 chip = main.Here.GetGlobalRect();
            Rect2 vit = main.Vitals.GetGlobalRect();
            ctx.Check("phone: on a new Tile the Here panel is folded to its title row, no buttons",
                main.Here.Visible && main.Here.Folded && !main.Here.ButtonsShown(), $"chip {chip}");
            ctx.Check("phone: folded, it is centred PanelGap above the vitals, narrower and lower than the panel",
                Mathf.Abs(chip.GetCenter().X - size.X / 2.0f) < 1 && Mathf.Abs(vit.Position.Y - chip.End.Y - HudTheme.PanelGap) < 1
                    && chip.Size.X < HerePanel.Width && chip.Size.Y < HudTheme.BottomRow, $"chip {chip} vitals {vit}");
            await ctx.Shot("phone_here_folded");

            await ctx.Click(chip.GetCenter());
            await ctx.Settle();
            Rect2 open = main.Here.GetGlobalRect();
            ctx.Check("phone: a tap opens the full panel, its buttons and its width",
                !main.Here.Folded && main.Here.ButtonsShown() && Mathf.Abs(open.Size.X - HerePanel.Width) < 1, $"open {open}");
            await ctx.Shot("phone_here_open");

            var dagger = new NetHack3D.Core.InventoryItem("", ")", 0, ")", 0, 1, NetHack3D.Core.Buc.Unknown, "", "a dagger");
            main.Here.Apply(new NetHack3D.Core.Snapshot { Hero = stairs.Hero, HereFeature = stairs.HereFeature, Here = new[] { dagger }, HereTotal = 1 });
            await ctx.Settle();
            ctx.Check("phone: a new Snapshot on the same Tile keeps the panel open", !main.Here.Folded);

            await ctx.Click(main.Here.HeadRect().GetCenter());
            await ctx.Settle();
            ctx.Check("phone: a tap on the title row folds it again", main.Here.Folded && !main.Here.ButtonsShown());

            await ctx.Click(main.Here.GetGlobalRect().GetCenter());
            await ctx.Settle();
            ctx.Check("phone: and a tap opens it again", !main.Here.Folded);
            var outside = new Vector2(size.X / 2.0f, size.Y * 0.3f); // on the map, over the panel: a press and release no menu takes
            ctx.Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = outside, GlobalPosition = outside });
            ctx.Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = outside, GlobalPosition = outside });
            await ctx.Settle();
            ctx.Check("phone: a tap outside the open panel folds it", main.Here.Folded);
            await ctx.Click(main.Here.GetGlobalRect().GetCenter());
            await ctx.Settle();
            main.Here.Apply(new NetHack3D.Core.Snapshot { Hero = new NetHack3D.Core.TilePos(11, 5), HereFeature = "fountain" });
            await ctx.Settle();
            ctx.Check("phone: the next Tile starts folded", main.Here.Folded);

            main.Here.Apply(new NetHack3D.Core.Snapshot { Hero = new NetHack3D.Core.TilePos(13, 5), Here = new[] { dagger }, HereTotal = 1 });
            await ctx.Settle();
            ctx.Check("phone: one thing here, folded: its name, not a count", main.Here.Folded && main.Here.TitleText() == "Dagger", main.Here.TitleText());
            await ctx.Shot("phone_here_one");
            await ctx.Click(main.Here.GetGlobalRect().GetCenter());
            await ctx.Settle();
            ctx.Check("phone: open, the one thing's name is the title, no row or \"+1 more\" under it",
                !main.Here.Folded && main.Here.TitleText() == "Dagger" && main.Here.RowTexts().Count == 0,
                $"{main.Here.TitleText()} | {string.Join(",", main.Here.RowTexts())}");

            main.Here.Folds = false;
            main.Here.Apply(new NetHack3D.Core.Snapshot { Hero = new NetHack3D.Core.TilePos(12, 5), HereFeature = "fountain" });
            await ctx.Settle();
            ctx.Check("desktop: the Here panel opens on a Tile that isn't stairs",
                !main.Here.Folded && main.Here.ButtonsShown() && Mathf.Abs(main.Here.GetGlobalRect().Size.X - HerePanel.Width) < 1);
            main.Here.Apply(new NetHack3D.Core.Snapshot { Hero = new NetHack3D.Core.TilePos(14, 5), HereFeature = "staircase down to level 2" });
            await ctx.Settle();
            ctx.Check("desktop: on stairs it starts folded, as on the phone, its up chevron and the pointing hand showing (agent-tester issue 99)",
                main.Here.Folded && !main.Here.ButtonsShown() && main.Here.ChevronShown() && main.Here.HeadCursor() == Control.CursorShape.PointingHand);
            await ctx.Click(main.Here.GetGlobalRect().GetCenter());
            await ctx.Settle();
            ctx.Check("desktop: a click opens the folded stairs panel", !main.Here.Folded && main.Here.ButtonsShown());
        }
        finally
        {
            main.Here.Folds = was;
            main.Here.Hide();
        }
    }

    /// <summary>On a phone (KeysShown off) no keyboard keycap shows: a button keeps its key for a keyboard but draws no cap, rows lose their letter column.</summary>
    private static void TouchHidesKeys(TestContext ctx)
    {
        bool was = HudButton.KeysShown;
        try
        {
            HudButton.KeysShown = false;
            var b = new Button();
            HudButton.SetKey(b, "a");
            var cap = HudButton.Keycap("a", HudTheme.BronzeMid, 1);
            ctx.Check("touch: a button keeps its key but shows no keycap", HudButton.KeyOf(b) == "a" && !HudButton.HasCap(b));
            ctx.Check("touch: a keycap is hidden, no room kept for it", !cap.Visible && ListRow.CapColumn == 0 && HudButton.KeyRoomFor("a") == 0);
            b.Free();
            cap.Free();
            HudButton.KeysShown = true;
            ctx.Check("desktop: the letter column and key room are there", ListRow.CapColumn > 0 && HudButton.KeyRoomFor("a") > 0);
        }
        finally
        {
            HudButton.KeysShown = was;
        }
    }

    /// <summary>36 copies of the start pack's items under distinct letters: more than a Deck's height of tiles.</summary>
    private static List<NetHack3D.Core.InventoryItem> LongPack(IReadOnlyList<NetHack3D.Core.InventoryItem> src)
    {
        var big = new List<NetHack3D.Core.InventoryItem>();
        for (int i = 0; i < Letters.Length; i++)
            big.Add(src[i % src.Count] with { Letter = Letters[i].ToString() });
        return big;
    }
}
