using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Main menu and Settings: the Hub's Main menu (Esc, ↓ ↓, Enter) and pad Select open the
/// Main menu (Resume, New game, Settings, Save and quit, one under another); Esc or B closes it; Settings is a choice
/// in it, and Settings' Back (Esc, B) goes back to it. An Esc that something else is waiting for (the
/// Command ring) stays there. Settings' Newcomer hints rows turn the hints back on and show seen ones
/// again, saved across a restart.
/// </summary>
public static class SettingsTest
{
    private const string Rt = "user://test_runtime_settings";
    private const string HintsFile = "user://test_settings_hints.cfg";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        new NetHack3D.Core.NewcomerHints(ProjectSettings.GlobalizePath(HintsFile)).TurnOff();
        ctx.Root.Size = new Vector2I(1280, 800);

        var main = await Start(ctx);
        await Key(ctx, Godot.Key.Escape);
        await Key(ctx, Godot.Key.Down);
        ctx.Check("menu: ↓ in the Hub lights Map", main.Hub.Highlighted() == HubTab.Map && !main.Hub.MenuLit());
        await Key(ctx, Godot.Key.Down);
        ctx.Check("menu: ↓ again lights Main menu under the rose", main.Hub.MenuLit());
        await Key(ctx, Godot.Key.Up);
        ctx.Check("menu: ↑ goes back to Map", !main.Hub.MenuLit() && main.Hub.Highlighted() == HubTab.Map);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("menu: Enter on it opens the Main menu, the Hub closes", main.MainMenu.IsOpen() && !main.Hub.IsOpen() && !main.Settings.IsOpen());
        ctx.Check("menu: it opens on Resume", main.MainMenu.Highlighted() == MainMenuView.Choice.Resume, main.MainMenu.Highlighted().ToString());
        ctx.Check("menu: Resume shows the Hub's mark", HudButton.Marked(main.MainMenu.ChoiceButton(MainMenuView.Choice.Resume)));
        await ctx.WaitSeconds(0.3);
        await Shot(ctx, "main_menu_1280");
        await Key(ctx, Godot.Key.Up);
        ctx.Check("menu: ↑ on the first stays there", main.MainMenu.Highlighted() == MainMenuView.Choice.Resume);
        await Key(ctx, Godot.Key.Down);
        ctx.Check("menu: ↓ lights New game", main.MainMenu.Highlighted() == MainMenuView.Choice.NewGame
            && !HudButton.Marked(main.MainMenu.ChoiceButton(MainMenuView.Choice.Resume)));
        await Key(ctx, Godot.Key.Down);
        ctx.Check("menu: ↓ again lights Settings", main.MainMenu.Highlighted() == MainMenuView.Choice.Settings);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("menu: Enter on Settings opens Settings in its place", main.Settings.IsOpen() && !main.MainMenu.IsOpen());
        ctx.Check("settings: the cursor starts on Newcomer hints", main.Settings.CursorText() == "Off", main.Settings.CursorText());
        await ctx.WaitSeconds(0.1);
        await Shot(ctx, "settings_1280");
        await Key(ctx, Godot.Key.Tab);
        await Key(ctx, Godot.Key.Tab);
        ctx.Check("settings: Tab walks on to Back", main.Settings.CursorText() == "Back", main.Settings.CursorText());
        await Key(ctx, Godot.Key.Tab, shift: true);
        ctx.Check("settings: Shift-Tab goes back to Reset", main.Settings.CursorText() == "Reset", main.Settings.CursorText());
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("settings: Esc goes back to the Main menu, on Settings",
            !main.Settings.IsOpen() && main.MainMenu.IsOpen() && main.MainMenu.Highlighted() == MainMenuView.Choice.Settings);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("menu: Esc closes it, back to the game", !main.MainMenu.IsOpen() && !main.Settings.IsOpen() && !main.Hub.IsOpen());
        await Open(ctx);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("menu: Enter with no move picks Resume", !main.MainMenu.IsOpen() && !main.Settings.IsOpen());

        await Pad(ctx, JoyButton.A);
        ctx.Check("settings: (A opens the Other… commands)", main.Here.OtherOpen());
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("settings: Esc with the Other… commands open closes the list, opens nothing",
            !main.Here.OtherOpen() && !main.MainMenu.IsOpen() && !main.Hub.IsOpen());

