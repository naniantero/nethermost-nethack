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
    /// <summary>
    /// On a phone (no key hint) the whole Hub fits the window, Character's icon to Main menu, `Edge` in,
    /// and each name sits close under its icon: a choice is its icon, lifted by NameLift, over one text line.
    /// </summary>
    private static async Task Phone(TestContext ctx, Main main)
    {
        var size = TestContext.PhoneSize;
        bool was = HudButton.KeysShown;
        try
        {
            HudButton.KeysShown = false;
            ctx.Root.Size = size;
            main.Hub.Open();
            await ctx.Settle();
            await ctx.Shot("hub_phone");
            foreach (var tab in System.Enum.GetValues<HubTab>())
            {
                var icon = main.Hub.ChoiceButton(tab).GetNode<TextureRect>("BareIcon");
                var pixels = icon.Texture.GetSize();
                ctx.Check($"hub: {tab} covers a 3× phone display",
                    pixels.X >= HudTheme.IconHub * 3 && pixels.Y >= HudTheme.IconHub * 3,
                    $"texture {pixels}");
            }
            Rect2 north = main.Hub.ChoiceButton(HubTab.Character).GetGlobalRect();
            Rect2 menu = main.Hub.MenuButton().GetGlobalRect();
            ctx.Check("hub: on a phone, Character to Main menu fits the window, Edge in",
                north.Position.Y >= HudTheme.Edge - 1 && menu.End.Y <= size.Y - HudTheme.Edge + 1, $"north {north} menu {menu}");
            Rect2 south = main.Hub.ChoiceButton(HubTab.Map).GetGlobalRect();
            ctx.Check("hub: phone menu sits at bottom right clear of Map",
                Mathf.Abs(menu.End.X - (size.X - HudTheme.Edge)) <= 1 &&
                Mathf.Abs(menu.End.Y - (size.Y - HudTheme.Edge)) <= 1 && !menu.Intersects(south), $"{menu} vs {south}");
            ctx.Check("hub: compass centred vertically", Mathf.Abs(north.Position.Y + south.End.Y - size.Y) <= 2);
            var name = main.Hub.ChoiceButton(HubTab.Character);
            float line = name.GetThemeFont("font").GetHeight(name.GetThemeFontSize("font_size"));
            ctx.Check("hub: a name sits close under its icon (the icon lifted by NameLift over one line)",
                Mathf.Abs(name.Size.Y - (HudTheme.IconHub + HubView.NameLift + line)) < 1, $"{name.Size.Y} vs {HudTheme.IconHub} + {HubView.NameLift} + {line}");
        }
        finally
        {
            HudButton.KeysShown = was;
            main.Hub.Open(); // the key hint back
        }
    }

    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("hub", ctx.Rt("test_runtime_hub"), TestContext.WideSize);
        if (g == null)
            return;
        var main = g.Main;

        // Esc while the Core asks a question cancels it, as in the terminal; the Hub stays shut.
        await ctx.Key(Godot.Key.D, ctrl: true);
        await g.Until(() => g.Snap.Prompt.Contains("direction"));
        await ctx.Key(Godot.Key.Escape);
        await g.Until(() => g.Snap.Prompt == "");
        ctx.Check("hub: Esc at the Core's \"In what direction?\" cancels it, no Hub",
            g.Snap.Prompt == "" && !main.Hub.IsOpen(), $"prompt \"{g.Snap.Prompt}\" hub {main.Hub.IsOpen()}");

        // Agent-tester issue 02: backing out of travel took two Esc presses. With the Map opened over travel's getpos
        // (Ctrl-M; the pad's Back), one Esc or Ⓑ leaves both, back on the game.
        foreach (bool pad in new[] { false, true })
        {
            string how = pad ? "Ⓑ" : "Esc";
            await ctx.Key(Godot.Key.Underscore, '_');
            await g.Until(() => main.Getpos.IsOpen() || main.Menu.IsOpen());
            if (main.Menu.IsOpen()) await ctx.Key(Godot.Key.Escape); // the first travel's help menu, once a game
            await g.Until(() => main.Getpos.IsOpen());
            if (pad) await ctx.Pad(JoyButton.Back);
            else await ctx.Key(Godot.Key.M, ctrl: true);
            ctx.Check($"hub: the Map opens over travel's getpos ({how})", main.MapScreen.IsOpen() && main.Getpos.IsOpen(),
                $"map {main.MapScreen.IsOpen()} getpos {main.Getpos.IsOpen()}");
            if (pad) await ctx.Pad(JoyButton.B);
            else await ctx.Key(Godot.Key.Escape);
            await g.Until(() => !main.Getpos.IsOpen());
            ctx.Check($"hub: one {how} on the Map over getpos closes the Map and cancels getpos (issue 02)",
                !main.MapScreen.IsOpen() && !main.Getpos.IsOpen() && g.Snap.Prompt == "" && !main.Hub.IsOpen(),
                $"map {main.MapScreen.IsOpen()} getpos {main.Getpos.IsOpen()} prompt '{g.Snap.Prompt}' hub {main.Hub.IsOpen()}");
            for (int i = 0; i < 3 && (main.Getpos.IsOpen() || main.MapScreen.IsOpen()); i++) await ctx.Key(Godot.Key.Escape);
            await g.Until(() => !main.Getpos.IsOpen() && !main.MapScreen.IsOpen());
            if (main.Hub.IsOpen()) await ctx.Key(Godot.Key.Escape);
        }

        // ── the Hub ──
        int sent = g.Count;
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("hub: Esc on the map opens the Hub", main.Hub.IsOpen() && !main.Settings.IsOpen());
        await ctx.Shot("hub_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Shot("hub_1280");
        await Phone(ctx, main);
        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("hub: Esc closes it", !main.Hub.IsOpen() && !main.Settings.IsOpen());
        await ctx.Pad(JoyButton.Start);
        ctx.Check("hub: pad Start opens it", main.Hub.IsOpen());
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.DpadDown);
        ctx.Check("hub: D-pad ↓ ↓ reaches Main menu at bottom right", main.Hub.MenuLit());
        await ctx.Shot("hub_menu_1600");
        await ctx.Pad(JoyButton.DpadLeft);
        ctx.Check("hub: ← from Main menu lights Items", !main.Hub.MenuLit() && main.Hub.Highlighted() == HubTab.Items);
        await ctx.Pad(JoyButton.B);
        ctx.Check("hub: B closes it", !main.Hub.IsOpen());
        TestContext.UseKeys();
        main.HubButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("hub: the Hub button opens it", main.Hub.IsOpen());
        await g.Quiet();
        ctx.Check("hub: opening the Hub sent the Core nothing", g.Count == sent, $"{g.Count - sent} Snapshots");
        ctx.Check("hub: every choice can be picked", !main.Hub.ChoiceButton(HubTab.Spells).Disabled);

        await ctx.Key(Godot.Key.Down);
        ctx.Check("hub: a direction only highlights", main.Hub.IsOpen() && main.Hub.Highlighted() == HubTab.Map && !main.MapScreen.IsOpen());
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("hub: it opens with Items lit every time, not the last lit (agent-tester issue 98)",
            main.Hub.IsOpen() && main.Hub.Highlighted() == HubTab.Items, $"{main.Hub.Highlighted()}");
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Right);
        await ctx.Shot("hub_spells_1600");
        await ctx.Key(Godot.Key.Left);
        ctx.Check("hub: ← highlights Items", main.Hub.Highlighted() == HubTab.Items);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("hub: Enter opens the highlighted view and closes the Hub", main.Items.IsOpen() && !main.Hub.IsOpen());
        ctx.Check("hub: the title bar shows with Items selected", main.Tabs.Selected() == HubTab.Items);
        ctx.Check("views: the open tab has the Hub's mark (glow, line, pip), no left bar",
            HudButton.Marked(main.Tabs.Tab(HubTab.Items)) && !HudButton.Marked(main.Tabs.Tab(HubTab.Spells))
            && main.Tabs.Tab(HubTab.Items).GetThemeStylebox("normal") is StyleBoxFlat { BorderWidthLeft: 0 });

        // ── the Items view ──
        var letters = g.Snap.Invent.Select(i => i.Letter).OrderBy(l => l).ToArray();
        ctx.Check("items: the rows are the pack",
            main.Items.RowLetters().OrderBy(l => l).SequenceEqual(letters), string.Join(",", main.Items.RowLetters()));
        ctx.Check("items: the class tabs are All and the classes carried",
            main.Items.Classes()[0] == ItemClassTab.All && main.Items.Classes().Count == ItemsList.Classes(g.Snap.Invent).Count);
        await ctx.Key(Godot.Key.C);
        ctx.Check("items: typing a letter selects its row", main.Items.SelectedLetter() == "c", main.Items.SelectedLetter());
        await ctx.Key(Godot.Key.Bracketright, ']');
        ctx.Check("items: ] steps to the next class", main.Items.Class() == main.Items.Classes()[1], main.Items.Class().ToString());
        ctx.Check("items: a class lists only its own",
            main.Items.RowLetters().All(l => ItemsList.ClassOf(g.Snap.Invent.First(i => i.Letter == l).ItemClass) == main.Items.Class()));
        await ctx.Key(Godot.Key.Bracketleft, '[');
        ctx.Check("items: [ steps back to All", main.Items.Class() == ItemClassTab.All);
        await ctx.Shot("items_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Shot("items_1280");
        ctx.Root.Size = new Vector2I(1600, 900);

        await Sideways("Items", () => main.Items.IsOpen());
        main.Items.SetClass(ItemClassTab.All);
        ctx.Check("items: the keys start on the rows", !main.Items.ClassesFocused());
        await ctx.Key(Godot.Key.Down);
        var keyRow = main.Items.Row(main.Items.SelectedLetter())!;
        ctx.Check("items: on the rows the keys' cursor frames the selected row, over its mark",
            HudButton.HasCursor(keyRow) && HudButton.Marked(keyRow));
        await ctx.Key(Godot.Key.Left);
        ctx.Check("items: ← from the rows goes to the class tabs", main.Items.ClassesFocused() && main.Items.Class() == ItemClassTab.All);
        ctx.Check("items: on the tabs the selected row keeps its mark, no cursor", !HudButton.HasCursor(keyRow) && HudButton.Marked(keyRow));
        ctx.Check("items: the cursor on the open tab: its frame and the mark's glow, no line or pip under the frame",
            HudButton.HasCursor(main.Items.ClassTab(ItemClassTab.All)) && HudButton.Marked(main.Items.ClassTab(ItemClassTab.All))
            && !HudButton.MarkLineShown(main.Items.ClassTab(ItemClassTab.All)));
        await ctx.Key(Godot.Key.Down);
        ctx.Check("items: ↓ on the tabs opens the next class", main.Items.ClassesFocused() && main.Items.Class() == main.Items.Classes()[1],
            main.Items.Class().ToString());
        await ctx.Shot("items_classes_1600");
        await ctx.Key(Godot.Key.Up);
        ctx.Check("items: ↑ goes back to All", main.Items.Class() == ItemClassTab.All);
        await ctx.Key(Godot.Key.Up);
        ctx.Check("items: ↑ on the first tab stays (no wrap)", main.Items.Class() == ItemClassTab.All);
        await ctx.Key(Godot.Key.Right);
        ctx.Check("items: → goes back to the rows", !main.Items.ClassesFocused() && !main.Items.VerbsFocused());
        await ctx.Key(Godot.Key.Left);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("items: Esc on the tabs goes back to the rows, the view stays", main.Items.IsOpen() && !main.Items.ClassesFocused());
        await ctx.Key(Godot.Key.Left);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("items: Enter on the tabs goes back to the rows", main.Items.IsOpen() && !main.Items.ClassesFocused() && !main.Items.VerbsFocused());

        // ← → (and ↑ ↓) inside a view stay in it: they never close it or walk the Hero behind it.
        async Task Sideways(string view, System.Func<bool> open)
        {
            var hero = g.Snap.Hero;
            foreach (var k in new[] { Godot.Key.Left, Godot.Key.Right, Godot.Key.Up, Godot.Key.Down })
                await ctx.Key(k);
            await g.Quiet();
            ctx.Check($"views: the arrows keep the {view} view open", open(), view);
            ctx.Check($"views: the arrows in the {view} view don't walk the Hero", g.Snap.Hero == hero, $"{hero} -> {g.Snap.Hero}");
        }

        // ── views step with Tab and LB/RB ──
        await ctx.Key(Godot.Key.Tab);
        await g.NextSnap();
        ctx.Check("views: Tab moves on to Character", main.Sheet.IsOpen() && !main.Items.IsOpen() && main.Tabs.Selected() == HubTab.Character);
        await Sideways("Character", () => main.Sheet.IsOpen());
        await ctx.Shot("character_1600");
        int beforeY = g.Count;
        await ctx.Pad(JoyButton.Y);
        await g.Quiet();
        ctx.Check("views: pad Y does nothing in the Character view (no search)", main.Sheet.IsOpen() && g.Count == beforeY, $"{g.Count - beforeY} Snapshots");
        await ctx.Key(Godot.Key.Tab);
        ctx.Check("views: Tab moves on to Spells", main.Spells.IsOpen() && !main.Sheet.IsOpen() && main.Tabs.Selected() == HubTab.Spells);
        await Sideways("Spells", () => main.Spells.IsOpen());
        ctx.Check("views: a hero without spells sees the empty Spells view",
            main.Spells.RowLetters().Length == 0 && main.Spells.EmptyLine() != "",
            $"{main.Spells.RowLetters().Length} rows, '{main.Spells.EmptyLine()}'");
        await ctx.Shot("spells_empty_1600");
        await ctx.Pad(JoyButton.X);
        ctx.Check("views: pad X does nothing in a view", main.Spells.IsOpen() && main.Here.OtherOpen() == false);
        await ctx.Key(Godot.Key.Tab);
        ctx.Check("views: Tab moves on to the Map", main.MapScreen.IsOpen() && !main.Spells.IsOpen() && main.Tabs.Selected() == HubTab.Map);
        await Sideways("Map", () => main.MapScreen.IsOpen());
        await ctx.Shot("map_1600");
        await ctx.Pad(JoyButton.RightShoulder);
        ctx.Check("views: RB wraps round to Items", main.Items.IsOpen() && !main.MapScreen.IsOpen());
        await ctx.Pad(JoyButton.LeftShoulder);
        ctx.Check("views: LB goes back to the Map", main.MapScreen.IsOpen() && !main.Items.IsOpen());
        main.Tabs.Tab(HubTab.Items).EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("views: a click on a tab opens that view", main.Items.IsOpen() && !main.MapScreen.IsOpen());
        TestContext.UseKeys();
        main.Tabs.CloseButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("views: the bar's Close goes back to the game (touch)", !main.Items.IsOpen() && !main.Hub.IsOpen());
        main.OpenView(HubTab.Items);
        await ctx.Key(Godot.Key.X, ctrl: true);
        ctx.Check("views: Ctrl-X in the Items view opens Character", !main.Items.IsOpen());
        await g.NextSnap();
        ctx.Check("views: (the sheet came)", main.Sheet.IsOpen());
        main.OpenView(HubTab.Items);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("views: Esc goes back to the game, not to the Hub", !main.Items.IsOpen() && !main.Hub.IsOpen() && main.Tabs.Selected() == null);

        // ── a verb ──
        await ctx.Key(Godot.Key.I);
        ctx.Check("items: i opens the Items view", main.Items.IsOpen() && !main.Menu.IsOpen());
        await ctx.Key(Godot.Key.A);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("items: Enter moves to the selected item's verbs", main.Items.VerbsFocused() && main.Items.VerbLabels()[0] == "Unwield",
            string.Join("|", main.Items.VerbLabels()));
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("items: Esc on the verbs goes back to the rows", main.Items.IsOpen() && !main.Items.VerbsFocused());
        await ctx.Key(Godot.Key.W);
        ctx.Check("items: on the rows, a verb's keycap (w) runs it at once and closes the view", !main.Items.IsOpen());
        await g.NextSnap();
        ctx.Check("items: the verb reached the Core", g.Snap.Invent.Any(it => it.Letter == "a" && it.Slot == ""));

        // ── prompt mode ──
        main.SendKey('w');
        await g.NextSnap();
        ctx.Check("prompt: w opens the Items view in prompt mode, no dialog", main.Items.Asking() && !main.Menu.IsOpen());
        ctx.Check("prompt: its title is the Core's question", main.Items.Title().StartsWith("What do you want to wield"), main.Items.Title());
        ctx.Check("prompt: the cursor starts on the first offered item, not on bare hands",
            main.Items.SelectedLetter() != "-" && main.Items.RowLit(main.Items.SelectedLetter()), main.Items.SelectedLetter());
        ctx.Check("prompt: bare hands is a row at the top", main.Items.RowLetters()[0] == "-", string.Join(",", main.Items.RowLetters()));
        ctx.Check("prompt: the dagger is lit, the shield dimmed", main.Items.RowLit("b") && !main.Items.RowLit("c"));
        var order = main.Items.RowLetters().ToList();
        ctx.Check("prompt: offered items come before the dimmed ones", order.IndexOf("b") < order.IndexOf("c"));
        ctx.Check("prompt: no title bar of views while the Core asks", main.Tabs.Selected() == null);
        await ctx.Key(Godot.Key.Tab);
        ctx.Check("prompt: Tab doesn't leave the question", main.Items.Asking() && !main.Hub.IsOpen());
        await ctx.Shot("prompt_1600");
        ctx.Root.Size = new Vector2I(1280, 800);
        await ctx.Shot("prompt_1280");
        ctx.Root.Size = new Vector2I(1600, 900);
        await ctx.Key(Godot.Key.Escape);
        await g.NextSnap();
        ctx.Check("prompt: Esc cancels and closes the view", !main.Items.IsOpen() && main.CurrentSnapshot!.Menu == null);

        main.SendKey('w');
        await g.NextSnap();
        main.Items.ActivateLetter("c");
        await g.NextSnap();
        await ctx.WaitSeconds(0.3);
        ctx.Check("prompt: picking the dimmed shield goes through list everything, no list left open",
            !main.Items.IsOpen() && g.Snap.Menu == null && !main.Menu.IsOpen(), g.Snap.Menu?.Prompt ?? "");
        if (g.Snap.Prompt.Length > 0)
        {
            await ctx.Key(Godot.Key.Escape);
            await g.NextSnap();
        }

        main.SendKey('w');
        await g.NextSnap();
        await ctx.Key(Godot.Key.B);
        await g.NextSnap();
        var dagger = g.Snap.Invent.FirstOrDefault(it => it.Letter == "b");
        ctx.Check("prompt: typing the letter answers", dagger?.Slot == SlotId.Weapon && !main.Items.IsOpen(), dagger?.Name ?? "-");

        await g.End();
    }

}
