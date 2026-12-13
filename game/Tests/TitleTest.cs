using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// The title screen (the Main menu's title mode), as the real game opens it at launch (<see cref="Main.ShowTitle"/>):
/// a fresh game offers Start · Settings · Quit; a restored save Continue · New game · Settings · Quit. Esc, B and Select
/// do nothing; Settings goes back to it; Quit over a fresh game keeps no save; Start or Continue switches the same screen to Resume during play. New
/// game asks first and starts a new game straight in. At a phone's size the logo stands left of the choices, and they
/// and the hint fit.
/// With HUB_SHOTS set to a folder (and a window), saves each.
/// </summary>
public static class TitleTest
{
    private static readonly string[] FreshNames = { "Start", "Settings", "Quit" };
    private static readonly string[] SavedNames = { "Continue", "New game", "Settings", "Quit" };
    private static readonly Vector2I SmallPhone = new(667, 375);
    private static readonly string[] MenuNames = { "Resume", "New game", "Settings", "Save and quit" };

    public static async Task Run(TestContext ctx)
    {
        string rt = ctx.Rt("test_runtime_title"), hints = ctx.RunFile("test_title_hints");
        var g = await ctx.StartGame("title", rt, TestContext.DefaultSize, m =>
        {
            m.HintsPath = hints;
            m.ShowTitle = true;
        });
        if (g == null)
            return;
        var main = g.Main;
        var title = main.MainMenu;
        ctx.Check("title: opens at launch, on Start", title.IsOpen() && title.IsTitle() && title.Highlighted() == MainMenuView.Choice.Resume);
        ctx.Check("title: a fresh game offers Start, Settings, Quit", title.ShownNames().SequenceEqual(FreshNames), string.Join(", ", title.ShownNames()));
        ctx.Check("title: no hint card over it", !main.Hints.IsOpen());
        await ctx.WaitSeconds(0.5);
        await ctx.Shot("title_start_1280");

        await ctx.Key(Key.Escape);
        await ctx.Pad(JoyButton.B);
        await ctx.Pad(JoyButton.Back);
        ctx.Check("title: Esc, B and Select do nothing", title.IsOpen() && title.IsTitle());
        await ctx.Key(Key.Down);
        ctx.Check("title: ↓ from Start lights Settings (no New game)", title.Highlighted() == MainMenuView.Choice.Settings, title.Highlighted().ToString());
        await ctx.Key(Key.Down);
        await ctx.Key(Key.Down);
        ctx.Check("title: Quit is last", title.Highlighted() == MainMenuView.Choice.Quit);
        await ctx.Key(Key.Up);
        await ctx.Key(Key.Enter);
        ctx.Check("title: Settings opens in its place", main.Settings.IsOpen() && !title.IsOpen());
        await ctx.Key(Key.Escape);
        ctx.Check("title: Settings goes back to the title, on Settings",
            title.IsOpen() && title.IsTitle() && title.Highlighted() == MainMenuView.Choice.Settings && title.ShownNames().SequenceEqual(FreshNames));
        await ctx.Key(Key.Up);
        await ctx.Key(Key.Enter);
        ctx.Check("title: Start goes into the game", !title.IsOpen() && !title.IsTitle());
        if (main.Hints.IsOpen())
            main.Hints.PressGotIt(); // the start card, offered once the title is gone
        main.OpenMainMenu();
        await ctx.WaitFrame();
        ctx.Check("title: during play the menu offers Resume and Save and quit", title.IsOpen() && !title.IsTitle() && title.ShownNames().SequenceEqual(MenuNames),
            string.Join(", ", title.ShownNames()));

        var resume = title.ChoiceButton(MainMenuView.Choice.Resume);
        ctx.Check("menu: the title logo is visible above Resume",
            title.FindChildren("*", "", true, false).OfType<TitleLogo>().Single().IsVisibleInTree()
            && title.LogoRect().End.Y <= resume.GetGlobalRect().Position.Y);
        await ctx.Shot("title_resume_1280");
        await ctx.Key(Key.Escape);
        ctx.Check("menu: Esc returns directly to play", !title.IsOpen() && !main.Hub.IsOpen());
        foreach (var button in new[] { JoyButton.Start, JoyButton.Back, JoyButton.B })
        {
            main.OpenMainMenu();
            await ctx.Pad(button);
            ctx.Check($"menu: {button} returns directly to play", !title.IsOpen() && !main.Hub.IsOpen());
        }
        main.OpenMainMenu();

        // Save and quit, then the next launch restores the game under the title.
        bool quit = false;
        main.QuitApp = () => quit = true;
        for (int i = 0; i < 3; i++)
            await ctx.Key(Key.Down);
        await ctx.Key(Key.Enter);
        ctx.Check("title: (the game saved and quit)", quit && !main.Bridge.IsRunning());
        await g.End();

        g = await ctx.Boot(rt, TestContext.DefaultSize, m =>
        {
            m.HintsPath = hints;
            m.ShowTitle = true;
        }, fresh: false);
        ctx.Check("title: the saved game restores", g != null);
        if (g == null)
            return;
        main = g.Main;
        title = main.MainMenu;
        ctx.Check("title: a save offers Continue, New game, Settings, Quit, on Continue",
            title.IsTitle() && title.ShownNames().SequenceEqual(SavedNames) && title.Highlighted() == MainMenuView.Choice.Resume,
            string.Join(", ", title.ShownNames()));
        await ctx.WaitSeconds(0.5);
        await ctx.Shot("title_continue_1280");
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.A);
        ctx.Check("title: New game asks first, No lit", title.Asking() && !title.YesLit());
        await ctx.Pad(JoyButton.Start);
        ctx.Check("title: Start on the question does nothing", title.IsOpen() && title.Asking());
        await ctx.Pad(JoyButton.B);
        ctx.Check("title: B goes back from the question to the title", title.IsOpen() && title.IsTitle() && !title.Asking());
        g.Said.Clear();
        await ctx.Key(Key.Enter);
        await ctx.Key(Key.Down);
        await ctx.Key(Key.Enter);
        ctx.Check("title: Yes goes straight into a new game", !title.IsOpen() && !title.IsTitle());
        await g.Until(() => g.Said.Any(m => m.Contains("welcome")));
        ctx.Check("title: the new game is new (not a restore)",
            g.Said.Any(m => m.Contains("welcome to NetHack")) && !g.Said.Any(m => m.Contains("welcome back")), string.Join(" | ", g.Said.Take(6)));
        ctx.Check("title: no title over the new game", !title.IsOpen());
        await g.End();

