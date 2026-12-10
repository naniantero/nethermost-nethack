using System;
using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// Headless C# test runner for Godot scene/rendering/integration tests.
/// Run: godot-mono --headless --path game -s res://Tests/TestRunner.cs -- [all|mesh|level|travel|smoke|text|getpos|sheet|pad|favs|hints|minimap|layout|restart|settings|hub|spells|menu|ring|door]
/// </summary>
public partial class TestRunner : SceneTree
{
    public override void _Initialize()
    {
        Callable.From(RunAsync).CallDeferred();
    }

    private async void RunAsync()
    {
        string suite = "all";
        var userArgs = OS.GetCmdlineUserArgs();
        if (userArgs.Length > 0)
            suite = userArgs[0].ToLowerInvariant();

        var ctx = new TestContext(this);
        // Other suites run without Newcomer hint cards (they take A on the map), and never touch the player's file.
        Main.HintsDefault = "user://test_hints_off.cfg";
        new NetHack3D.Core.NewcomerHints(ProjectSettings.GlobalizePath(Main.HintsDefault)).TurnOff();
        try
        {
            if (suite is "all" or "mesh")
                await MeshAndFogTests.RunAll(ctx);
            if (suite is "all" or "level")
                await LevelViewTests.RunAll(ctx);
            if (suite is "all" or "travel")
                await TravelAnimTest.Run(ctx);
            if (suite is "all" or "smoke")
                await SmokeTest.Run(ctx);
            if (suite is "all" or "text")
                await TextInputTest.Run(ctx);
            if (suite is "all" or "getpos")
                await GetposTest.Run(ctx);
            if (suite is "all" or "sheet")
                await CharacterSheetTest.Run(ctx);
            if (suite is "all" or "pad")
                await PadTest.Run(ctx);
            if (suite is "all" or "favs")
                await FavouritesTest.Run(ctx);
            if (suite is "all" or "hints")
                await HintsTest.Run(ctx);
            if (suite is "all" or "skill")
                await SkillTest.Run(ctx);
            if (suite is "all" or "minimap")
                await MinimapTest.Run(ctx);
            if (suite is "all" or "layout")
                await HudLayoutTest.Run(ctx);
            if (suite is "all" or "restart")
                await RestartTest.Run(ctx);
            if (suite is "all" or "settings")
                await SettingsTest.Run(ctx);
            if (suite is "all" or "hub")
                await HubTest.Run(ctx);
            if (suite is "all" or "menu")
                await MenuKeysTest.Run(ctx);
            if (suite is "all" or "spells")
                await SpellsTest.Run(ctx);
            if (suite is "all" or "ring")
                await RingKeysTest.Run(ctx);
            if (suite is "all" or "door")
                await DoorTest.Run(ctx);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"Unhandled test exception: {ex}");
            ctx.Check("no unhandled exception", false, ex.Message);
        }

        GD.Print(ctx.Fails == 0
            ? $"ALL PASSED ({ctx.Passes} checks)"
            : $"{ctx.Fails} FAILED ({ctx.Passes} passed)");
        Quit(ctx.Fails == 0 ? 0 : 1);
    }
}
