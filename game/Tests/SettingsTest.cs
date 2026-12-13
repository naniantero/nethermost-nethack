using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Main menu and Settings: the Hub's Main menu (Esc, ↓ ↓, Enter) and pad Select open the
/// Main menu (Resume, New game, Settings, Save and quit, one under another); Esc or B closes it; Settings is a choice
/// in it, opening on its pages (Tips, Display, Credits); a page's Back goes to the pages,
/// the pages' Back (Esc, B) to it. An Esc that something else is waiting for (the
/// Command ring) stays there. Settings' Newcomer hints rows turn the hints back on and show seen ones
/// again, Display's Brightness slider sets the 3D view's gamma and its Camera distance the camera's (the wheel on the
/// map moving the same value), all saved across a restart.
/// </summary>
public static class SettingsTest
{
    public static async Task Run(TestContext ctx)
    {
        string rt = ctx.Rt("test_runtime_settings"), hints = ctx.RunFile("test_settings_hints"), display = ctx.RunFile("test_settings_display");
        System.IO.File.Delete(ProjectSettings.GlobalizePath(display));
        new NetHack3D.Core.NewcomerHints(ProjectSettings.GlobalizePath(hints)).TurnOff();

        void Files(Main m)
        {
            m.HintsPath = hints;
            m.DisplayPath = display; // its +1 stays out of the suites after it
        }
        var g = await ctx.StartGame("settings", rt, TestContext.DefaultSize, Files);
        if (g == null)
            return;
        var main = g.Main;
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Down);
        ctx.Check("menu: ↓ in the Hub lights Map", main.Hub.Highlighted() == HubTab.Map && !main.Hub.MenuLit());
        await ctx.Key(Godot.Key.Down);
        ctx.Check("menu: ↓ again lights Main menu at bottom right", main.Hub.MenuLit());
        await ctx.Key(Godot.Key.Up);
        ctx.Check("menu: ↑ goes back to Map", !main.Hub.MenuLit() && main.Hub.Highlighted() == HubTab.Map);
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("menu: Enter on it opens the Main menu, the Hub closes", main.MainMenu.IsOpen() && !main.Hub.IsOpen() && !main.Settings.IsOpen());
        ctx.Check("menu: it opens on Resume", main.MainMenu.Highlighted() == MainMenuView.Choice.Resume, main.MainMenu.Highlighted().ToString());
        ctx.Check("menu: Resume shows the Hub's mark", HudButton.Marked(main.MainMenu.ChoiceButton(MainMenuView.Choice.Resume)));
        await ctx.WaitSeconds(0.3);
        await ctx.Shot("main_menu_1280");
        await ctx.Key(Godot.Key.Up);
        ctx.Check("menu: ↑ on the first stays there", main.MainMenu.Highlighted() == MainMenuView.Choice.Resume);
        await ctx.Key(Godot.Key.Down);
        ctx.Check("menu: ↓ lights New game", main.MainMenu.Highlighted() == MainMenuView.Choice.NewGame
            && !HudButton.Marked(main.MainMenu.ChoiceButton(MainMenuView.Choice.Resume)));
        await ctx.Key(Godot.Key.Down);
        ctx.Check("menu: ↓ again lights Settings", main.MainMenu.Highlighted() == MainMenuView.Choice.Settings);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("menu: Enter on Settings opens Settings in its place", main.Settings.IsOpen() && !main.MainMenu.IsOpen());
        ctx.Check("settings: it opens on its pages, the cursor on Tips", main.Settings.Shown() == SettingsView.Page.List && main.Settings.CursorText() == "Tips", main.Settings.CursorText());
        await ctx.WaitSeconds(0.1);
        await ctx.Shot("settings_1280");
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("settings: Enter opens Tips, the cursor on Newcomer hints", main.Settings.Shown() == SettingsView.Page.Tips && main.Settings.CursorText() == "Off", main.Settings.CursorText());
        await ctx.WaitSeconds(0.1);
        await ctx.Shot("settings_tips_1280");
        await ctx.Key(Godot.Key.Tab);
        await ctx.Key(Godot.Key.Tab);
        ctx.Check("settings: Tab walks on to Back", main.Settings.CursorText() == "Back", main.Settings.CursorText());
        await ctx.Key(Godot.Key.Tab, shift: true);
        ctx.Check("settings: Shift-Tab goes back to Reset", main.Settings.CursorText() == "Reset", main.Settings.CursorText());
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("settings: Esc on Tips goes back to the pages, on Tips", main.Settings.IsOpen() && main.Settings.Shown() == SettingsView.Page.List && main.Settings.CursorText() == "Tips", main.Settings.CursorText());
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("settings: ↓ and Enter open Display, the cursor on Brightness at Normal",
            main.Settings.Shown() == SettingsView.Page.Display && main.Settings.CursorOnBrightness() && !main.BrightnessApplied(),
            main.Settings.CursorText());
        await ctx.WaitSeconds(0.3);
        ctx.Check("settings: Display clears the blur and hides the HUD under it, the view shows the change",
            main.Settings.BlurAmount() == 0 && main.HudHiddenForSettings() && !main.Here.IsVisibleInTree(), main.Settings.BlurAmount().ToString());
        await ctx.Shot("settings_display_1280");
        await ctx.Key(Godot.Key.Right);
        ctx.Check("settings: → on Brightness turns it up, the 3D view's gamma with it",
            main.Settings.BrightnessValue() > DisplaySettings.GammaMin && main.BrightnessGamma() > DisplaySettings.GammaMin && main.BrightnessApplied(),
            $"{main.Settings.BrightnessValue()} {main.BrightnessGamma()}");
        float up = main.BrightnessGamma();
        await ctx.Key(Godot.Key.Left);
        ctx.Check("settings: ← turns it down again, to Normal", main.BrightnessGamma() == DisplaySettings.GammaMin && !main.BrightnessApplied(),
            main.BrightnessGamma().ToString());
        main.Settings.SetBrightness(up);
        await ctx.WaitFrame();
        await ctx.Key(Godot.Key.Down);
        ctx.Check("settings: ↓ walks to Camera distance, at the screen's own",
            main.Settings.CursorOnCamera() && main.Settings.CameraValue() == DisplaySettings.CameraNormal && main.Cam.PlayerZoom == DisplaySettings.CameraNormal,
            $"{main.Settings.CursorText()} {main.Settings.CameraValue()} {main.Cam.PlayerZoom}");
        await ctx.Key(Godot.Key.Right);
        ctx.Check("settings: → on Camera distance pulls the camera back",
            main.Settings.CameraValue() > DisplaySettings.CameraNormal && main.Cam.PlayerZoom == main.Settings.CameraValue(),
            $"{main.Settings.CameraValue()} {main.Cam.PlayerZoom}");
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("settings: Esc on Display goes back to the pages, on Display", main.Settings.Shown() == SettingsView.Page.List && main.Settings.CursorText() == "Display", main.Settings.CursorText());
        await ctx.WaitSeconds(0.3);
        ctx.Check("settings: the pages blur the world again, the HUD back under it",
            main.Settings.BlurAmount() == 1 && !main.HudHiddenForSettings() && main.Here.IsVisibleInTree(), main.Settings.BlurAmount().ToString());
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("settings: ↓ and Enter open Credits", main.Settings.Shown() == SettingsView.Page.Credits);
        string credits = main.Settings.CreditsText();
        ctx.Check("settings: Credits names the maker, NetHack, Godot and the fonts, with their licenses' texts",
            credits.Contains("Matkala Studios") && credits.Contains("Stichting Mathematisch Centrum") && credits.Contains("Godot Engine contributors") && credits.Contains("Cinzel")
            && credits.Contains("NETHACK GENERAL PUBLIC LICENSE") && credits.Contains("SIL OPEN FONT LICENSE") && credits.Contains("Permission is hereby granted"),
            credits.Length.ToString());
        await ctx.WaitSeconds(0.1);
        await ctx.Shot("settings_credits_1280");
        await ctx.Key(Godot.Key.Down);
        ctx.Check("settings: ↓ on Credits scrolls, stays there", main.Settings.Shown() == SettingsView.Page.Credits && main.Settings.Scrolled() > 0,
            main.Settings.Scrolled().ToString());
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("settings: Esc on Credits goes back to the pages, on Credits", main.Settings.Shown() == SettingsView.Page.List && main.Settings.CursorText() == "Credits", main.Settings.CursorText());
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("settings: Esc on the pages goes back to the Main menu, on Settings",
            !main.Settings.IsOpen() && main.MainMenu.IsOpen() && main.MainMenu.Highlighted() == MainMenuView.Choice.Settings);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("menu: Esc closes it, back to the game", !main.MainMenu.IsOpen() && !main.Settings.IsOpen() && !main.Hub.IsOpen());
        await ctx.Key(Godot.Key.Escape);
        await ctx.Settle();
        await ctx.Click(main.Hub.MenuButton().GetGlobalRect().GetCenter());
        ctx.Check("menu: clicking Main menu in the Hub opens it", main.MainMenu.IsOpen() && !main.Hub.IsOpen());
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("menu: Enter with no move picks Resume", !main.MainMenu.IsOpen() && !main.Settings.IsOpen());

