using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Newcomer hints end to end with the real Core: the start card shows on a fresh file, A closes it,
/// "No more hints" is saved, and a restarted game reads the saved file.
/// </summary>
public static class HintsTest
{

    public static async Task Run(TestContext ctx)
    {
        string rt = ctx.Rt("test_runtime_hints"), hints = ctx.RunFile("test_hints");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(hints));

        var g = await ctx.StartGame("hints", rt, TestContext.WideSize, m => m.HintsPath = hints);
        if (g == null)
            return;
        var main = g.Main;
        ctx.Check("hints: the start card shows on a fresh file", main.Hints.ShownId() == "start", main.Hints.ShownId());
        await ctx.Settle();
        Rect2 card = main.Hints.CardRect(), herePanel = main.Here.GetGlobalRect(), vit = main.Vitals.GetGlobalRect();
        ctx.Check("hints: the start card (about nothing on the map) is a banner PanelGap over the Here panel, the vitals under it",
            main.Here.Visible && Mathf.Abs(card.GetCenter().X - ctx.Root.Size.X / 2.0f) < 1 && Mathf.Abs(herePanel.Position.Y - card.End.Y - HudTheme.PanelGap) < 1
                && Mathf.Abs(vit.Position.Y - herePanel.End.Y - HudTheme.PanelGap) < 1,
            $"card {card} here {herePanel} vitals {vit}");
        await ctx.Shot("hint_banner_1600");

        main.Here.OpenOther(new[] { new CommandEntry("Search") }, false);
        await ctx.Settle();
        ctx.Check("hints: the banner gives way while Other… is open, the card still waiting",
            main.Hints.CardRect() == new Rect2() && main.Hints.BannerHeight() == 0 && main.Hints.ShownId() == "start");
        main.Here.CloseOther();
        await ctx.Settle();
        ctx.Check("hints: closing Other… brings the banner back over the Here panel",
            main.Hints.CardRect().HasArea() && Mathf.Abs(main.Here.GetGlobalRect().Position.Y - main.Hints.CardRect().End.Y - HudTheme.PanelGap) < 1,
            $"card {main.Hints.CardRect()} here {main.Here.GetGlobalRect()}");

        await ctx.Pad(JoyButton.A);
        ctx.Check("hints: A on the map closes the card (Got it)", main.Hints.ShownId() == "", main.Hints.ShownId());
        ctx.Check("hints: A on the card does not open the Command ring", !main.Ring.IsOpen());

        // Issue 82: a card's Action (the low-HP card's Pray) is a button; Ⓧ runs it, and NetHack's own question follows.
        main.Hints.Show(new NewcomerHint("test_action", "Hurt", "pad words", "key words", "touch words", null, Commands.Pray));
        await ctx.WaitFrame();
        ctx.Check("hints: a card's Action shows as a button", main.Hints.ActionShown() == "Pray", main.Hints.ActionShown());
        await ctx.Pad(JoyButton.X);
        for (int i = 0; i < 6 && g.Snap.Prompt.Length == 0; i++)
            await g.NextSnap();
        ctx.Check("hints: X on the card prays (NetHack asks first) and closes the card, hints still on",
            main.Hints.ShownId() != "test_action" && !main.Hints.NoteOpen() && g.Snap.Prompt.Contains("pray"), $"prompt '{g.Snap.Prompt}' shown '{main.Hints.ShownId()}'");
        await ctx.Key(Godot.Key.Escape);
        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", null));
        await ctx.WaitFrame();
        ctx.Check("hints: a card without an Action shows no Action button", main.Hints.ActionShown() == "", main.Hints.ActionShown());
        main.Hints.Close();

        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", main.CurrentSnapshot!.Hero));
        await ctx.WaitFrame();
        var hero = main.Cam.UnprojectPosition(main.Level.HeroPosition());
        ctx.Check("hints: a card about a tile is a callout beside it",
            main.Hints.CardRect().Position.Y > 200 && main.Hints.CardRect().GetCenter().DistanceTo(hero) < 500,
            $"{main.Hints.CardRect()} vs {hero}");
        main.Hints.PressNoMore();
        await ctx.WaitFrame();
        ctx.Check("hints: No more hints closes the card", main.Hints.ShownId() == "");
        ctx.Check("hints: No more hints opens the Off note in the middle of the screen",
            main.Hints.NoteOpen() && Mathf.Abs(main.Hints.CardRect().GetCenter().X - ctx.Root.Size.X / 2.0f) < 40
                && Mathf.Abs(main.Hints.CardRect().GetCenter().Y - ctx.Root.Size.Y / 2.0f) < 60,
            main.Hints.CardRect().ToString());
        await ctx.Pad(JoyButton.A);
        ctx.Check("hints: A closes the Off note", !main.Hints.IsOpen() && !main.Ring.IsOpen());

