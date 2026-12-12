using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;
using NetHack3D.Testers;

namespace NetHack3D.Tests;

/// <summary>
/// The agent testers' view of a real game: the HUD read as text (<see cref="HudWalker"/>), with no Snapshot names and
/// no wizard-mode traces.
/// </summary>
public static class AgentViewTest
{
    public static async Task Run(TestContext ctx)
    {
        var game = await ctx.StartGame("agentview", ctx.Rt("test_runtime_agentview"), TestContext.DefaultSize,
            m => { m.Character = TestContext.Wizard; m.DebugMode = true; });
        if (game == null) return;
        var walker = new HudWalker();

        var (text, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the plain HUD lists vitals, level and message log sections",
            text.Contains("[vitals]") && text.Contains("[level]"), text);

        var view = text.Split('\n').FirstOrDefault(l => l.StartsWith("[view]")) ?? "";
        ctx.Check("agentview: the view sees a creature (the kitten)", view.Contains("a creature"), view);
        var leaked = Names(game.Snap).Where(w => view.Split(' ', '·').Contains(w)).ToList();
        ctx.Check("agentview: no Snapshot names leak", leaked.Count == 0, string.Join(",", leaked) + " in " + view);

        var tipped = new TextureRect { TooltipText = "Hungry", CustomMinimumSize = new Vector2(24, 24), Size = new Vector2(24, 24) };
        ctx.Root.AddChild(tipped);
        await ctx.Settle();
        var (withIcon, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: an icon with a tip reads as its tip", withIcon.Contains("icon \"Hungry\""), withIcon);
        tipped.QueueFree();

        await ctx.Pad(JoyButton.Start);
        await ctx.Settle();
        var (hub, ids) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the Hub lists its choices with ids",
            hub.Contains("[hub") && hub.Contains('#') && ids.Count > 0 && ids.Values.All(c => c.IsVisibleInTree()), hub);
        await ctx.Pad(JoyButton.B);
        await ctx.Settle();

        await ctx.Key(Godot.Key.Numbersign, '#');
        foreach (var ch in "wiz")
            await ctx.Key(Godot.Key.A + (ch - 'a'), ch);
        await ctx.Settle();
        var (ext, _) = walker.Walk(ctx.Root, game.Snap);
        ctx.Check("agentview: the # list is on screen", ext.Contains("[text prompt"), ext);
        ctx.Check("agentview: no wizard command shows in the # list", !ext.Contains("wizwish") && !ext.Contains("wizmap"), ext);
        for (int i = 0; i < 3 && game.Main.TextInput.IsOpen(); i++)
            await ctx.Key(Godot.Key.Escape); // the first Esc may only clear the typed text
        ctx.Check("agentview: Esc closes the # list", !game.Main.TextInput.IsOpen());

        await game.End();
    }

    private static string[] Names(Snapshot s) => Enumerable.Range(0, s.Glyphs.Length)
        .Where(i => s.Monsters[i] >= 0 || s.GClass[i] == (byte)GlyphClass.Object)
        .SelectMany(i => NetHackBridgeClient.GlyphName(s.Glyphs[i]).Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
        .Where(w => w.Length > 2) // "of", "a": they appear in the view's own words
        .Distinct().ToArray();
}
