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
    private const string Rt = "user://test_runtime_hints";
    private const string HintsFile = "user://test_hints.cfg";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(HintsFile));
        ctx.Root.Size = new Vector2I(1600, 900);

        var main = await Start(ctx);
        ctx.Check("hints: the start card shows on a fresh file", main.Hints.ShownId() == "start", main.Hints.ShownId());
        for (int i = 0; i < 4; i++)
            await ctx.WaitFrame();
        Rect2 card = main.Hints.CardRect(), herePanel = main.Here.GetGlobalRect(), vit = main.Vitals.GetGlobalRect();
        ctx.Check("hints: the start card (about nothing on the map) is a banner PanelGap over the Here panel, the vitals under it",
            main.Here.Visible && Mathf.Abs(card.GetCenter().X - 800) < 1 && Mathf.Abs(herePanel.Position.Y - card.End.Y - HudTheme.PanelGap) < 1
                && Mathf.Abs(vit.Position.Y - herePanel.End.Y - HudTheme.PanelGap) < 1,
            $"card {card} here {herePanel} vitals {vit}");
        string shots = OS.GetEnvironment("HUD_SHOTS");
        if (shots != "")
        {
            await ctx.WaitSeconds(0.3);
            ctx.Root.GetTexture().GetImage().SavePng($"{shots}/hint_banner_1600.png");
        }

        main.Here.OpenOther(new[] { new Godot.Collections.Dictionary { ["label"] = "Search" } }, false);
        for (int i = 0; i < 4; i++)
            await ctx.WaitFrame();
        ctx.Check("hints: the banner gives way while Other… is open, the card still waiting",
            main.Hints.CardRect() == new Rect2() && main.Hints.BannerHeight() == 0 && main.Hints.ShownId() == "start");
        main.Here.CloseOther();
        for (int i = 0; i < 4; i++)
            await ctx.WaitFrame();
        ctx.Check("hints: closing Other… brings the banner back over the Here panel",
            main.Hints.CardRect().HasArea() && Mathf.Abs(main.Here.GetGlobalRect().Position.Y - main.Hints.CardRect().End.Y - HudTheme.PanelGap) < 1,
            $"card {main.Hints.CardRect()} here {main.Here.GetGlobalRect()}");

        await Pad(ctx, JoyButton.A);
        ctx.Check("hints: A on the map closes the card (Got it)", main.Hints.ShownId() == "", main.Hints.ShownId());
        ctx.Check("hints: A on the card does not open the Command ring", !main.Ring.IsOpen());

        main.Hints.Show(new NewcomerHint("test", "Test", "pad words", "key words", main.CurrentSnapshot!.Hero));
        await ctx.WaitFrame();
        var hero = main.Cam.UnprojectPosition(main.Level.HeroPosition());
        ctx.Check("hints: a card about a tile is a callout beside it",
            main.Hints.CardRect().Position.Y > 200 && main.Hints.CardRect().GetCenter().DistanceTo(hero) < 500,
            $"{main.Hints.CardRect()} vs {hero}");
        main.Hints.PressNoMore();
        await ctx.WaitFrame();
        ctx.Check("hints: No more hints closes the card", main.Hints.ShownId() == "");
        ctx.Check("hints: No more hints opens the Off note in the middle of the screen",
            main.Hints.NoteOpen() && Mathf.Abs(main.Hints.CardRect().GetCenter().X - 800) < 40
                && Mathf.Abs(main.Hints.CardRect().GetCenter().Y - 450) < 60,
            main.Hints.CardRect().ToString());
        await Pad(ctx, JoyButton.A);
        ctx.Check("hints: A closes the Off note", !main.Hints.IsOpen() && !main.Ring.IsOpen());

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
        main.QueueFree();
        await ctx.WaitFrame();

        main = await Start(ctx);
        await ctx.WaitSeconds(0.5);
        ctx.Check("hints: a restart reads No more hints from the file", main.Hints.ShownId() == "", main.Hints.ShownId());
        main.QueueFree();
        await ctx.WaitFrame();
    }

    private static async Task<Main> Start(TestContext ctx)
    {
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        main.HintsPath = HintsFile;
        ctx.Root.AddChild(main);
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) => count++;
        ulong end = Time.GetTicksMsec() + 5000;
        while (count == 0 && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        await ctx.WaitSeconds(0.3);
        ctx.Check("hints: Core starts", count > 0);
        return main;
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
