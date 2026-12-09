using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// A second game in the same process (a new game after the first one ends) must start.
/// The Core sets its own umask at start; it must not leak into folders the game creates later.
/// </summary>
public static class RestartTest
{
    private const string RtA = "user://test_restart_a";
    private const string RtB = "user://test_restart_b";
    private const string Probe = "user://test_restart_probe";

    public static async Task Run(TestContext ctx)
    {
        Repair(RtA);
        Repair(RtB);
        Repair(Probe);
        TestContext.WipeDir(RtA);
        TestContext.WipeDir(RtB);
        DirAccess.RemoveAbsolute(Probe);

        ctx.Check("restart: first game starts", await PlayAndStop(ctx, RtA));

        DirAccess.MakeDirRecursiveAbsolute(Probe);
        bool enterable;
        using (var f = Godot.FileAccess.Open(Probe + "/x", Godot.FileAccess.ModeFlags.Write))
            enterable = f != null;
        ctx.Check("restart: a folder made after a game can hold files", enterable,
            "mode " + Mode(Probe));
        if (!enterable)
            return; // the next game would panic and abort the whole run
        DirAccess.RemoveAbsolute(Probe + "/x");
        DirAccess.RemoveAbsolute(Probe);

        ctx.Check("restart: a second game in a fresh folder starts", await PlayAndStop(ctx, RtB));
    }

    private static async Task<bool> PlayAndStop(TestContext ctx, string rt)
    {
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = rt;
        int count = 0;
        ctx.Root.AddChild(main);
        main.Bridge.SnapshotReceived += (_, _) => count++;
        ulong end = Time.GetTicksMsec() + 5000;
        while (count == 0 && Time.GetTicksMsec() < end)
            await ctx.WaitFrame();
        main.Bridge.SaveAndStop();
        main.QueueFree();
        await ctx.WaitFrame();
        return count > 0;
    }

    private static string Mode(string path) =>
        System.Convert.ToString((int)Godot.FileAccess.GetUnixPermissions(ProjectSettings.GlobalizePath(path)), 8);

    // A red run leaves folders without the x bit; make them removable again.
    private static void Repair(string path)
    {
        string abs = ProjectSettings.GlobalizePath(path);
        if (!System.IO.Directory.Exists(abs))
            return;
        foreach (var d in System.IO.Directory.GetDirectories(abs, "*", System.IO.SearchOption.AllDirectories))
            System.IO.File.SetUnixFileMode(d, (System.IO.UnixFileMode)0b111_101_101);
        System.IO.File.SetUnixFileMode(abs, (System.IO.UnixFileMode)0b111_101_101);
    }
}
