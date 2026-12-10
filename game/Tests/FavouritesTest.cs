using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Favourites with the real Core and a Wizard: learned spells start starred, `*` and pad Y star an item in
/// the Items view and unstar a spell in the Spells view, the popover lists items then spells, an item row
/// shows its verbs, a spell row casts, a dropped item loses its star. The ★ button opens and closes it.
/// With HUB_SHOTS set to a folder (and a window), saves screenshots at 1280×800 and 1600×900.
/// </summary>
public static class FavouritesTest
{
    private const string Rt = "user://test_runtime_favs";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        main.Character = "role:Wizard,race:human,gender:male,align:neutral";
        ctx.Root.AddChild(main);
        Snapshot? snap = null;
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            count++;
        };
        ulong end = Time.GetTicksMsec() + 5000;
        while (count == 0 && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        await ctx.WaitSeconds(0.3);
        ctx.Check("favs: Core starts", count > 0 && snap != null);
        if (snap == null)
        {
            main.QueueFree();
            return;
        }
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });

        async Task NextSnap()
        {
            int before = count;
            ulong until = Time.GetTicksMsec() + 4000;
            while ((count == before || snap!.Step || main.IsStepping()) && Time.GetTicksMsec() < until)
                await ctx.WaitFrame();
            await ctx.WaitSeconds(0.1);
        }
        async Task Until(System.Func<bool> ok)
        {
            ulong until = Time.GetTicksMsec() + 4000;
            while (!ok() && Time.GetTicksMsec() < until)
                await ctx.WaitFrame();
            await ctx.WaitSeconds(0.1);
        }

        var book = snap.Spells.ToList();
        string[] Spells(params string[] except) => book.Where(s => !except.Contains(s.Letter)).Select(s => "spell " + s.Letter).ToArray();

        // ── learned spells star themselves ──
        int sent = count;
        await Key(ctx, Godot.Key.Quoteleft, '~');
        ctx.Check("favs: ~ opens Favourites", main.Favs.IsOpen());
        ctx.Check("favs: every learned spell is starred, no item yet",
            main.Favs.RowKeys().SequenceEqual(Spells()), string.Join(",", main.Favs.RowKeys()));
        ctx.Check("favs: a spell row shows its Pw cost and fail %, as the Spells view",
            book.Count > 0 && main.Favs.SpellFigures(0) == ($"{book[0].Pw} Pw", $"{book[0].Fail}% fail"), $"{main.Favs.SpellFigures(0)}");
        var btn = main.FavButton.GetGlobalRect();
        ctx.Check("favs: the popover sits TipGap under the ★ button, its left edge on the button's",
            Mathf.Abs(main.Favs.PanelRect().Position.Y - btn.End.Y - HudTheme.TipGap) < 1
                && Mathf.Abs(main.Favs.PanelRect().Position.X - btn.Position.X) < 1 && main.Favs.PanelRect().HasArea(),
            $"{main.Favs.PanelRect()} vs {btn}");
        await Shot(ctx, "favs_spells_1600");
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("favs: Esc closes it", !main.Favs.IsOpen());
        await ctx.WaitSeconds(0.3);
        ctx.Check("favs: opening it sent the Core nothing", count == sent, $"{count - sent} Snapshots");

        // ── star an item in the Items view ──
        var loose = snap.Invent.FirstOrDefault(it => it.Slot == "" && it.ItemClass != "$");
        ctx.Check("favs: the Wizard carries a loose item", loose != null);
        if (loose == null)
        {
            main.QueueFree();
            return;
        }
        string L = loose.Letter;
        main.OpenView(HubTab.Items);
        main.Items.SelectLetter(L);
        await Key(ctx, Godot.Key.Key8, '*');
        ctx.Check("favs: * stars the selected item", main.Items.RowStarred(L) && main.Items.StarButton().Text == "Unstar",
            main.Items.StarButton().Text);
        await Pad(ctx, JoyButton.Y);
        ctx.Check("favs: pad Y unstars it", !main.Items.RowStarred(L) && main.Items.StarButton().Text == "Star");
        main.Items.StarButton().EmitSignal(BaseButton.SignalName.Pressed);
        ctx.Check("favs: the Star button stars it again", main.Items.RowStarred(L));
        await Shot(ctx, "favs_items_1600");
        await Key(ctx, Godot.Key.Escape);

        // ── unstar a spell in the Spells view ──
        main.OpenView(HubTab.Spells);
        main.Spells.SelectLetter("a");
        ctx.Check("favs: a learned spell shows its star in the Spells view", main.Spells.RowStarred("a"));
        await Key(ctx, Godot.Key.Key8, '*');
        ctx.Check("favs: * unstars the spell", !main.Spells.RowStarred("a") && main.Spells.StarButton.Text == "Star");
        await Key(ctx, Godot.Key.Escape);

        // ── the popover: items first, then spells; an item shows its verbs ──
        await Key(ctx, Godot.Key.Quoteleft, '~');
        ctx.Check("favs: the list has the item first, then the starred spells",
            main.Favs.RowKeys().SequenceEqual(new[] { "item " + L }.Concat(Spells("a"))), string.Join(",", main.Favs.RowKeys()));
        await Shot(ctx, "favs_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        for (int i = 0; i < 4; i++)
            await ctx.WaitFrame();
        btn = main.FavButton.GetGlobalRect();
        ctx.Check("favs: after a resize the popover still sits under the ★ button, on screen",
            Mathf.Abs(main.Favs.PanelRect().Position.Y - btn.End.Y - HudTheme.TipGap) < 1
                && main.Favs.PanelRect().End.Y <= ctx.Root.Size.Y, $"{main.Favs.PanelRect()} vs {btn}");
        await Shot(ctx, "favs_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        main.Favs.Activate(0);
        ctx.Check("favs: an item row shows its verbs", main.Favs.VerbLabels().Length > 0 && main.Favs.RowKeys().Length == 0,
            string.Join(",", main.Favs.VerbLabels()));
        await Shot(ctx, "favs_verbs_1600");
        main.Favs.BackButton.EmitSignal(BaseButton.SignalName.Pressed);
        ctx.Check("favs: the Back button goes back from the verbs to the list", main.Favs.IsOpen() && main.Favs.RowKeys().Length > 0);
        main.Favs.Activate(0);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("favs: Esc goes back from the verbs to the list", main.Favs.IsOpen() && main.Favs.RowKeys().Length > 0);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("favs: Esc again closes it", !main.Favs.IsOpen());

        // ── a spell row casts ──
        if (book.Count > 1)
        {
            await Key(ctx, Godot.Key.Quoteleft, '~');
            await Key(ctx, Godot.Key.Down); // past the item, onto the first starred spell
            int pw = main.Vitals.Pw;
            await Key(ctx, Godot.Key.Enter);
            await NextSnap();
            // The second spell is random: a directional one asks, a non-directional one just spends Pw.
            bool cast = snap!.Prompt.Contains("direction") || snap.Messages.Any(m => m.Contains("energy") || m.Contains("cast"))
                || main.Vitals.Pw < pw;
            ctx.Check("favs: a spell row casts and closes the popover", !main.Favs.IsOpen() && cast,
                $"prompt '{snap.Prompt}', Pw {pw} → {main.Vitals.Pw}, msgs '{string.Join(" / ", snap.Messages)}'");
            if (snap.Prompt.Length > 0)
            {
                await Key(ctx, Godot.Key.Escape);
                await NextSnap();
            }
        }
        else
            ctx.Skip("favs: a spell row casts and closes the popover", $"{book.Count} spells known, needs 2");

        // ── the pad: D-pad ↑ opens, A on the item shows its verbs, B back, B closes ──
        await Pad(ctx, JoyButton.DpadUp);
        ctx.Check("favs: D-pad ↑ opens it", main.Favs.IsOpen());
        await Pad(ctx, JoyButton.A);
        ctx.Check("favs: A on the item shows its verbs", main.Favs.VerbLabels().Length > 0);
        await Pad(ctx, JoyButton.B);
        await Pad(ctx, JoyButton.B);
        ctx.Check("favs: B, B goes back and closes", !main.Favs.IsOpen());

        // ── the ★ button ──
        main.FavButton.EmitSignal(BaseButton.SignalName.Pressed);
        ctx.Check("favs: the ★ button opens it", main.Favs.IsOpen());
        main.FavButton.EmitSignal(BaseButton.SignalName.Pressed);
        ctx.Check("favs: the ★ button closes it", !main.Favs.IsOpen());

        // ── a dropped item loses its star; picked up again it has none ──
        main.OpenView(HubTab.Items);
        main.Items.SelectLetter(L);
        main.Items.PickVerb(System.Array.IndexOf(main.Items.VerbLabels(), "Drop"));
        await Until(() => !snap!.Invent.Any(it => it.Letter == L));
        main.SendKey(',');
        await Until(() => snap!.Invent.Any(it => it.Glyph == loose.Glyph) || snap.Menu != null);
        if (snap!.Menu != null)
        {
            main.SendMenu(new[] { snap.Menu.Items.ToList().FindIndex(i => i.Selectable) });
            await Until(() => snap!.Invent.Any(it => it.Glyph == loose.Glyph));
        }
        await Key(ctx, Godot.Key.Quoteleft, '~');
        ctx.Check("favs: a dropped item loses its star, and has none picked up again",
            main.Favs.RowKeys().SequenceEqual(Spells("a")), string.Join(",", main.Favs.RowKeys()));
        await Key(ctx, Godot.Key.Escape);

        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>With HUB_SHOTS set to a folder (and a window, not --headless), saves the screen there.</summary>
    private static async Task Shot(TestContext ctx, string name)
    {
        string dir = OS.GetEnvironment("HUB_SHOTS");
        if (dir == "")
            return;
        await ctx.WaitSeconds(0.4);
        ctx.Root.GetTexture().GetImage().SavePng($"{dir}/{name}.png");
    }

    private static async Task Key(TestContext ctx, Key k, char ch = '\0')
    {
        if (ch == '\0' && k >= Godot.Key.A && k <= Godot.Key.Z)
            ch = (char)('a' + (k - Godot.Key.A));
        Input.ParseInputEvent(new InputEventKey { Keycode = k, Unicode = ch, Pressed = true });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventKey { Keycode = k, Pressed = false });
        await ctx.WaitSeconds(0.15);
    }

    private static async Task Pad(TestContext ctx, JoyButton b)
    {
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
        await ctx.WaitFrame();
        await ctx.WaitFrame();
    }
}
