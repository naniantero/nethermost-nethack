using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace NetHack3D.Tests;

/// <summary>
/// A second game in the same process (a new game after the first one ends) must start.
/// The Core sets its own umask at start; it must not leak into folders the game creates later.
/// Lock files a killed game left behind (its process gone) don't stop the next one: after ten of them
/// the Core used to say "Too many hacks running now" and take the process down.
/// </summary>
public static class RestartTest
{
    private const string RtA = "user://test_restart_a";
    private const string RtB = "user://test_restart_b";
    private const string Probe = "user://test_restart_probe";
    private const string RtC = "user://test_restart_locks";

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

        // Ten lock sets of games long gone, and one of a running process (pid 1), as a killed game leaves them.
        Repair(RtC);
        TestContext.WipeDir(RtC);
        DirAccess.MakeDirRecursiveAbsolute(RtC);
        string abs = ProjectSettings.GlobalizePath(RtC);
        foreach (char c in "abcdefghij")
        {
            WriteLock(System.IO.Path.Combine(abs, $"{c}lock.0"), 0x7FFFFFF0);
            WriteLock(System.IO.Path.Combine(abs, $"{c}lock.1"), 0);
        }
        WriteLock(System.IO.Path.Combine(abs, "zlock.0"), 1);
        ctx.Check("restart: a game starts over ten lock sets of dead games", await PlayAndStop(ctx, RtC));
        ctx.Check("restart: the dead games' lock files are gone",
            System.IO.Directory.GetFiles(abs, "?lock.*").Select(System.IO.Path.GetFileName).SequenceEqual(new[] { "zlock.0" }),
            string.Join(",", System.IO.Directory.GetFiles(abs, "?lock.*").Select(System.IO.Path.GetFileName)));
        System.IO.File.Delete(System.IO.Path.Combine(abs, "zlock.0"));
    }

    /// <summary>A lock file as the Core writes it: the owner's pid first, then level data.</summary>
    private static void WriteLock(string path, int pid)
    {
        var bytes = new byte[64];
        System.BitConverter.GetBytes(pid).CopyTo(bytes, 0);
        System.IO.File.WriteAllBytes(path, bytes);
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