        await ctx.Pad(JoyButton.A);
        ctx.Check("settings: (A opens the Other… commands)", main.Here.OtherOpen());
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("settings: Esc with the Other… commands open closes the list, opens nothing",
            !main.Here.OtherOpen() && !main.MainMenu.IsOpen() && !main.Hub.IsOpen());

        // ── Tab on the map: the Here panel's buttons ──
        ctx.Check("keys: (the Here panel shows at the start)", main.Here.Visible);
        await ctx.Key(Godot.Key.Tab);
        string primary = main.Here.CursorText();
        ctx.Check("keys: Tab on the map puts the cursor on the Here panel's Primary", main.Here.KeysOn() && primary != "" && primary != "Other…", primary);
        for (int i = 0; i < 6 && main.Here.CursorText() != "Other…"; i++)
            await ctx.Key(Godot.Key.Tab);
        ctx.Check("keys: Tab walks on to Other…", main.Here.CursorText() == "Other…", main.Here.CursorText());
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("keys: Enter presses it; the cursor goes to the first command",
            main.Here.OtherOpen() && main.Here.KeysOn() && main.Here.CursorText() == main.Here.OtherLabels()[0].AsString(), main.Here.CursorText());
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("keys: Esc goes back from Other…, keeping the keys", !main.Here.OtherOpen() && main.Here.CursorText() == primary, main.Here.CursorText());
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("keys: Esc again gives the keys back, opens nothing", !main.Here.KeysOn() && !main.Hub.IsOpen());
        await ctx.Key(Godot.Key.Tab);
        TestContext.UsePointer();
        ctx.Check("keys: a click takes the cursor away", !main.Here.KeysOn());
        await ctx.Key(Godot.Key.Tab);
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("keys: Esc on the map, with no cursor, opens the Hub", main.Hub.IsOpen());
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Tab);
        await ctx.Key(Godot.Key.S);
        ctx.Check("keys: a game key takes the cursor away", !main.Here.KeysOn());

        await ctx.Pad(JoyButton.Back);
        ctx.Check("menu: Back on the map opens the Main menu", main.MainMenu.IsOpen());
        var at = main.CurrentSnapshot!.Hero;
        await ctx.Pad(JoyButton.DpadRight);
        await g.Quiet(0.4);
        ctx.Check("menu: the D-pad does not walk behind it", main.CurrentSnapshot!.Hero == at);
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.A);
        ctx.Check("menu: D-pad ↓ ↓ and A open Settings", main.Settings.IsOpen());
        await ctx.Pad(JoyButton.B);
        ctx.Check("settings: B goes back to the Main menu", !main.Settings.IsOpen() && main.MainMenu.IsOpen());
        await ctx.Pad(JoyButton.B);
        ctx.Check("menu: B closes it", !main.MainMenu.IsOpen());

        main.OpenMainMenu();
        await ctx.WaitFrame();
        ctx.Check("menu: opens again (the Hub's Main menu)", main.MainMenu.IsOpen());
        main.MainMenu.ChoiceButton(MainMenuView.Choice.Settings).EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("menu: clicking Settings opens it", main.Settings.IsOpen());
        ctx.Check("settings: hints show Off (turned off before)", main.Settings.HintsText() == "Off", main.Settings.HintsText());
        main.Settings.PressHints();
        ctx.Check("settings: pressing Newcomer hints turns them On", main.Settings.HintsText() == "On", main.Settings.HintsText());
        main.Settings.Close();
        main.MainMenu.Close();
        float slid = main.Settings.CameraValue();
        var mid = (Vector2)ctx.Root.Size * new Vector2(0.5f, 0.3f);
        ctx.Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true, Position = mid, GlobalPosition = mid, Factor = 1 });
        ctx.Check("settings: the wheel on the map moves Camera distance with the camera",
            main.Settings.CameraValue() > slid && Mathf.Abs(main.Settings.CameraValue() - main.Cam.PlayerZoom) < 0.01f,
            $"{slid} -> {main.Settings.CameraValue()} {main.Cam.PlayerZoom}");
        float zoomed = main.Settings.CameraValue();
        string displayFile = ProjectSettings.GlobalizePath(display);
        for (int i = 0; i < 300 && Mathf.Abs(new DisplaySettings(displayFile).Camera - zoomed) >= 0.01f; i++)
            await ctx.WaitFrame(); // the zoom settles and is saved
        await g.End();

        g = await ctx.StartGame("settings", rt, TestContext.DefaultSize, Files, fresh: false);
        if (g == null)
            return;
        main = g.Main;
        await Open(ctx);
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Enter);
        if (main.Hints.IsOpen()) // a hint other than start may have come; the test needs start
            main.Hints.PressGotIt();
        ctx.Check("settings: hints On is read back after a restart", main.Settings.HintsText() == "On", main.Settings.HintsText());
        ctx.Check("settings: Brightness is read back after a restart, on the slider and the 3D view",
            main.BrightnessGamma() > DisplaySettings.GammaMin && main.Settings.BrightnessValue() == main.BrightnessGamma() && main.BrightnessApplied(),
            $"{main.BrightnessGamma()} {main.Settings.BrightnessValue()}");
        ctx.Check("settings: the wheel's Camera distance is read back after a restart, on the slider and the camera",
            Mathf.Abs(main.Settings.CameraValue() - zoomed) < 0.01f && main.Cam.PlayerZoom == main.Settings.CameraValue(),
            $"{zoomed} -> {main.Settings.CameraValue()} {main.Cam.PlayerZoom}");
        await ctx.Key(Godot.Key.Enter); // Tips
        await ctx.Key(Godot.Key.Down); // from Newcomer hints down to Reset
        await ctx.Key(Godot.Key.Enter);
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Escape);
        await ctx.WaitFrame();
        ctx.Check("settings: Show seen hints again brings the start card back once closed",
            main.Hints.ShownId() == "start", main.Hints.ShownId());

        await NewGame(ctx, g);
        await SaveAndQuit(ctx, g);
    }

    /// <summary>New game asks "Abandon this game?" (No lit); No and Esc go back; Yes throws the game away and starts a new one.</summary>
    private static async Task NewGame(TestContext ctx, GameSession g)
    {
        var main = g.Main;
        if (main.Hints.IsOpen())
            main.Hints.PressGotIt();
        await Open(ctx);
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("new game: Enter on New game asks first, No lit", main.MainMenu.IsOpen() && main.MainMenu.Asking() && !main.MainMenu.YesLit());
        await ctx.WaitSeconds(0.1);
        await ctx.Shot("main_menu_new_game_1280");
        await ctx.Key(Godot.Key.Escape);
        ctx.Check("new game: Esc goes back to the list, on New game",
            main.MainMenu.IsOpen() && !main.MainMenu.Asking() && main.MainMenu.Highlighted() == MainMenuView.Choice.NewGame);
        await ctx.Key(Godot.Key.Enter);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("new game: Enter twice answers No: back to the list", main.MainMenu.IsOpen() && !main.MainMenu.Asking());
        await ctx.Pad(JoyButton.A);
        await ctx.Pad(JoyButton.B);
        ctx.Check("new game: B on the question goes back to the list", main.MainMenu.IsOpen() && !main.MainMenu.Asking());

        g.Said.Clear();
        await ctx.Key(Godot.Key.Enter);
        await ctx.Key(Godot.Key.Down);
        ctx.Check("new game: ↓ lights Yes", main.MainMenu.YesLit());
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("new game: Yes closes the menu", !main.MainMenu.IsOpen());
        await g.Until(() => g.Said.Any(m => m.Contains("welcome")));
        ctx.Check("new game: a new game starts (not a restore)",
            g.Said.Any(m => m.Contains("welcome to NetHack")) && !g.Said.Any(m => m.Contains("welcome back")),
            string.Join(" | ", g.Said.Take(6)));
        ctx.Check("new game: the Core runs", main.Bridge.IsRunning());
        string save = ProjectSettings.GlobalizePath(main.RuntimeDir + "/save");
        ctx.Check("new game: the old game's save is gone", !System.IO.Directory.EnumerateFiles(save).Any(),
            string.Join(",", System.IO.Directory.GetFiles(save)));
        await ctx.WaitSeconds(0.3);
        if (main.Hints.IsOpen())
            main.Hints.PressGotIt();
    }

    /// <summary>Save and quit saves the game, closes the app, and the next start restores it.</summary>
    private static async Task SaveAndQuit(TestContext ctx, GameSession g)
    {
        var main = g.Main;
        bool quit = false;
        main.QuitApp = () => quit = true;
        await Open(ctx);
        ctx.Check("menu: open for Save and quit", main.MainMenu.IsOpen());
        string save = ProjectSettings.GlobalizePath(main.RuntimeDir + "/save");
        ctx.Check("settings: (no save while the game runs: the Core took it on restore)",
            !System.IO.Directory.EnumerateFiles(save).Any());
        for (int i = 0; i < 3; i++)
            await ctx.Key(Godot.Key.Down);
        ctx.Check("menu: Save and quit is last", main.MainMenu.Highlighted() == MainMenuView.Choice.Quit);
        await ctx.Key(Godot.Key.Enter);
        ctx.Check("settings: Save and quit closes the app", quit);
        ctx.Check("settings: Save and quit leaves a save file",
            System.IO.Directory.EnumerateFiles(save).Any(), string.Join(",", System.IO.Directory.GetFiles(save)));
        ctx.Check("settings: Save and quit stops the Core", !main.Bridge.IsRunning());
        await g.End();
    }

    /// <summary>The Main menu from the map by keys: Esc (the Hub), ↓ ↓ (Map, then Main menu at bottom right), Enter.</summary>
    private static async Task Open(TestContext ctx)
    {
        await ctx.Key(Godot.Key.Escape);
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Down);
        await ctx.Key(Godot.Key.Enter);
    }
}
