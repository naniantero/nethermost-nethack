using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Settings menu: the Hub's Settings (Esc, ↓ ↓, Enter), pad Select and the ≡ button open it; Esc or B closes it; an Esc
/// that something else is waiting for (the Command ring) stays there. Its Newcomer hints rows turn
/// the hints back on and show seen ones again, saved across a restart.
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
        ctx.Check("settings: ↓ in the Hub lights Map", main.Hub.Highlighted() == HubTab.Map && !main.Hub.SettingsLit());
        await Key(ctx, Godot.Key.Down);
        ctx.Check("settings: ↓ again lights Settings under the rose", main.Hub.SettingsLit());
        await Key(ctx, Godot.Key.Up);
        ctx.Check("settings: ↑ goes back to Map", !main.Hub.SettingsLit() && main.Hub.Highlighted() == HubTab.Map);
        await Key(ctx, Godot.Key.Down);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("settings: Enter on it opens Settings, the Hub closes", main.Settings.IsOpen() && !main.Hub.IsOpen());
        ctx.Check("settings: the cursor starts on Resume, the Primary", main.Settings.CursorText() == "Resume", main.Settings.CursorText());
        await Key(ctx, Godot.Key.Tab);
        ctx.Check("settings: Tab moves it on to Save and quit", main.Settings.CursorText() == "Save and quit", main.Settings.CursorText());
        await Key(ctx, Godot.Key.Tab, shift: true);
        await Key(ctx, Godot.Key.Tab, shift: true);
        ctx.Check("settings: Shift-Tab goes back past Resume", main.Settings.CursorText() == "Reset", main.Settings.CursorText());
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("settings: Esc closes it, back to the game", !main.Settings.IsOpen() && !main.Hub.IsOpen());
        await Open(ctx);
        await Key(ctx, Godot.Key.Enter);
        ctx.Check("settings: Enter with no Tab presses Resume", !main.Settings.IsOpen());

        await Pad(ctx, JoyButton.A);
        ctx.Check("settings: (A opens the Other… commands)", main.Here.OtherOpen());
        await Key(ctx, Godot.Key.Escape);
        ctx.Check("settings: Esc with the Other… commands open closes the list, opens nothing",
            !main.Here.OtherOpen() && !main.Settings.IsOpen() && !main.Hub.IsOpen());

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
        ctx.Check("settings: Back on the map opens Settings", main.Settings.IsOpen());
        var at = main.CurrentSnapshot!.Hero;
        await Pad(ctx, JoyButton.DpadRight);
        await ctx.WaitSeconds(0.4);
        ctx.Check("settings: the D-pad does not walk behind it", main.CurrentSnapshot!.Hero == at);
        await Pad(ctx, JoyButton.B);
        ctx.Check("settings: B closes it", !main.Settings.IsOpen());

        main.MenuButton.EmitSignal(BaseButton.SignalName.Pressed);
        await ctx.WaitFrame();
        ctx.Check("settings: the ⚙ button opens it", main.Settings.IsOpen());
        ctx.Check("settings: hints show Off (turned off before)", main.Settings.HintsText() == "Off", main.Settings.HintsText());
        main.Settings.PressHints();
        ctx.Check("settings: pressing Newcomer hints turns them On", main.Settings.HintsText() == "On", main.Settings.HintsText());
        main.Settings.Close();
        main.QueueFree();
        await ctx.WaitFrame();

        main = await Start(ctx);
        await Open(ctx);
        if (main.Hints.IsOpen()) // a hint other than start may have come; the test needs start
            main.Hints.PressGotIt();
        ctx.Check("settings: hints On is read back after a restart", main.Settings.HintsText() == "On", main.Settings.HintsText());
        await Key(ctx, Godot.Key.Up); // from Resume up to Reset
        await Key(ctx, Godot.Key.Enter);
        await Key(ctx, Godot.Key.Escape);
        await ctx.WaitFrame();
        ctx.Check("settings: Show seen hints again brings the start card back once closed",
            main.Hints.ShownId() == "start", main.Hints.ShownId());

        await SaveAndQuit(ctx, main);
    }

    /// <summary>Save and quit saves the game, closes the app, and the next start restores it.</summary>
    private static async Task SaveAndQuit(TestContext ctx, Main main)
    {
        bool quit = false;
        main.QuitApp = () => quit = true;
        await Open(ctx);
        ctx.Check("settings: open for Save and quit", main.Settings.IsOpen());
        string save = ProjectSettings.GlobalizePath(Rt + "/save");
        ctx.Check("settings: (no save while the game runs: the Core took it on restore)",
            !System.IO.Directory.EnumerateFiles(save).Any());
        main.Settings.PressQuit();
        await ctx.WaitFrame();
        ctx.Check("settings: Save and quit closes the app", quit);
        ctx.Check("settings: Save and quit leaves a save file",
            System.IO.Directory.EnumerateFiles(save).Any(), string.Join(",", System.IO.Directory.GetFiles(save)));
        ctx.Check("settings: Save and quit stops the Core", !main.Bridge.IsRunning());
        main.QueueFree();
        await ctx.WaitFrame();
    }

    /// <summary>Settings from the map by keys: Esc (the Hub), ↓ ↓ (Map, then Settings under the rose), Enter.</summary>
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
