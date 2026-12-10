using System;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public sealed class TestContext
{
    public SceneTree Tree { get; }
    public Window Root => Tree.Root;
    public int Fails { get; private set; }
    public int Passes { get; private set; }
    public int Skips { get; private set; }

    public TestContext(SceneTree tree)
    {
        Tree = tree;
    }

    public void Check(string name, bool ok, string detail = "")
    {
        GD.Print((ok ? "✅ " : "❌ ") + name + (detail.Length == 0 ? "" : $" ({detail})"));
        if (ok)
            Passes++;
        else
            Fails++;
    }

    /// <summary>A check this run could not reach (random map, Core state): printed and counted, so a smaller total says why.</summary>
    public void Skip(string name, string reason)
    {
        GD.Print($"⏭ {name}: {reason}");
        Skips++;
    }

    public async Task WaitFrame()
    {
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    public async Task WaitSeconds(double seconds)
    {
        await Tree.ToSignal(Tree.CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    public static byte[] FilledBytes(byte value)
    {
        var arr = new byte[MapConstants.TileCount];
        System.Array.Fill(arr, value);
        return arr;
    }

    public static int[] FilledInts(int value)
    {
        var arr = new int[MapConstants.TileCount];
        System.Array.Fill(arr, value);
        return arr;
    }

    public static Dictionary MakeSnap(
        byte[]? terrain = null,
        byte[]? flags = null,
        Vector2I? hero = null,
        int depth = 1,
        int dnum = 0,
        Godot.Collections.Array? events = null)
    {
        return new Dictionary
        {
            ["terrain"] = terrain ?? FilledBytes((byte)TerrainKind.Floor),
            ["flags"] = flags ?? FilledBytes((byte)(TileFlags.Seen | TileFlags.CanSee | TileFlags.Lit)),
            ["hero"] = hero ?? new Vector2I(3, 5),
            ["chars"] = new int[MapConstants.TileCount],
            ["gclass"] = new byte[MapConstants.TileCount],
            ["color"] = new byte[MapConstants.TileCount],
            ["monsters"] = FilledInts(-1),
            ["glyphs"] = FilledInts(-1),
            ["lights"] = new Godot.Collections.Array(),
            ["depth"] = depth,
            ["dnum"] = dnum,
            ["events"] = events ?? new Godot.Collections.Array(),
            ["hp"] = 16,
            ["hp_max"] = 16,
        };
    }

    public static void WipeDir(string path)
    {
        using var d = DirAccess.Open(path);
        if (d == null)
            return;
        d.ListDirBegin();
        string name = d.GetNext();
        while (name.Length > 0)
        {
            string full = path + "/" + name;
            if (d.CurrentIsDir())
                WipeDir(full);
            DirAccess.RemoveAbsolute(full);
            name = d.GetNext();
        }
    }
}
