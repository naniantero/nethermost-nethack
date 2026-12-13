using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The HUD and every menu at a phone's size (852×393 points, no key hints, an iPhone's safe-area insets): the corners,
/// the bottom centre, the ring and Favourites; the Hub views, the Core's menus, the Main menu, Settings, the message
/// history and the text prompt. With HUB_SHOTS set to a folder (and a window), saves each.
/// </summary>
public static class PhoneMenusTest
{
    private static readonly Color KeyboardGrey = new(0.35f, 0.35f, 0.37f);

    public static async Task Run(TestContext ctx)
    {
        bool was = HudButton.KeysShown;
        HudButton.KeysShown = false; // as a phone builds its HUD: no key hints, a pad included
        WindowFit.InsetsForTests = TestContext.PhoneInsets;
        try
        {
            var g = await ctx.StartGame("phone", ctx.Rt("test_runtime_phone"), TestContext.PhoneSize, m => m.Character = TestContext.Wizard);
            if (g == null)
                return;
            await Surfaces(ctx, g, g.Main);
            await PadCaps(ctx, g, g.Main);
            HudButton.KeysShown = was;
            WindowFit.InsetsForTests = null;
            await HintStays(ctx, g);
            await g.End();
        }
        finally
        {
            HudButton.KeysShown = was;
            WindowFit.InsetsForTests = null;
            WindowFit.KeyboardForTests = null;
        }
    }

    private static readonly string[] PadButtons = { "Ⓐ", "Ⓑ", "Ⓧ", "Ⓨ", "LB", "RB", "LT", "RT", "Start", "Select" };

