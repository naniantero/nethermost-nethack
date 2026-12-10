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
    private const string Rt = "user://test_runtime_spells";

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
        ctx.Check("spells: Core starts", count > 0 && snap != null);
        if (snap == null)
        {
            main.QueueFree();
            return;
        }
        var book = snap.Spells.ToList();
        ctx.Check("spells: the Wizard knows force bolt", book.Any(s => s.Name == "force bolt"), string.Join(",", book.Select(s => s.Name)));
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });

        async Task NextSnap()
        {
            int before = count;
            ulong until = Time.GetTicksMsec() + 4000;
            while ((count == before || snap!.Step || main.IsStepping()) && Time.GetTicksMsec() < until)
                await ctx.WaitFrame();
            await ctx.WaitSeconds(0.1);
        }

        // Casting spends Pw even when the direction is cancelled: after the first, the Core may say
        // "You don't have enough energy" instead of asking. Either way Z and the pick reached it.
        bool Cast() => snap!.Prompt.Contains("direction") || snap.Messages.Any(m => m.Contains("enough energy"));
        string Said() => $"prompt '{snap!.Prompt}', menu '{snap.Menu?.Prompt}', msgs '{string.Join(" / ", snap.Messages)}'";
        async Task EscIfAsked()
        {
            if (snap!.Prompt.Length == 0)
                return;
            await Key(ctx, Godot.Key.Escape);
            await NextSnap();
        }

        // ── the view ──
        int sent = count;
        await Key(ctx, Godot.Key.Escape);
        await Key(ctx, Godot.Key.Right);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("spells: Hub → then Enter opens the Spells view", main.Spells.IsOpen() && !main.Hub.IsOpen() && main.Tabs.Selected() == HubTab.Spells);
        ctx.Check("spells: the rows are the spell list",
            main.Spells.RowLetters().SequenceEqual(book.Select(s => s.Letter)), string.Join(",", main.Spells.RowLetters()));
        await ctx.WaitSeconds(0.3);
        ctx.Check("spells: opening it sent the Core nothing", count == sent, $"{count - sent} Snapshots");
        if (book.Count > 1)
        {
            await Key(ctx, Godot.Key.B);
            ctx.Check("spells: typing a letter selects its row", main.Spells.SelectedLetter() == "b", main.Spells.SelectedLetter());
            await Key(ctx, Godot.Key.Up);
            ctx.Check("spells: ↑ moves the row cursor", main.Spells.SelectedLetter() == "a", main.Spells.SelectedLetter());
        }
        else
        {
            string why = $"{book.Count} spells known, needs 2";
            ctx.Skip("spells: typing a letter selects its row", why);
            ctx.Skip("spells: ↑ moves the row cursor", why);
        }
        await Shot(ctx, "spells_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await Shot(ctx, "spells_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await Pad(ctx, JoyButton.RightShoulder);
        ctx.Check("spells: RB moves on to the Map", main.MapScreen.IsOpen() && !main.Spells.IsOpen());
        await Pad(ctx, JoyButton.LeftShoulder);
        ctx.Check("spells: LB comes back to Spells", main.Spells.IsOpen() && !main.MapScreen.IsOpen());

        // ── Cast ──
        main.Spells.SelectLetter("a");
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("spells: Enter casts and closes the view", !main.Spells.IsOpen());
        await NextSnap();
        await ctx.WaitSeconds(0.3);
        ctx.Check("spells: Cast sent Z and picked force bolt: the Core asks for a direction, no Menu left",
            snap!.Prompt.Contains("direction") && snap.Menu == null && !main.Menu.IsOpen() && !main.Spells.IsOpen(),
            $"prompt '{snap.Prompt}', menu '{snap.Menu?.Prompt}'");
        await EscIfAsked();

        main.OpenView(HubTab.Spells);
        ctx.Check("spells: (the view opens again)", main.Spells.IsOpen(), $"prompt '{snap!.Prompt}', menu '{snap.Menu?.Prompt}', can {main.CanOpenHub()}");
        main.Spells.CastButton.EmitSignal(BaseButton.SignalName.Pressed);
        await NextSnap();
        await ctx.WaitSeconds(0.3);
        ctx.Check("spells: the Cast button casts the selected spell", Cast() && snap!.Menu == null && !main.Spells.IsOpen(), Said());
        await EscIfAsked();

        // ── prompt mode: the Core's own Z ──
        main.SendKey('Z');
        await NextSnap();
        ctx.Check("prompt: Z opens the Spells view in prompt mode, no dialog", main.Spells.Asking() && !main.Menu.IsOpen());
        ctx.Check("prompt: its title is the Core's question", main.Spells.Title().StartsWith("Choose which spell"), main.Spells.Title());
        ctx.Check("prompt: no title bar of views while the Core asks", main.Tabs.Selected() == null);
        await Key(ctx, Godot.Key.Tab);
        ctx.Check("prompt: Tab doesn't leave the question", main.Spells.Asking() && !main.Hub.IsOpen());
        await Shot(ctx, "spells_prompt_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await Shot(ctx, "spells_prompt_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await Key(ctx, Godot.Key.Escape);
        await NextSnap();
        ctx.Check("prompt: Esc cancels and closes the view", !main.Spells.IsOpen() && main.CurrentSnapshot!.Menu == null,
            $"open {main.Spells.IsOpen()}, menu '{main.CurrentSnapshot!.Menu?.Prompt}', prompt '{snap!.Prompt}'");

        main.SendKey('Z');
        await NextSnap();
        await Key(ctx, Godot.Key.A);
        await NextSnap();
        ctx.Check("prompt: typing the letter answers", !main.Spells.IsOpen() && Cast() && snap!.Menu == null, Said());
        await EscIfAsked();

        // ── a long book scrolls: the header keeps over its columns ──
        var many = Enumerable.Range(0, 26).Select(i =>
            new SpellEntry(((char)('a' + i)).ToString(), $"spell {i}", 1 + i % 7, "attack", 5 * (1 + i % 7), (i * 7) % 100, "100%")).ToList();
        main.Spells.Apply(many);
        main.OpenView(HubTab.Spells);
        main.Spells.SelectLetter("z");
        for (int i = 0; i < 4; i++)
            await ctx.WaitFrame();
        var (head, cell) = main.Spells.FailColumns("z");
        ctx.Check("spells: with a scrolling list the FAIL header stays over its column",
            head.HasArea() && Mathf.Abs(head.End.X - cell.End.X) < 1 && Mathf.Abs(head.Position.X - cell.Position.X) < 1, $"header {head} row {cell}");
        await Shot(ctx, "spells_long_1600");
        main.CloseViews();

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
