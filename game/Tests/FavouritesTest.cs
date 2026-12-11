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
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("favs", ctx.Rt("test_runtime_favs"), TestContext.WideSize, m => m.Character = TestContext.Wizard);
        if (g == null)
            return;
        var main = g.Main;

        var book = g.Snap.Spells.ToList();
        string[] Spells(params string[] except) => book.Where(s => !except.Contains(s.Letter)).Select(s => "spell " + s.Letter).ToArray();

        // ── learned spells star themselves ──
        int sent = g.Count;
        await ctx.Key(Godot.Key.Quoteleft, '~');
        ctx.Check("favs: ~ opens Favourites", main.Favs.IsOpen());
        ctx.Check("favs: opened by a key, the cursor is on the first row", main.Favs.Button(0) is { } row0 && HudButton.HasCursor(row0));
        await ctx.Click(main.Favs.PanelRect().Position + Vector2.One); // the panel's corner, not a row
        ctx.Check("favs: a click hides the cursor", main.Favs.IsOpen() && main.Favs.Button(0) is { } row1 && !HudButton.HasCursor(row1));
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Up);
        ctx.Check("favs: an arrow brings it back", main.Favs.Button(0) is { } row2 && HudButton.HasCursor(row2));
        ctx.Check("favs: every learned spell is starred, no item yet",
            main.Favs.RowKeys().SequenceEqual(Spells()), string.Join(",", main.Favs.RowKeys()));
        ctx.Check("favs: a spell row shows its Pw cost and fail %, as the Spells view",
            book.Count > 0 && main.Favs.SpellFigures(0) == ($"{book[0].Pw} Pw", $"{book[0].Fail}% fail"), $"{main.Favs.SpellFigures(0)}");
        var btn = main.FavButton.GetGlobalRect();
        ctx.Check("favs: the popover sits TipGap under the ★ button, its left edge on the button's",
            Mathf.Abs(main.Favs.PanelRect().Position.Y - btn.End.Y - HudTheme.TipGap) < 1
                && Mathf.Abs(main.Favs.PanelRect().Position.X - btn.Position.X) < 1 && main.Favs.PanelRect().HasArea(),
            $"{main.Favs.PanelRect()} vs {btn}");
        await ctx.Shot("favs_spells_1600");
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("favs: Esc closes it", !main.Favs.IsOpen());
        await g.Quiet();
        ctx.Check("favs: opening it sent the Core nothing", g.Count == sent, $"{g.Count - sent} Snapshots");

        // ── star an item in the Items view ──
        var loose = g.Snap.Invent.FirstOrDefault(it => it.Slot == "" && !ItemsList.IsGold(it.ItemClass));
        ctx.Check("favs: the Wizard carries a loose item", loose != null);
        if (loose == null)
        {
            await g.End();
            return;
        }
        string L = loose.Letter;
        main.OpenView(HubTab.Items);
        main.Items.SelectLetter(L);
        await ctx.Key(Godot.Key.Key8, '*');
        ctx.Check("favs: * stars the selected item", main.Items.RowStarred(L) && main.Items.StarButton().Text == "Unstar",
            main.Items.StarButton().Text);
        await ctx.Pad(JoyButton.Y);
        ctx.Check("favs: pad Y unstars it", !main.Items.RowStarred(L) && main.Items.StarButton().Text == "Star");
        main.Items.StarButton().EmitSignal(BaseButton.SignalName.Pressed);
        ctx.Check("favs: the Star button stars it again", main.Items.RowStarred(L));
        await ctx.Shot("favs_items_1600");
        await ctx.Key(Godot.Key.Escape);

        // ── unstar a spell in the Spells view ──
        main.OpenView(HubTab.Spells);
        main.Spells.SelectLetter("a");
        ctx.Check("favs: a learned spell shows its star in the Spells view", main.Spells.RowStarred("a"));
        await ctx.Key(Godot.Key.Key8, '*');
        ctx.Check("favs: * unstars the spell", !main.Spells.RowStarred("a") && main.Spells.StarButton.Text == "Star");
        await ctx.Key(Godot.Key.Escape);

        // ── the popover: items first, then spells; an item shows its verbs ──
        await ctx.Key(Godot.Key.Quoteleft, '~');
        ctx.Check("favs: the list has the item first, then the starred spells",
            main.Favs.RowKeys().SequenceEqual(new[] { "item " + L }.Concat(Spells("a"))), string.Join(",", main.Favs.RowKeys()));
        await ctx.Shot("favs_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Settle();
        btn = main.FavButton.GetGlobalRect();
        ctx.Check("favs: after a resize the popover still sits under the ★ button, on screen",
            Mathf.Abs(main.Favs.PanelRect().Position.Y - btn.End.Y - HudTheme.TipGap) < 1
                && main.Favs.PanelRect().End.Y <= ctx.Root.Size.Y, $"{main.Favs.PanelRect()} vs {btn}");
        await ctx.Shot("favs_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        main.Favs.Activate(0);
        ctx.Check("favs: an item row shows its verbs", main.Favs.VerbLabels().Length > 0 && main.Favs.RowKeys().Length == 0,
            string.Join(",", main.Favs.VerbLabels()));
        await ctx.Shot("favs_verbs_1600");
        main.Favs.BackButton.EmitSignal(BaseButton.SignalName.Pressed);
        ctx.Check("favs: the Back button goes back from the verbs to the list", main.Favs.IsOpen() && main.Favs.RowKeys().Length > 0);
        main.Favs.Activate(0);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("favs: Esc goes back from the verbs to the list", main.Favs.IsOpen() && main.Favs.RowKeys().Length > 0);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("favs: Esc again closes it", !main.Favs.IsOpen());

        // ── a spell row casts ──
        if (book.Count > 1)
        {
            await ctx.Key(Godot.Key.Quoteleft, '~');
            await ctx.Key(Godot.Key.Down); // past the item, onto the first starred spell
            int pw = StatusLine.Pw(g.Snap);
            await ctx.Key(Godot.Key.Enter);
            await g.NextSnap();
            // The second spell is random: a directional one asks, a non-directional one just spends Pw.
            bool cast = g.Snap.Prompt.Contains("direction") || g.Snap.Messages.Any(m => m.Contains("energy") || m.Contains("cast"))
                || StatusLine.Pw(g.Snap) < pw;
            ctx.Check("favs: a spell row casts and closes the popover", !main.Favs.IsOpen() && cast,
                $"prompt '{g.Snap.Prompt}', Pw {pw} → {StatusLine.Pw(g.Snap)}, msgs '{string.Join(" / ", g.Snap.Messages)}'");
            if (g.Snap.Prompt.Length > 0)
            {
                await ctx.Key(Godot.Key.Escape);
                await g.NextSnap();
            }
        }
        else
            ctx.Skip("favs: a spell row casts and closes the popover", $"{book.Count} spells known, needs 2");

        // ── the pad: D-pad ↑ opens, A on the item shows its verbs, B back, B closes ──
        await ctx.Pad(JoyButton.DpadUp);
        ctx.Check("favs: D-pad ↑ opens it", main.Favs.IsOpen());
        await ctx.Pad(JoyButton.A);
        ctx.Check("favs: A on the item shows its verbs", main.Favs.VerbLabels().Length > 0);
        await ctx.Pad(JoyButton.B);
        await ctx.Pad(JoyButton.B);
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
        await g.Until(() => !g.Snap.Invent.Any(it => it.Letter == L));
        main.SendKey(',');
        await g.Until(() => g.Snap.Invent.Any(it => it.Glyph == loose.Glyph) || g.Snap.Menu != null);
        if (g.Snap.Menu != null)
        {
            main.SendMenu(new[] { g.Snap.Menu.Items.ToList().FindIndex(i => i.Selectable) });
            await g.Until(() => g.Snap.Invent.Any(it => it.Glyph == loose.Glyph));
        }
        await ctx.Key(Godot.Key.Quoteleft, '~');
        ctx.Check("favs: a dropped item loses its star, and has none picked up again",
            main.Favs.RowKeys().SequenceEqual(Spells("a")), string.Join(",", main.Favs.RowKeys()));
        await ctx.Key(Godot.Key.Escape);

        await g.End();
    }

}