        // ── Tab on the map: the Here panel's buttons ──
        ctx.Check("keys: (the Here panel shows at the start)", main.Here.Visible);
        await Key(ctx, Godot.Key.Tab);
        string primary = main.Here.CursorText();
        ctx.Check("keys: Tab on the map puts the cursor on the Here panel's Primary", main.Here.KeysOn() && primary != "" && primary != "Other…", primary);
        for (int i = 0; i < 6 && main.Here.CursorText() != "Other…"; i++)
            await Key(ctx, Godot.Key.Tab);
        ctx.Check("keys: Tab walks on to Other…", main.Here.CursorText() == "Other…", main.Here.CursorText());
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("keys: Enter presses it; the cursor goes to the first command",
            main.Here.OtherOpen() && main.Here.KeysOn() && main.Here.CursorText() == main.Here.OtherLabels()[0].AsString(), main.Here.CursorText());
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("keys: Esc goes back from Other…, keeping the keys", !main.Here.OtherOpen() && main.Here.CursorText() == primary, main.Here.CursorText());
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("keys: Esc again gives the keys back, opens nothing", !main.Here.KeysOn() && !main.Hub.IsOpen());
        await Key(ctx, Godot.Key.Tab);
        HudButton.NoteDevice(new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left });
        ctx.Check("keys: a click takes the cursor away", !main.Here.KeysOn());
        await Key(ctx, Godot.Key.Tab);
        await Key(ctx, Godot.Key.Escape);
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("keys: Esc on the map, with no cursor, opens the Hub", main.Hub.IsOpen());
        await Key(ctx, Godot.Key.Escape);
        await Key(ctx, Godot.Key.Tab);
        await Key(ctx, Godot.Key.S);
        ctx.Check("keys: a game key takes the cursor away", !main.Here.KeysOn());

        await Pad(ctx, JoyButton.Back);
        ctx.Check("menu: Back on the map opens the Main menu", main.MainMenu.IsOpen());
        var at = main.CurrentSnapshot!.Hero;
        await Pad(ctx, JoyButton.DpadRight);
        await ctx.WaitSeconds(0.4);
        ctx.Check("menu: the D-pad does not walk behind it", main.CurrentSnapshot!.Hero == at);
        await Pad(ctx, JoyButton.DpadDown);
        await Pad(ctx, JoyButton.DpadDown);
        await Pad(ctx, JoyButton.A);
        ctx.Check("menu: D-pad ↓ ↓ and A open Settings", main.Settings.IsOpen());
        await Pad(ctx, JoyButton.B);
        ctx.Check("settings: B goes back to the Main menu", !main.Settings.IsOpen() && main.MainMenu.IsOpen());
        await Pad(ctx, JoyButton.B);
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
        main.QueueFree();
        await ctx.WaitFrame();

        main = await Start(ctx);
        await Open(ctx);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Enter);
        if (main.Hints.IsOpen()) // a hint other than start may have come; the test needs start
            main.Hints.PressGotIt();
        ctx.Check("settings: hints On is read back after a restart", main.Settings.HintsText() == "On", main.Settings.HintsText());
        await Key(ctx, Godot.Key.Down); // from Newcomer hints down to Reset
        await Key(ctx, Godot.Key.Enter);
        await Key(ctx, Godot.Key.Escape);
        await Key(ctx, Godot.Key.Escape);
        await ctx.WaitFrame();
        ctx.Check("settings: Show seen hints again brings the start card back once closed",
            main.Hints.ShownId() == "start", main.Hints.ShownId());

        await NewGame(ctx, main);
        await SaveAndQuit(ctx, main);
    }

    /// <summary>New game asks "Abandon this game?" (No lit); No and Esc go back; Yes throws the game away and starts a new one.</summary>
    private static async Task NewGame(TestContext ctx, Main main)
    {
        if (main.Hints.IsOpen())
            main.Hints.PressGotIt();
        await Open(ctx);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("new game: Enter on New game asks first, No lit", main.MainMenu.IsOpen() && main.MainMenu.Asking() && !main.MainMenu.YesLit());
        await ctx.WaitSeconds(0.1);
        await Shot(ctx, "main_menu_new_game_1280");
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("new game: Esc goes back to the list, on New game",
            main.MainMenu.IsOpen() && !main.MainMenu.Asking() && main.MainMenu.Highlighted() == MainMenuView.Choice.NewGame);
        await Key(ctx, Godot.Key.Enter);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("new game: Enter twice answers No: back to the list", main.MainMenu.IsOpen() && !main.MainMenu.Asking());
        await Pad(ctx, JoyButton.A);
        await Pad(ctx, JoyButton.B);
        ctx.Check("new game: B on the question goes back to the list", main.MainMenu.IsOpen() && !main.MainMenu.Asking());

        var messages = new System.Collections.Generic.List<string>();
        main.Bridge.SnapshotReceived += (s, _) => messages.AddRange(s.Messages);
        await Key(ctx, Godot.Key.Enter);
        await Key(ctx, Godot.Key.Down);
        ctx.Check("new game: ↓ lights Yes", main.MainMenu.YesLit());
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("new game: Yes closes the menu", !main.MainMenu.IsOpen());
        ulong end = Time.GetTicksMsec() + 5000;
        while (!messages.Any(m => m.Contains("welcome")) && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        ctx.Check("new game: a new game starts (not a restore)",
            messages.Any(m => m.Contains("welcome to NetHack")) && !messages.Any(m => m.Contains("welcome back")),
            string.Join(" | ", messages.Take(6)));
        ctx.Check("new game: the Core runs", main.Bridge.IsRunning());
        string save = ProjectSettings.GlobalizePath(Rt + "/save");
        ctx.Check("new game: the old game's save is gone", !System.IO.Directory.EnumerateFiles(save).Any(),
            string.Join(",", System.IO.Directory.GetFiles(save)));
        await ctx.WaitSeconds(0.3);
        if (main.Hints.IsOpen())
            main.Hints.PressGotIt();
    }

    /// <summary>Save and quit saves the game, closes the app, and the next start restores it.</summary>
    private static async Task SaveAndQuit(TestContext ctx, Main main)
    {
        bool quit = false;
        main.QuitApp = () => quit = true;
        await Open(ctx);
        ctx.Check("menu: open for Save and quit", main.MainMenu.IsOpen());
        string save = ProjectSettings.GlobalizePath(Rt + "/save");
        ctx.Check("settings: (no save while the game runs: the Core took it on restore)",
            !System.IO.Directory.EnumerateFiles(save).Any());
        for (int i = 0; i < 3; i++)
            await Key(ctx, Godot.Key.Down);
        ctx.Check("menu: Save and quit is last", main.MainMenu.Highlighted() == MainMenuView.Choice.Quit);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("settings: Save and quit closes the app", quit);
        ctx.Check("settings: Save and quit leaves a save file",
            System.IO.Directory.EnumerateFiles(save).Any(), string.Join(",", System.IO.Directory.GetFiles(save)));
        ctx.Check("settings: Save and quit stops the Core", !main.Bridge.IsRunning());
        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>The Main menu from the map by keys: Esc (the Hub), ↓ ↓ (Map, then Main menu under the rose), Enter.</summary>
    private static async Task Open(TestContext ctx)
    {
        await Key(ctx, Godot.Key.Escape);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Enter);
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
        ctx.Check("settings: Core starts", count > 0);
        return main;
    }

    private static async Task Key(TestContext ctx, Key k, bool shift = false)
    {
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = k, ShiftPressed = shift, Unicode = k is >= Godot.Key.A and <= Godot.Key.Z ? 'a' + (k - Godot.Key.A) : 0 });
        await ctx.WaitFrame();
        ctx.Root.PushInput(new InputEventKey { Pressed = false, Keycode = k, ShiftPressed = shift });
        await ctx.WaitFrame();
    }

    /// <summary>A screenshot into $HUB_SHOTS, when set.</summary>
    private static async Task Shot(TestContext ctx, string name)
    {
        string dir = OS.GetEnvironment("HUB_SHOTS");
        if (dir == "")
            return;
        await ctx.WaitSeconds(0.4);
        ctx.Root.GetTexture().GetImage().SavePng($"{dir}/{name}.png");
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