        // Any other key closes the note too and goes on: i opens Items, and one Esc closes them.
        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", null));
        await ctx.WaitFrame();
        main.Hints.PressNoMore();
        await ctx.WaitFrame();
        await ctx.Key(Godot.Key.I, 'i');
        ctx.Check("hints: i closes the Off note and opens Items", !main.Hints.NoteOpen() && main.Items.IsOpen(),
            $"note {main.Hints.NoteOpen()} items {main.Items.IsOpen()}");
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("hints: then one Esc closes Items", !main.Items.IsOpen() && !main.Hints.IsOpen());

        // On the pad too: B closes the note and only that; Select closes it and opens the Main menu.
        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", null));
        await ctx.WaitFrame();
        main.Hints.PressNoMore();
        await ctx.WaitFrame();
        await ctx.Pad(JoyButton.B);
        ctx.Check("hints: pad B closes the Off note", !main.Hints.NoteOpen() && !main.MainMenu.IsOpen());
        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", null));
        await ctx.WaitFrame();
        main.Hints.PressNoMore();
        await ctx.WaitFrame();
        await ctx.Pad(JoyButton.Back);
        ctx.Check("hints: pad Select closes the Off note and opens the Main menu", !main.Hints.NoteOpen() && main.MainMenu.IsOpen(),
            $"note {main.Hints.NoteOpen()} menu {main.MainMenu.IsOpen()}");
        main.MainMenu.Close();

        // On the keyboard Space is Got it (no command at NetHack's prompt: rest_on_space is off).
        await ctx.Key(Godot.Key.Shift);
        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", null));
        await ctx.WaitFrame();
        ctx.Check("hints: with keys, Got it shows a Space keycap", main.Hints.GotItKey() == "Space", main.Hints.GotItKey());
        int turn = StatusLine.Turn(main.CurrentSnapshot!);
        await ctx.Key(Godot.Key.Space, ' ');
        await ctx.WaitSeconds(0.3);
        ctx.Check("hints: Space closes the card and costs no turn",
            !main.Hints.IsOpen() && StatusLine.Turn(main.CurrentSnapshot!) == turn && main.CurrentSnapshot.Prompt.Length == 0,
            $"open {main.Hints.IsOpen()} turn {turn} -> {StatusLine.Turn(main.CurrentSnapshot!)} prompt '{main.CurrentSnapshot.Prompt}'");

        // The Hero starts on the up staircase: the Here panel names it, bottom centre.
        var here = main.Here;
        ctx.Check("here: the panel shows on the start staircase", here.Visible, string.Join("|", here.ButtonTexts()));
        ctx.Check("here: it offers Go up, the default, first and Other… last",
            here.Actions.Count > 0 && here.Actions[0].Label == "Go up"
            && here.ButtonTexts()[0].StartsWith("Go up") && here.ButtonTexts()[^1].StartsWith("Other…"),
            string.Join("|", here.ButtonTexts()));
        ctx.Check("here: it sits at the bottom centre, over the vitals",
            Mathf.Abs(here.GetGlobalRect().GetCenter().X - ctx.Root.Size.X / 2.0f) < 1
                && Mathf.Abs(here.GetGlobalRect().End.Y - (ctx.Root.Size.Y - HerePanel.FromBottom)) < 1,
            here.GetGlobalRect().ToString());

        // A click on the ground beside a card reaches the map: the card stops only its own panel (agent-tester issue 99).
        var at = main.CurrentSnapshot!.Hero;
        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", "touch words", at));
        await ctx.Settle();
        var beside = main.Hints.CardRect();
        var step = TileCommands.MoveKeys.Select(k => new TilePos(at.X + k.Step.X, at.Y + k.Step.Y))
            .Where(t => t.InBounds && main.CurrentSnapshot.Terrain[t.Index] == (byte)TerrainKind.Floor && main.CurrentSnapshot.Monsters[t.Index] < 0)
            .Select(t => (Tile: t, Point: main.Cam.UnprojectPosition(LevelView.TileCentre(t.X, t.Y))))
            .FirstOrDefault(c => !beside.Grow(HudTheme.SpaceS).HasPoint(c.Point));
        if (step.Point == default)
            ctx.Skip("hints: a click on the ground beside a card walks the Hero", "no open floor beside the Hero clear of the card");
        else
        {
            await ctx.Click(step.Point);
            await g.Until(() => main.CurrentSnapshot!.Hero != at, 3);
            ctx.Check("hints: a click on the ground beside a card walks the Hero", main.CurrentSnapshot!.Hero == step.Tile,
                $"{at} -> {main.CurrentSnapshot.Hero}, clicked {step.Tile} at {step.Point}, card {beside}");
        }
        main.Hints.Close();
        await g.End();

        g = await ctx.StartGame("hints", rt, TestContext.WideSize, m => m.HintsPath = hints, fresh: false);
        if (g == null)
            return;
        await ctx.WaitSeconds(0.5);
        ctx.Check("hints: a restart reads No more hints from the file", g.Main.Hints.ShownId() == "", g.Main.Hints.ShownId());
        await g.End();
    }
}
