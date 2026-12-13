using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// Headless C# test runner for Godot scene/rendering/integration tests.
/// Run: godot-mono --headless --path game -s res://Tests/TestRunner.cs -- [all|&lt;suite&gt;], suite names in <see cref="Suites"/>.
/// </summary>
public partial class TestRunner : SceneTree
{
    private const string All = "all";

    /// <summary>Every suite, in the order <c>all</c> runs them.</summary>
    private static readonly (string Name, Func<TestContext, Task> Run)[] Suites =
    {
        ("mesh", MeshAndFogTests.RunAll),
        ("level", LevelViewTests.RunAll),
        ("parser", SnapshotParserTest.Run),
        ("travel", TravelAnimTest.Run),
        ("smoke", SmokeTest.Run),
        ("text", TextInputTest.Run),
        ("getpos", GetposTest.Run),
        ("sheet", CharacterSheetTest.Run),
        ("pad", PadTest.Run),
        ("favs", FavouritesTest.Run),
        ("hints", HintsTest.Run),
        ("skill", SkillTest.Run),
        ("layout", HudLayoutTest.Run),
        ("restart", RestartTest.Run),
        ("seed", SeedTest.Run),
        ("settings", SettingsTest.Run),
        ("title", TitleTest.Run),
        ("hub", HubTest.Run),
        ("menu", MenuKeysTest.Run),
        ("spells", SpellsTest.Run),
        ("ring", RingKeysTest.Run),
        ("door", DoorTest.Run),
        ("pickup", PickupTest.Run),
        ("phone", PhoneMenusTest.Run),
        ("agentview", AgentViewTest.Run),
    };

    public override void _Initialize()
    {
        Callable.From(RunAsync).CallDeferred();
    }

    private async void RunAsync()
    {
        string suite = All;
        var userArgs = OS.GetCmdlineUserArgs();
        if (userArgs.Length > 0)
            suite = userArgs[0].ToLowerInvariant();

        var chosen = suite == All ? Suites : Suites.Where(s => s.Name == suite).ToArray();
        if (chosen.Length == 0)
        {
            GD.PrintErr($"Unknown suite '{suite}'. Valid: {All}, {string.Join(", ", Suites.Select(s => s.Name))}");
            Quit(1);
            return;
        }

        var ctx = new TestContext(this);
        // Other suites run without Newcomer hint cards (they take A on the map), and never touch the player's file.
        Main.HintsDefault = ctx.RunFile("test_hints_off");
        new NetHack3D.Core.NewcomerHints(ProjectSettings.GlobalizePath(Main.HintsDefault)).TurnOff();
        Main.DisplayDefault = ctx.RunFile("test_display"); // Normal, the camera at the screen's own: the player's display stays theirs
        System.IO.File.Delete(ProjectSettings.GlobalizePath(Main.DisplayDefault));
        Main.LevelInfoDefault = ctx.RunFile("test_level_info"); // every tile: the player's fold stays theirs
        System.IO.File.Delete(ProjectSettings.GlobalizePath(Main.LevelInfoDefault));
        foreach (var (name, run) in chosen)
        {
            var before = Root.GetChildren();
            ctx.ResetShared();
            try
            {
                await run(ctx);
            }
            catch (Exception ex)
            {
                GD.PrintErr($"Unhandled exception in suite {name}: {ex}");
                ctx.Check($"{name}: threw {ex.GetType().Name}: {ex.Message}", false);
                // A suite frees its nodes only on its normal path: free what it left so the next suite starts clean.
                foreach (var n in Root.GetChildren())
                {
                    if (before.Contains(n))
                        continue;
                    Root.RemoveChild(n);
                    n.QueueFree();
                }
                await ctx.WaitFrame();
            }
        }

        ctx.RemoveRunPaths();

        if (ctx.Passes + ctx.Fails == 0)
        {
            GD.PrintErr($"Suite '{suite}' ran no checks");
            Quit(1);
            return;
        }

        string skipped = ctx.Skips == 0 ? "" : $", {ctx.Skips} skipped";
        GD.Print(ctx.Fails == 0
            ? $"ALL PASSED ({ctx.Passes} checks{skipped})"
            : $"{ctx.Fails} FAILED ({ctx.Passes} passed{skipped})");
        Quit(ctx.Fails == 0 ? 0 : 1);
    }
}
