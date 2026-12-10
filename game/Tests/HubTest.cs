using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Hub and its views with the real Core: each input opens the Hub and sends the Core nothing; a
/// direction only highlights, A/Enter opens; the views step with Tab / LB/RB; the Items view lists the
/// pack, a letter selects, a verb sends the Core's keys and closes the view. Prompt mode: "What do you
/// want to wield?" opens the Items view lit and dimmed, a letter or a pick answers, Esc cancels.
/// The Spells view with a caster: SpellsTest.
/// With HUB_SHOTS set to a folder (and a window), saves screenshots at 1280×800 and 1600×900.
/// </summary>
public static class HubTest
{
    private const string Rt = "user://test_runtime_hub";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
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
        ctx.Check("hub: Core starts", count > 0 && snap != null);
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

        // ── the Hub ──
        int sent = count;
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("hub: Esc on the map opens the Hub", main.Hub.IsOpen() && !main.Settings.IsOpen());
        await Shot(ctx, "hub_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await Shot(ctx, "hub_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("hub: Esc closes it", !main.Hub.IsOpen() && !main.Settings.IsOpen());
        await Pad(ctx, JoyButton.Start);
        ctx.Check("hub: pad Start opens it", main.Hub.IsOpen());
        await Pad(ctx, JoyButton.DpadDown);
        await Pad(ctx, JoyButton.DpadDown);
        ctx.Check("hub: D-pad ↓ ↓ reaches Main menu under the rose", main.Hub.MenuLit());
        await Shot(ctx, "hub_menu_1600");
        await Pad(ctx, JoyButton.DpadLeft);
        ctx.Check("hub: ← from Main menu lights Items", !main.Hub.MenuLit() && main.Hub.Highlighted() == HubTab.Items);
        await Pad(ctx, JoyButton.B);
        ctx.Check("hub: B closes it", !main.Hub.IsOpen());
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });
        main.HubButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("hub: the Hub button opens it", main.Hub.IsOpen());
        await ctx.WaitSeconds(0.3);
        ctx.Check("hub: opening the Hub sent the Core nothing", count == sent, $"{count - sent} Snapshots");
        ctx.Check("hub: every choice can be picked", !main.Hub.ChoiceButton(HubTab.Spells).Disabled);

        await Key(ctx, Godot.Key.Down);
        ctx.Check("hub: a direction only highlights", main.Hub.IsOpen() && main.Hub.Highlighted() == HubTab.Map && !main.MapScreen.IsOpen());
        await Key(ctx, Godot.Key.Right);
        await Shot(ctx, "hub_spells_1600");
        await Key(ctx, Godot.Key.Left);
        ctx.Check("hub: ← highlights Items", main.Hub.Highlighted() == HubTab.Items);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("hub: Enter opens the highlighted view and closes the Hub", main.Items.IsOpen() && !main.Hub.IsOpen());
        ctx.Check("hub: the title bar shows with Items selected", main.Tabs.Selected() == HubTab.Items);
        ctx.Check("views: the open tab has the Hub's mark (glow, line, pip), no left bar",
            HudButton.Marked(main.Tabs.Tab(HubTab.Items)) && !HudButton.Marked(main.Tabs.Tab(HubTab.Spells))
            && main.Tabs.Tab(HubTab.Items).GetThemeStylebox("normal") is StyleBoxFlat { BorderWidthLeft: 0 });

        // ── the Items view ──
        var letters = snap.Invent.Select(i => i.Letter).OrderBy(l => l).ToArray();
        ctx.Check("items: the rows are the pack",
            main.Items.RowLetters().OrderBy(l => l).SequenceEqual(letters), string.Join(",", main.Items.RowLetters()));
        ctx.Check("items: the class tabs are All and the classes carried",
            main.Items.Classes()[0] == ItemClassTab.All && main.Items.Classes().Count == ItemsList.Classes(snap.Invent).Count);
        await Key(ctx, Godot.Key.C);
        ctx.Check("items: typing a letter selects its row", main.Items.SelectedLetter() == "c", main.Items.SelectedLetter());
        await Key(ctx, Godot.Key.Bracketright, ']');
        ctx.Check("items: ] steps to the next class", main.Items.Class() == main.Items.Classes()[1], main.Items.Class().ToString());
        ctx.Check("items: a class lists only its own",
            main.Items.RowLetters().All(l => ItemsList.ClassOf(snap.Invent.First(i => i.Letter == l).ItemClass) == main.Items.Class()));
        await Key(ctx, Godot.Key.Bracketleft, '[');
        ctx.Check("items: [ steps back to All", main.Items.Class() == ItemClassTab.All);
        await Shot(ctx, "items_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await Shot(ctx, "items_1280");
        ctx.Root.Size = new Vector2I(1600, 900);

        await Sideways("Items", () => main.Items.IsOpen());
        main.Items.SetClass(ItemClassTab.All);
        ctx.Check("items: the keys start on the rows", !main.Items.ClassesFocused());
        await Key(ctx, Godot.Key.Down);
        var keyRow = main.Items.Row(main.Items.SelectedLetter())!;
        ctx.Check("items: on the rows the keys' cursor frames the selected row, over its mark",
            HudButton.HasCursor(keyRow) && HudButton.Marked(keyRow));
        await Key(ctx, Godot.Key.Left);
        ctx.Check("items: ← from the rows goes to the class tabs", main.Items.ClassesFocused() && main.Items.Class() == ItemClassTab.All);
        ctx.Check("items: on the tabs the selected row keeps its mark, no cursor", !HudButton.HasCursor(keyRow) && HudButton.Marked(keyRow));
        ctx.Check("items: the cursor on the open tab: its frame and the mark's glow, no line or pip under the frame",
            HudButton.HasCursor(main.Items.ClassTab(ItemClassTab.All)) && HudButton.Marked(main.Items.ClassTab(ItemClassTab.All))
            && !HudButton.MarkLineShown(main.Items.ClassTab(ItemClassTab.All)));
        await Key(ctx, Godot.Key.Down);
        ctx.Check("items: ↓ on the tabs opens the next class", main.Items.ClassesFocused() && main.Items.Class() == main.Items.Classes()[1],
            main.Items.Class().ToString());
        await Shot(ctx, "items_classes_1600");
        await Key(ctx, Godot.Key.Up);
        ctx.Check("items: ↑ goes back to All", main.Items.Class() == ItemClassTab.All);
        await Key(ctx, Godot.Key.Up);
        ctx.Check("items: ↑ on the first tab stays (no wrap)", main.Items.Class() == ItemClassTab.All);
        await Key(ctx, Godot.Key.Right);
        ctx.Check("items: → goes back to the rows", !main.Items.ClassesFocused() && !main.Items.VerbsFocused());
        await Key(ctx, Godot.Key.Left);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("items: Esc on the tabs goes back to the rows, the view stays", main.Items.IsOpen() && !main.Items.ClassesFocused());
        await Key(ctx, Godot.Key.Left);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("items: Enter on the tabs goes back to the rows", main.Items.IsOpen() && !main.Items.ClassesFocused() && !main.Items.VerbsFocused());

        // ← → (and ↑ ↓) inside a view stay in it: they never close it or walk the Hero behind it.
        async Task Sideways(string view, System.Func<bool> open)
        {
            var hero = snap!.Hero;
            foreach (var k in new[] { Godot.Key.Left, Godot.Key.Right, Godot.Key.Up, Godot.Key.Down })
                await Key(ctx, k);
            await ctx.WaitSeconds(0.3);
            ctx.Check($"views: the arrows keep the {view} view open", open(), view);
            ctx.Check($"views: the arrows in the {view} view don't walk the Hero", snap!.Hero == hero, $"{hero} -> {snap!.Hero}");
        }

        // ── views step with Tab and LB/RB ──
        await Key(ctx, Godot.Key.Tab);
        await NextSnap();
        ctx.Check("views: Tab moves on to Character", main.Sheet.IsOpen() && !main.Items.IsOpen() && main.Tabs.Selected() == HubTab.Character);
        await Sideways("Character", () => main.Sheet.IsOpen());
        await Shot(ctx, "character_1600");
        int beforeY = count;
        await Pad(ctx, JoyButton.Y);
        await ctx.WaitSeconds(0.3);
        ctx.Check("views: pad Y does nothing in the Character view (no search)", main.Sheet.IsOpen() && count == beforeY, $"{count - beforeY} Snapshots");
        await Key(ctx, Godot.Key.Tab);
        ctx.Check("views: Tab moves on to Spells", main.Spells.IsOpen() && !main.Sheet.IsOpen() && main.Tabs.Selected() == HubTab.Spells);
        await Sideways("Spells", () => main.Spells.IsOpen());
        ctx.Check("views: a hero without spells sees the empty Spells view",
            main.Spells.RowLetters().Length == 0 && main.Spells.EmptyLine() != "",
            $"{main.Spells.RowLetters().Length} rows, '{main.Spells.EmptyLine()}'");
        await Shot(ctx, "spells_empty_1600");
        await Pad(ctx, JoyButton.X);
        ctx.Check("views: pad X does nothing in a view", main.Spells.IsOpen() && main.Here.OtherOpen() == false);
        await Key(ctx, Godot.Key.Tab);
        ctx.Check("views: Tab moves on to the Map", main.MapScreen.IsOpen() && !main.Spells.IsOpen() && main.Tabs.Selected() == HubTab.Map);
        await Sideways("Map", () => main.MapScreen.IsOpen());
        await Shot(ctx, "map_1600");
        await Pad(ctx, JoyButton.RightShoulder);
        ctx.Check("views: RB wraps round to Items", main.Items.IsOpen() && !main.MapScreen.IsOpen());
        await Pad(ctx, JoyButton.LeftShoulder);
        ctx.Check("views: LB goes back to the Map", main.MapScreen.IsOpen() && !main.Items.IsOpen());
        main.Tabs.Tab(HubTab.Items).EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("views: a click on a tab opens that view", main.Items.IsOpen() && !main.MapScreen.IsOpen());
        HudButton.NoteDevice(new InputEventKey { Pressed = true, Keycode = Godot.Key.Shift });
        main.Tabs.CloseButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("views: the bar's Close goes back to the game (touch)", !main.Items.IsOpen() && !main.Hub.IsOpen());
        main.OpenView(HubTab.Items);
        await Key(ctx, Godot.Key.X, '\u0018');
        ctx.Check("views: Ctrl-X in the Items view opens Character", !main.Items.IsOpen());
        await NextSnap();
        ctx.Check("views: (the sheet came)", main.Sheet.IsOpen());
        main.OpenView(HubTab.Items);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("views: Esc goes back to the game, not to the Hub", !main.Items.IsOpen() && !main.Hub.IsOpen() && main.Tabs.Selected() == null);

        // ── a verb ──
        await Key(ctx, Godot.Key.I);
        ctx.Check("items: i opens the Items view", main.Items.IsOpen() && !main.Menu.IsOpen());
        await Key(ctx, Godot.Key.A);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("items: Enter moves to the selected item's verbs", main.Items.VerbsFocused() && main.Items.VerbLabels()[0] == "Unwield",
            string.Join("|", main.Items.VerbLabels()));
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("items: Esc on the verbs goes back to the rows", main.Items.IsOpen() && !main.Items.VerbsFocused());
        await Key(ctx, Godot.Key.W);
        ctx.Check("items: on the rows, a verb's keycap (w) runs it at once and closes the view", !main.Items.IsOpen());
        await NextSnap();
        ctx.Check("items: the verb reached the Core", snap!.Invent.Any(it => it.Letter == "a" && it.Slot == ""));

        // ── prompt mode ──
        main.SendKey('w');
        await NextSnap();
        ctx.Check("prompt: w opens the Items view in prompt mode, no dialog", main.Items.Asking() && !main.Menu.IsOpen());
        ctx.Check("prompt: its title is the Core's question", main.Items.Title().StartsWith("What do you want to wield"), main.Items.Title());
        ctx.Check("prompt: the cursor starts on the first offered item, not on bare hands",
            main.Items.SelectedLetter() != "-" && main.Items.RowLit(main.Items.SelectedLetter()), main.Items.SelectedLetter());
        ctx.Check("prompt: bare hands is a row at the top", main.Items.RowLetters()[0] == "-", string.Join(",", main.Items.RowLetters()));
        ctx.Check("prompt: the dagger is lit, the shield dimmed", main.Items.RowLit("b") && !main.Items.RowLit("c"));
        var order = main.Items.RowLetters().ToList();
        ctx.Check("prompt: offered items come before the dimmed ones", order.IndexOf("b") < order.IndexOf("c"));
        ctx.Check("prompt: no title bar of views while the Core asks", main.Tabs.Selected() == null);
        await Key(ctx, Godot.Key.Tab);
        ctx.Check("prompt: Tab doesn't leave the question", main.Items.Asking() && !main.Hub.IsOpen());
        await Shot(ctx, "prompt_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await Shot(ctx, "prompt_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await Key(ctx, Godot.Key.Escape);
        await NextSnap();
        ctx.Check("prompt: Esc cancels and closes the view", !main.Items.IsOpen() && main.CurrentSnapshot!.Menu == null);

        main.SendKey('w');
        await NextSnap();
        main.Items.ActivateLetter("c");
        await NextSnap();
        await ctx.WaitSeconds(0.3);
        ctx.Check("prompt: picking the dimmed shield goes through list everything, no list left open",
            !main.Items.IsOpen() && snap!.Menu == null && !main.Menu.IsOpen(), snap!.Menu?.Prompt ?? "");
        if (snap!.Prompt.Length > 0)
        {
            await Key(ctx, Godot.Key.Escape);
            await NextSnap();
        }

        main.SendKey('w');
        await NextSnap();
        await Key(ctx, Godot.Key.B);
        await NextSnap();
        var dagger = snap!.Invent.FirstOrDefault(it => it.Letter == "b");
        ctx.Check("prompt: typing the letter answers", dagger?.Slot == "weapon" && !main.Items.IsOpen(), dagger?.Name ?? "-");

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