    /// <summary>
    /// A pad on a phone: its buttons' keycaps show once it is used (the views' tabs, Close, the Here panel's first
    /// Command), never a keyboard's letters (item rows, verbs); a tap takes them away again.
    /// </summary>
    private static async Task PadCaps(TestContext ctx, GameSession g, Main main)
    {
        main.Items.Apply(LongPack(g.Snap.Invent));
        main.OpenView(HubTab.Items);
        await ctx.Settle();
        float closeWidth = main.Tabs.CloseButton.GetCombinedMinimumSize().X;
        TestContext.UsePad();
        await ctx.Settle();
        await ctx.Shot("phone_pad_items");
        var tabs = VisibleCaps(main.Tabs);
        TabsClearOfClose(ctx, main, "with a pad's keycaps");
        ctx.Check("phone: with a pad, the views' tabs show LB and RB, Close its Ⓑ",
            tabs.Contains("LB") && tabs.Contains("RB") && tabs.Contains("Ⓑ"), string.Join(" ", tabs));
        var items = VisibleCaps(main.Items);
        ctx.Check("phone: with a pad, the Items view's keycaps name only pad buttons (Star's Ⓨ; no item letters, no verb keys)",
            items.Count > 0 && items.All(PadButtons.Contains), string.Join(" ", items));
        main.CloseViews();
        main.Here.Apply(new Snapshot { Hero = g.Snap.Hero, HereFeature = "staircase up out of the dungeon" });
        await ctx.Settle();
        await ctx.Shot("phone_pad_here");
        var here = VisibleCaps(main.Here);
        ctx.Check("phone: with a pad, the Here panel's first Command shows Ⓧ", here.Contains("Ⓧ"), string.Join(" ", here));
        main.Here.Hide();
        main.OpenView(HubTab.Items);
        TestContext.UsePointer(); // a tap
        await ctx.Settle();
        var after = VisibleCaps(main.Tabs).Concat(VisibleCaps(main.Items)).ToList();
        ctx.Check("phone: with a pad, a tap takes the keycaps away", after.Count == 0, string.Join(" ", after));
        ctx.Check("phone: with a pad, a tap gives Close back its width without the cap's room",
            Mathf.IsEqualApprox(main.Tabs.CloseButton.GetCombinedMinimumSize().X, closeWidth), $"{main.Tabs.CloseButton.GetCombinedMinimumSize().X} vs {closeWidth}");
        main.CloseViews();
        await ctx.Settle();

        WindowFit.MobileForTests = true; // a phone's own keyboard, not the game's pad keyboard
        try
        {
            await ctx.Key(Godot.Key.Numbersign, '#');
            await g.Until(() => main.TextInput.IsOpen());
            ctx.Root.PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
            ctx.Root.PushInput(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = false });
            await ctx.Settle();
            ctx.Check("phone: with a pad, the # prompt keeps the phone's own keyboard (no pad keyboard)", !main.TextInput.KeyboardShown());
            var prompt = VisibleCaps(main.TextInput);
            ctx.Check("phone: with a pad, the # prompt's Run and Cancel show Start and Ⓑ",
                prompt.Contains("Start") && prompt.Contains("Ⓑ"), string.Join(" ", prompt));
            main.TextInput.Cancel();
            await ctx.Settle();
        }
        finally
        {
            WindowFit.MobileForTests = null;
        }
        TestContext.UseKeys();
        await ctx.Settle();
    }

    /// <summary>The keys of the keycaps shown under `root`.</summary>
    private static List<string> VisibleCaps(Node root)
    {
        var found = new List<string>();
        void Walk(Node n)
        {
            if (n is CanvasItem c && !c.IsVisibleInTree())
                return;
            if (HudButton.KeycapKeyOf(n) is { Length: > 0 } key)
                found.Add(key);
            foreach (var child in n.GetChildren())
                Walk(child);
        }
        Walk(root);
        return found;
    }

    /// <summary>
    /// The class tabs' row cut at its right end: a chevron there slides it; a tab opened past an end slides clear of
    /// its fade; at the row's end its chevron hides.
    /// </summary>
    private static async Task ClassRowEnds(TestContext ctx, ItemsView items)
    {
        var ends = items.ClassEnds();
        var (left, right) = ends.More();
        ctx.Check("phone: the class tabs' row, cut at its right end, shows a chevron there and none at the left",
            !left && right && ends.EndChevron(+1).Visible && !ends.EndChevron(-1).Visible, $"more {left}/{right}");
        await ctx.Click(ends.EndChevron(+1).GetGlobalRect().GetCenter());
        for (int i = 0; i < 60 && ends.More().Right; i++) // the slide eases out over a few frames
            await ctx.WaitFrame();
        (left, right) = ends.More();
        ctx.Check("phone: a tap on the right chevron slides the row, and a chevron shows at the left",
            left && ends.EndChevron(-1).Visible, $"more {left}/{right}");
        var first = items.ClassTab(items.Classes()[1]);
        if (first.GetGlobalRect().Position.X < ends.FadeLeftEnd())
        {
            items.SetClass(items.Classes()[1]);
            await ctx.Settle();
            var opened = items.ClassTab(items.Classes()[1]).GetGlobalRect(); // the tabs are built again on a class change
            ctx.Check("phone: opening a tab under the left end's fade slides it clear of the fade",
                opened.Position.X >= ends.FadeLeftEnd() || !ends.More().Left, $"tab {opened} fade to {ends.FadeLeftEnd()}");
        }
        else
            ctx.Skip("phone: opening a tab under the left end's fade slides it clear of the fade", "the slide left the second tab in view");
        items.SetClass(items.Classes()[^1]);
        await ctx.Settle();
        await ctx.Shot("phone_items_end");
        (_, right) = ends.More();
        ctx.Check("phone: at the row's end the right chevron hides", !right && !ends.EndChevron(+1).Visible,
            $"tab {items.ClassTab(items.Classes()[^1]).GetGlobalRect()} row {ends.GetGlobalRect()}");
        items.SetClass(ItemClassTab.All);
        await ctx.Settle();
    }

    private static async Task Surfaces(TestContext ctx, GameSession g, Main main)
    {
        await Hud(ctx, g, main);
        main.Items.Apply(LongPack(g.Snap.Invent));
        main.OpenView(HubTab.Items);
        await ctx.Settle();
        await ctx.Shot("phone_items");
        Inside(ctx, "the Items view", main.Items.PanelRect());
        ctx.Check("phone: the Items view's class tabs sit in a row over the rows",
            main.Items.ClassTab(ItemClassTab.All).GetGlobalRect().End.Y <= main.Items.Row(main.Items.RowLetters()[0])!.GetGlobalRect().Position.Y
                && Mathf.IsEqualApprox(main.Items.ClassTab(ItemClassTab.All).GetGlobalRect().Position.Y, main.Items.ClassTab(main.Items.Classes()[1]).GetGlobalRect().Position.Y));
        await ClassRowEnds(ctx, main.Items);
        Inside(ctx, "the views' tabs' Close", main.Tabs.CloseButton.GetGlobalRect());
        TabsClearOfClose(ctx, main, "");
        Inside(ctx, "the views' Items tab", main.Tabs.Tab(HubTab.Items).GetGlobalRect());
        main.Items.SelectLetter(main.Items.RowLetters()[0]);
        await ctx.Key(Godot.Key.Up);
        bool inTabs = main.Items.ClassesFocused();
        await ctx.Key(Godot.Key.Right);
        bool stepped = main.Items.Class() == main.Items.Classes()[1];
        await ctx.Key(Godot.Key.Down);
        ctx.Check("phone: on the row of class tabs ↑ from the first row enters them, → opens the next class, ↓ goes back to the rows",
            inTabs && stepped && !main.Items.ClassesFocused(), $"in {inTabs} stepped {stepped} class {main.Items.Class()}");
        main.Items.SetClass(ItemClassTab.All);
        await ctx.Settle();
        string last = main.Items.RowLetters()[^1];
        main.Items.SelectLetter(last);
        await ctx.Settle();
        ctx.Check("phone: selecting the last item scrolls its row into the panel",
            main.Items.PanelRect().Encloses(main.Items.Row(last)!.GetGlobalRect()), $"row {main.Items.Row(last)!.GetGlobalRect()}");
        main.OpenView(HubTab.Spells);
        await ctx.Settle();
        await ctx.Shot("phone_spells");
        Inside(ctx, "the Spells view", main.Spells.PanelRect());
        ctx.Check("phone: the Spells view drops its School column, so the names show whole", !main.Spells.SchoolShown());
        main.OpenView(HubTab.Character);
        await g.Until(() => main.Sheet.IsOpen());
        await ctx.Settle();
        await ctx.Shot("phone_character");
        Inside(ctx, "the Character sheet", main.Sheet.PanelRect());
        main.OpenView(HubTab.Map);
        await ctx.Settle();
        await ctx.Shot("phone_map");
        Inside(ctx, "the Map view", main.MapScreen.PanelRect());
        var (mapRect, keyRect) = main.MapScreen.MapAndKeyRects();
        ctx.Check("phone: the map ends above its key, the key inside the panel",
            mapRect.End.Y <= keyRect.Position.Y && keyRect.End.Y <= main.MapScreen.PanelRect().End.Y, $"map {mapRect} key {keyRect}");
        var title = main.MapScreen.TitleRect();
        var screen = HudTheme.ScreenRect(ctx.Root.Size);
        ctx.Check("phone: the Map's title sits in the tabs' row left of the tabs, its key on one row, so the map has the height (agent-tester issue 97; the key fits by a few px: a longer key word wraps it)",
            title.End.Y <= main.MapScreen.PanelRect().Position.Y && title.Position.Y >= screen.Position.Y
                && title.End.X + HudTheme.SpaceM <= main.Tabs.RowStart() + 1 && main.MapScreen.KeyOneRow(),
            $"title {title} tabs from {main.Tabs.RowStart()} panel {main.MapScreen.PanelRect()} key {keyRect} one row {main.MapScreen.KeyOneRow()}");
        main.CloseViews();
        await ctx.Settle();

        main.Menu.Apply(Long());
        await ctx.Settle();
        await ctx.Shot("phone_coremenu");
        Inside(ctx, "a long Core menu", main.Menu.PanelRect());
        main.Menu.Close();
        await ctx.Settle();

        main.OpenMainMenu();
        await ctx.WaitSeconds(HudTheme.BlurInTime + 0.1);
        ctx.Check("phone: the Main menu opens", main.MainMenu.IsOpen());
        await ctx.Shot("phone_mainmenu");
        main.MainMenu.HideForSettings();
        main.OpenSettings();
        await ctx.Settle();
        ctx.Check("phone: Settings opens", main.Settings.IsOpen());
        await ctx.Shot("phone_settings");
        main.Settings.Close();
        main.MainMenu.Close();
        await ctx.Settle();

        main.Messages.History.Add(Enumerable.Range(0, 40).Select(i => $"Message {i}: You hear the footsteps of a guard on patrol."));
        main.History.Open(main.Messages.History);
        await ctx.Settle();
        await ctx.Shot("phone_history");
        Rect2 hc = main.History.CloseButton.GetGlobalRect(), hp = main.History.PanelRect();
        ctx.Check("phone: the message history's tab row fits its width (Close inside the window, not pushing it wider)",
            hp.Size.X <= MessageHistoryWindow.Width + 1 && hp.Encloses(hc), $"panel {hp} close {hc}");
        ctx.Check("phone: the message history's Close button closes it (no Esc on a touch screen)", Pressed(main.History.CloseButton, () => !main.History.IsOpen()));
        var h = main.History.PanelRect();
        var vp = (Vector2)ctx.Root.Size;
        ctx.Check("phone: the message history keeps clear of the camera cutout and home indicator",
            h.Position.X >= TestContext.PhoneInsets.Left - 1 && h.End.Y <= vp.Y - TestContext.PhoneInsets.Bottom + 1 && h.End.X <= vp.X - TestContext.PhoneInsets.Right + 1, $"{h}");
        main.History.Close();
        await ctx.Settle();

        await ctx.Key(Godot.Key.Numbersign, '#');
        await g.Until(() => main.TextInput.IsOpen());
        await ctx.Settle();
        await ctx.Shot("phone_textprompt");
        Inside(ctx, "the # prompt", main.TextInput.PanelRect());
        ctx.Check("phone: the # prompt shows its commands", main.TextInput.ListRect().Size.Y >= HudTheme.ButtonLarge, $"{main.TextInput.ListRect()}");
        ctx.Check("phone: the # prompt's Cancel button cancels it (no Esc on a touch screen)", Pressed(main.TextInput.CancelButton, () => !main.TextInput.IsOpen()));
        await ctx.Settle();
        await OverKeyboard(ctx, g, main);
    }

    /// <summary>
    /// With the phone's on-screen keyboard up, the `#` and a getlin prompt sit over it: the field and the footer's
    /// buttons `Edge` clear of its top. The keyboard rising while the prompt is open moves it up.
    /// </summary>
    private static async Task OverKeyboard(TestContext ctx, GameSession g, Main main)
    {
        float top = ctx.Root.Size.Y - TestContext.PhoneKeyboard - HudTheme.Edge + 1;
        await ctx.Key(Godot.Key.Numbersign, '#');
        await g.Until(() => main.TextInput.IsOpen());
        await ctx.Settle();
        WindowFit.KeyboardForTests = TestContext.PhoneKeyboard; // it rises once the field has focus
        var kb = KeyboardStandIn(ctx);
        await ctx.Settle();
        await ctx.Shot("phone_textprompt_keyboard");
        var p = main.TextInput;
        ctx.Check("phone: the # prompt's field and Cancel stay over the on-screen keyboard",
            p.FieldRect().End.Y <= top && p.CancelButton.GetGlobalRect().End.Y <= top, $"field {p.FieldRect()} cancel {p.CancelButton.GetGlobalRect()} keyboard top {top}");
        ctx.Check("phone: over the keyboard the # prompt's Cancel sits beside the field, the title and +N more line hidden",
            BesideField(p) && !p.TitleShown() && !p.MoreShown(), $"field {p.FieldRect()} cancel {p.CancelButton.GetGlobalRect()} more {p.MoreShown()}");
        ctx.Check("phone: over the keyboard the # prompt shows a command", p.ListRect().Size.Y >= HudTheme.ButtonLarge, $"{p.ListRect()}");
        ctx.Check("phone: the # prompt lies over the on-screen keyboard, inside the safe area",
            p.PanelRect().End.Y <= top && p.PanelRect().Position.Y >= TestContext.PhoneInsets.Top + HudTheme.Edge - 1, $"{p.PanelRect()} keyboard top {top}");
        p.Cancel();
        await ctx.Settle();

        p.Open(new TextInputRequest(TextInputRequest.GetLine, "What do you want to name this level, so you can find it again later?", System.Array.Empty<ExtCommand>()));
        await ctx.Settle();
        await ctx.Shot("phone_getlin_keyboard");
        ctx.Check("phone: a getlin keeps its question, its field and Cancel over the on-screen keyboard",
            p.FieldRect().End.Y <= top && BesideField(p) && p.TitleShown() && p.PanelRect().End.Y <= top, $"panel {p.PanelRect()} keyboard top {top}");
        WindowFit.KeyboardForTests = null; // the keyboard drops (the field left open)
        kb.QueueFree();
        await ctx.Settle();
        ctx.Check("phone: with the keyboard down a getlin's buttons go back under the field",
            p.CancelButton.IsVisibleInTree() && p.CancelButton.GetGlobalRect().Position.Y >= p.FieldRect().End.Y, $"field {p.FieldRect()} cancel {p.CancelButton.GetGlobalRect()}");
        p.Close(); // the Core never asked: nothing to cancel
        await ctx.Settle();
    }

    /// <summary>The prompt's Cancel shows on the field's row.</summary>
    private static bool BesideField(TextPrompt p)
    {
        Rect2 c = p.CancelButton.GetGlobalRect(), f = p.FieldRect();
        return p.CancelButton.IsVisibleInTree() && c.Position.Y < f.End.Y && c.End.Y > f.Position.Y;
    }

    /// <summary>A grey block where the phone's keyboard would be, so the shots show what it covers.</summary>
    private static CanvasLayer KeyboardStandIn(TestContext ctx)
    {
        var layer = new CanvasLayer { Layer = HudLayers.TextInput + 1 };
        var r = new ColorRect { Color = KeyboardGrey, MouseFilter = Control.MouseFilterEnum.Ignore };
        r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        r.OffsetTop = -TestContext.PhoneKeyboard;
        layer.AddChild(r);
        ctx.Root.AddChild(layer);
        return layer;
    }

    /// <summary>
    /// The HUD over the 3D view: the top-left row (Hub, ★, LevelInfo), the message log, the bottom centre's stack
    /// (vitals, Here panel, prompt line), the getpos bar and the Favourites popover, each in the safe area.
    /// </summary>
    private static async Task Hud(TestContext ctx, GameSession g, Main main)
    {
        main.Messages.Apply(new Snapshot { Messages = new[]
        {
            "You hear the footsteps of a guard on patrol.",
            "There is a staircase up out of the dungeon here. You see here a long-winded scroll labelled READ ME FIRST.",
        } });
        var dagger = new InventoryItem("", ")", 0, ")", 0, 1, Buc.Unknown, "", "2 uncursed daggers");
        bool folds = main.Here.Folds;
        main.Here.Folds = false;
        main.Here.Apply(new Snapshot { Hero = g.Snap.Hero, HereFeature = "staircase up out of the dungeon", Here = new[] { dagger, dagger with { Name = "14 gold pieces" } }, HereTotal = 2 });
        main.Messages.Apply(new Snapshot { Prompt = "In what direction?" });
        await ctx.Settle();
        await ctx.Shot("phone_hud");
        LogClear(ctx, "the open Here panel and the prompt line", main.Messages.LinesRect(), main.Messages.PromptRect(), main.Here.GetGlobalRect());
        Inside(ctx, "the Hub button", main.HubButton.GetGlobalRect());
        Inside(ctx, "the ★ button", main.FavButton.GetGlobalRect());
        Inside(ctx, "LevelInfo", main.LevelInfo.GetGlobalRect());
        Inside(ctx, "the message log", main.Messages.LinesRect());
        ctx.Check("phone: the message log keeps right of LevelInfo",
            main.Messages.LinesRect().Position.X >= main.LevelInfo.GetGlobalRect().End.X, $"{main.Messages.LinesRect()} {main.LevelInfo.GetGlobalRect()}");
        Inside(ctx, "the vitals", main.Vitals.ShownRect());
        Inside(ctx, "the Here panel", main.Here.GetGlobalRect());
        Inside(ctx, "the prompt line", main.Messages.PromptRect());
        main.Here.Folds = true;
        main.Messages.Apply(new Snapshot { Messages = new[] { "You hear some noises in the distance.", "You hear a door open." }, Prompt = "In what direction?" });
        main.Here.Apply(new Snapshot { Hero = g.Snap.Hero, Depth = 99, HereFeature = "staircase up out of the dungeon", Here = new[] { dagger, dagger with { Name = "14 gold pieces" } }, HereTotal = 2 });
        await ctx.Settle();
        await ctx.Shot("phone_hud_folded");
        ctx.Check("phone: the Here panel folds on a new Tile", main.Here.Folded);
        ctx.Check("phone: the log shows lines over the folded Here panel", main.Messages.LinesRect().Size.Y > 0);
        LogClear(ctx, "the folded Here panel and the prompt line", main.Messages.LinesRect(), main.Messages.PromptRect(), main.Here.GetGlobalRect());
        main.Messages.Apply(new Snapshot());
        main.Here.Folds = folds;
        main.Here.Hide();
        await ctx.Settle();

        main.SendKey(';');
        await g.NextSnap();
        if (g.Snap.Menu != null) // the Core's one-time farlook tip comes first
        {
            main.SendMenu(System.Array.Empty<int>());
            await g.NextSnap();
        }
        await ctx.Settle();
        await ctx.Shot("phone_getpos");
        ctx.Check("phone: ; opens the getpos cursor", main.Getpos.IsOpen());
        LogClear(ctx, "the getpos bar", main.Messages.LinesRect(), main.Getpos.BoxRect());
        Inside(ctx, "the getpos bar", main.Getpos.BoxRect());
        main.SendKey(KeyCodes.Esc);
        await g.NextSnap();

        main.Ring.Open(Vector2.Zero, new[] { new CommandEntry("Search"), new CommandEntry("Look here") }, held: false);
        await ctx.Settle();
        Inside(ctx, "the Command ring opened at the top-left corner", main.Ring.RingRect());
        ctx.Check("phone: a Tile's Command ring keeps the view clear (no blur)", !main.Ring.Blurs());
        main.Ring.Close();
        await ctx.Settle();

        main.Messages.Apply(new Snapshot { Messages = new[]
        {
            "You hear the footsteps of a guard on patrol.", "You hear some noises in the distance.",
            "You hear a door open.", "You hear bubbling water.", "You hear a slow drip.",
            "There is a staircase up out of the dungeon here. You see here a long-winded scroll labelled READ ME FIRST.",
        }, Prompt = "In what direction?" });
        main.Here.Folds = false;
        main.Here.Apply(new Snapshot { Hero = g.Snap.Hero, HereFeature = "fountain" });
        main.Ring.Open(main.GetViewport().GetVisibleRect().Size / 2, new[] { new CommandEntry("Here"), new CommandEntry("Up") }, held: false, purpose: RingPurpose.Prompt);
        main.Messages.PromptBeside(main.Ring.RingRect());
        await ctx.Settle();
        await ctx.Shot("phone_prompt_ring");
        LogClear(ctx, "the prompt line beside a prompt's ring", main.Messages.LinesRect(), main.Messages.PromptRect());
        ctx.Check("phone: a prompt's ring blurs what's behind it", main.Ring.Blurs());
        ctx.Check("phone: beside a prompt's ring the log keeps lines, the Here panel open (fitted where the prompt ends up)",
            main.Messages.LinesRect().Size.Y > 0, $"{main.Messages.LinesRect()}");
        main.Messages.EndPrompt();
        main.Ring.Close();
        await ctx.Settle();
        ctx.Check("phone: an answered prompt's line hides, the log keeps its lines", main.Messages.PromptRect().Size == Vector2.Zero && main.Messages.LinesRect().Size.Y > 0);
        main.Here.Folds = folds;
        main.Here.Hide();
        main.Ring.Close();
        main.Messages.PromptBeside(null);
        main.Messages.Apply(new Snapshot());
        await ctx.Settle();

        var tip = HudTip.Panel("Closed door\nA long second line that makes the tip wider than its tile");
        ctx.Root.AddChild(tip);
        const float tileHalf = 12;
        var tile = new Rect2(HudTheme.ScreenRect(ctx.Root.Size).Position + new Vector2(tileHalf, tileHalf), Vector2.Zero).Grow(tileHalf); // the first Tile in the safe area
        HudTip.Place(tip, tile, ctx.Root.Size);
        ctx.Check("phone: HudTip.Place keeps a tip by a Tile at the left edge out of the camera cutout",
            tip.Position.X >= TestContext.PhoneInsets.Left - 0.5f, $"{tip.Position}");
        ctx.Root.RemoveChild(tip);
        tip.QueueFree();

        main.OpenFavourites();
        await ctx.Settle();
        await ctx.Shot("phone_favourites");
        ctx.Check("phone: Favourites opens", main.Favs.IsOpen());
        Inside(ctx, "the Favourites popover", main.Favs.PanelRect());
        main.Favs.Close();
        await ctx.Settle();
    }

    /// <summary>
    /// Where the key hint shows (a desktop, 1280×800): the Items view's long list scrolls to its last row under the
    /// hint, which stays where it was, below the rows.
    /// </summary>
    private static async Task HintStays(TestContext ctx, GameSession g)
    {
        var main = g.Main;
        ctx.Root.Size = TestContext.DefaultSize;
        main.CloseViews();
        main.Items.Apply(LongPack(g.Snap.Invent));
        main.OpenView(HubTab.Items);
        await ctx.Settle();
        string first = main.Items.RowLetters()[0], last = main.Items.RowLetters()[^1];
        main.Items.SelectLetter(first);
        await ctx.Settle();
        Rect2 before = main.Items.HintRect();
        var panel = main.Items.PanelRect();
        ctx.Check("phone: the Items hint sits outside the card at the screen foot",
            panel.End.Y < before.Position.Y && Mathf.IsEqualApprox(before.End.Y, ctx.Root.Size.Y - HudText.FootHintRoom(ctx.Root.Size.Y)),
            $"panel {panel}, hint {before}");
        main.Items.SelectLetter(last);
        await ctx.Settle();
        Rect2 after = main.Items.HintRect();
        Rect2 row = main.Items.Row(last)!.GetGlobalRect();
        ctx.Check("phone: the Items view's key hint stays put while its list scrolls, under the rows",
            before.Size.Y > 0 && before == after && row.End.Y <= after.Position.Y, $"hint {before} → {after}, last row {row}");
        main.CloseViews();
        await ctx.Settle();
    }

    /// <summary>The message log's lines stop PanelGap clear of each of `others` (the bottom centre's stack and what sits over it).</summary>
    private static void LogClear(TestContext ctx, string what, Rect2 lines, params Rect2[] others) =>
        ctx.Check($"phone: the message log stops over {what}", others.All(o => !lines.Intersects(o.Grow(HudTheme.PanelGap - 1))),
            $"{lines} vs {string.Join(" ", others)}");

    /// <summary>The views' row of tabs ends clear of Close at the right (they're laid out apart: the tabs centred, Close right-anchored).</summary>
    private static void TabsClearOfClose(TestContext ctx, Main main, string with)
    {
        float end = main.Tabs.RowEnd();
        Rect2 close = main.Tabs.CloseButton.GetGlobalRect();
        ctx.Check($"phone: the views' tabs end clear of Close{(with == "" ? "" : ", " + with)}", end + HudTheme.SpaceS <= close.Position.X + 0.5f,
            $"row ends {end}, close {close}");
    }

    /// <summary>`r` lies `Edge` in from the phone's safe area on every side.</summary>
    private static void Inside(TestContext ctx, string what, Rect2 r)
    {
        Vector2 vp = ctx.Root.Size;
        var i = TestContext.PhoneInsets;
        var screen = new Rect2(i.Left + HudTheme.Edge, i.Top + HudTheme.Edge,
            vp.X - i.Left - i.Right - 2 * HudTheme.Edge, vp.Y - i.Top - i.Bottom - 2 * HudTheme.Edge).Grow(1);
        ctx.Check($"phone: {what} lies inside the safe area, Edge in", screen.Encloses(r), $"{r} in {screen}");
    }

    /// <summary>Presses `b` as a tap would and says whether `after` holds then.</summary>
    private static bool Pressed(Button b, System.Func<bool> after)
    {
        b.EmitSignal(BaseButton.SignalName.Pressed);
        return after();
    }

    private const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private static List<InventoryItem> LongPack(IReadOnlyList<InventoryItem> src)
    {
        var big = new List<InventoryItem>();
        for (int i = 0; i < 30; i++)
            big.Add(src[i % src.Count] with { Letter = Letters[i].ToString() });
        return big;
    }

    private static MenuData Long()
    {
        var items = new List<MenuLine>();
        for (int i = 0; i < 40; i++)
        {
            if (i % 8 == 0)
                items.Add(new MenuLine("", $"Group {i / 8}", false, false, "", NetHackPalette.Gray, false));
            string l = ((char)('a' + i % 26)).ToString();
            items.Add(new MenuLine(l, $"{l} - thing {i}", true, false, ")", NetHackPalette.Gray, true));
        }
        return new MenuData(MenuHow.Any, "Pick up what?", items);
    }
}