        await FreshQuit(ctx);
        await Phone(ctx);
    }

    /// <summary>Quit on a fresh game's title keeps nothing: the app closes without a save, so the next start is a new game.</summary>
    private static async Task FreshQuit(TestContext ctx)
    {
        var g = await ctx.StartGame("title fresh quit", ctx.Rt("test_runtime_title_quit"), TestContext.DefaultSize, m => m.ShowTitle = true);
        if (g == null)
            return;
        var main = g.Main;
        bool quit = false;
        main.QuitApp = () => quit = true;
        await ctx.Key(Key.Down);
        await ctx.Key(Key.Down);
        ctx.Check("title fresh quit: Quit lit", main.MainMenu.Highlighted() == MainMenuView.Choice.Quit);
        await ctx.Key(Key.Enter);
        string save = ProjectSettings.GlobalizePath(main.RuntimeDir + "/save");
        ctx.Check("title fresh quit: the app closes, the Core stopped, no save left",
            quit && !main.Bridge.IsRunning() && !System.IO.Directory.EnumerateFiles(save).Any(),
            string.Join(",", System.IO.Directory.GetFiles(save)));
        await g.End();
    }

    /// <summary>At a phone's size (no key hints, an iPhone's insets) the logo and the choices fit, the logo left of the choices.</summary>
    private static async Task Phone(TestContext ctx)
    {
        bool was = HudButton.KeysShown;
        HudButton.KeysShown = false;
        WindowFit.InsetsForTests = TestContext.PhoneInsets;
        try
        {
            var g = await ctx.StartGame("title phone", ctx.Rt("test_runtime_title_phone"), TestContext.PhoneSize, m => m.ShowTitle = true);
            if (g == null)
                return;
            var title = g.Main.MainMenu;
            var last = title.ChoiceButton(MainMenuView.Choice.Quit);
            var screen = new Rect2(Vector2.Zero, TestContext.PhoneSize);
            ctx.Check("title phone: the logo and the last choice are on the screen",
                screen.Encloses(title.LogoRect()) && screen.Encloses(last.GetGlobalRect()),
                $"logo {title.LogoRect()} last {last.GetGlobalRect()}");
            var first = title.ChoiceButton(MainMenuView.Choice.Resume).GetGlobalRect();
            ctx.Check("title phone: the logo stands left of the choices, in the safe area",
                title.LogoRect().End.X <= first.Position.X && title.LogoRect().Position.X >= TestContext.PhoneInsets.Left,
                $"logo {title.LogoRect()} first {first}");
            await ctx.WaitSeconds(0.5);
            await ctx.Shot("title_start_phone");

            // A shorter phone (an iPhone SE in landscape) with a pad's hint at the foot: the gaps give way.
            HudButton.KeysShown = true;
            title.Close();
            title.OpenTitle(saved: true);
            ctx.Root.Size = SmallPhone;
            await ctx.WaitSeconds(0.3);
            var hint = title.FindChildren("*", nameof(RichTextLabel), true, false).OfType<RichTextLabel>().First();
            var small = new Rect2(Vector2.Zero, SmallPhone);
            ctx.Check("title small phone: the last choice and the hint fit, the hint under the choices and above the safe area",
                small.Encloses(last.GetGlobalRect()) && hint.Visible && hint.GetGlobalRect().Position.Y >= last.GetGlobalRect().End.Y
                    && hint.GetGlobalRect().End.Y <= SmallPhone.Y - TestContext.PhoneInsets.Bottom,
                $"last {last.GetGlobalRect()} hint {hint.GetGlobalRect()}");
            await ctx.Shot("title_continue_small_phone");
            title.Close();
            g.Main.OpenMainMenu();
            await ctx.Settle();
            ctx.Check("menu small phone: Save and quit fits beside the logo and above the hint",
                small.Encloses(last.GetGlobalRect()) && title.LogoRect().End.X <= last.GetGlobalRect().Position.X
                && last.GetGlobalRect().End.Y <= hint.GetGlobalRect().Position.Y);
            await ctx.Shot("title_resume_small_phone");
            await g.End();
        }
        finally
        {
            HudButton.KeysShown = was;
            WindowFit.InsetsForTests = null;
        }
    }
}
