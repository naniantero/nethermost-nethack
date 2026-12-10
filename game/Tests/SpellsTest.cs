using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Spells view (Hub →) with the real Core and a Wizard: the rows are the spell list, a letter
/// selects, Cast (Enter) sends `Z` and picks the spell in the Core's Menu and closes the view. The Core's
/// own `Z` Menu opens the view in prompt mode: a letter answers, Esc cancels.
/// With HUB_SHOTS set to a folder (and a window), saves screenshots at 1280×800 and 1600×900.
/// </summary>
public static class SpellsTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("spells", ctx.Rt("test_runtime_spells"), TestContext.WideSize, m => m.Character = TestContext.Wizard);
        if (g == null)
            return;
        var main = g.Main;
        var book = g.Snap.Spells.ToList();
        ctx.Check("spells: the Wizard knows force bolt", book.Any(s => s.Name == "force bolt"), string.Join(",", book.Select(s => s.Name)));

        // Casting spends Pw even when the direction is cancelled: after the first, the Core may say
        // "You don't have enough energy" instead of asking. Either way Z and the pick reached it.
        bool Cast() => g.Snap.Prompt.Contains("direction") || g.Snap.Messages.Any(m => m.Contains("enough energy"));
        string Said() => $"prompt '{g.Snap.Prompt}', menu '{g.Snap.Menu?.Prompt}', msgs '{string.Join(" / ", g.Snap.Messages)}'";
        async Task EscIfAsked()
        {
            if (g.Snap.Prompt.Length == 0)
                return;
            await ctx.Key(Godot.Key.Escape);
            await g.NextSnap();
        }

        // ── the view ──
        int sent = g.Count;
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Right);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("spells: Hub → then Enter opens the Spells view", main.Spells.IsOpen() && !main.Hub.IsOpen() && main.Tabs.Selected() == HubTab.Spells);
        ctx.Check("spells: the rows are the spell list",
            main.Spells.RowLetters().SequenceEqual(book.Select(s => s.Letter)), string.Join(",", main.Spells.RowLetters()));
        await g.Quiet();
        ctx.Check("spells: opening it sent the Core nothing", g.Count == sent, $"{g.Count - sent} Snapshots");
        if (book.Count > 1)
        {
            await ctx.Key(Godot.Key.B);
            ctx.Check("spells: typing a letter selects its row", main.Spells.SelectedLetter() == "b", main.Spells.SelectedLetter());
            await ctx.Key(Godot.Key.Up);
            ctx.Check("spells: ↑ moves the row cursor", main.Spells.SelectedLetter() == "a", main.Spells.SelectedLetter());
        }
        else
        {
            string why = $"{book.Count} spells known, needs 2";
            ctx.Skip("spells: typing a letter selects its row", why);
            ctx.Skip("spells: ↑ moves the row cursor", why);
        }
        await ctx.Shot("spells_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Shot("spells_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.Pad(JoyButton.RightShoulder);
        ctx.Check("spells: RB moves on to the Map", main.MapScreen.IsOpen() && !main.Spells.IsOpen());
        await ctx.Pad(JoyButton.LeftShoulder);
        ctx.Check("spells: LB comes back to Spells", main.Spells.IsOpen() && !main.MapScreen.IsOpen());

        // ── Cast ──
        main.Spells.SelectLetter("a");
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("spells: Enter casts and closes the view", !main.Spells.IsOpen());
        await g.NextSnap();
        await ctx.WaitSeconds(0.3);
        ctx.Check("spells: Cast sent Z and picked force bolt: the Core asks for a direction, no Menu left",
            g.Snap.Prompt.Contains("direction") && g.Snap.Menu == null && !main.Menu.IsOpen() && !main.Spells.IsOpen(),
            $"prompt '{g.Snap.Prompt}', menu '{g.Snap.Menu?.Prompt}'");
        await EscIfAsked();

        main.OpenView(HubTab.Spells);
        ctx.Check("spells: (the view opens again)", main.Spells.IsOpen(), $"prompt '{g.Snap.Prompt}', menu '{g.Snap.Menu?.Prompt}', can {main.CanOpenHub()}");
        main.Spells.CastButton.EmitSignal(BaseButton.SignalName.Pressed);
        await g.NextSnap();
        await ctx.WaitSeconds(0.3);
        ctx.Check("spells: the Cast button casts the selected spell", Cast() && g.Snap.Menu == null && !main.Spells.IsOpen(), Said());
        await EscIfAsked();

        // ── prompt mode: the Core's own Z ──
        main.SendKey('Z');
        await g.NextSnap();
        ctx.Check("prompt: Z opens the Spells view in prompt mode, no dialog", main.Spells.Asking() && !main.Menu.IsOpen());
        ctx.Check("prompt: its title is the Core's question", main.Spells.Title().StartsWith("Choose which spell"), main.Spells.Title());
        ctx.Check("prompt: no title bar of views while the Core asks", main.Tabs.Selected() == null);
        await ctx.Key(Godot.Key.Tab);
        ctx.Check("prompt: Tab doesn't leave the question", main.Spells.Asking() && !main.Hub.IsOpen());
        await ctx.Shot("spells_prompt_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Shot("spells_prompt_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.Key(Godot.Key.Escape);
        await g.NextSnap();
        ctx.Check("prompt: Esc cancels and closes the view", !main.Spells.IsOpen() && main.CurrentSnapshot!.Menu == null,
            $"open {main.Spells.IsOpen()}, menu '{main.CurrentSnapshot!.Menu?.Prompt}', prompt '{g.Snap.Prompt}'");

        main.SendKey('Z');
        await g.NextSnap();
        await ctx.Key(Godot.Key.A);
        await g.NextSnap();
        ctx.Check("prompt: typing the letter answers", !main.Spells.IsOpen() && Cast() && g.Snap.Menu == null, Said());
        await EscIfAsked();

        // ── a long book scrolls: the header keeps over its columns ──
        var many = Enumerable.Range(0, 26).Select(i =>
            new SpellEntry(((char)('a' + i)).ToString(), $"spell {i}", 1 + i % 7, "attack", 5 * (1 + i % 7), (i * 7) % 100, "100%")).ToList();
        main.Spells.Apply(many);
        main.OpenView(HubTab.Spells);
        main.Spells.SelectLetter("z");
        await ctx.Settle();
        var (head, cell) = main.Spells.FailColumns("z");
        ctx.Check("spells: with a scrolling list the FAIL header stays over its column",
            head.HasArea() && Mathf.Abs(head.End.X - cell.End.X) < 1 && Mathf.Abs(head.Position.X - cell.Position.X) < 1, $"header {head} row {cell}");
        await ctx.Shot("spells_long_1600");
        main.CloseViews();

        await g.End();
    }

}
