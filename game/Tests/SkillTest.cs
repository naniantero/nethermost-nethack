using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// A skill that can rise (#enhance) with the real Core in debug mode: the Core's "You feel more
/// confident" message (fed to Main's SkillAdvance, as no quick fight earns one) marks the level
/// diamond and puts Enhance first among the Hero's commands; a click on the diamond reaches the
/// Core's #enhance; "Current skills:" or a raise takes the mark away.
/// </summary>
public static class SkillTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("skill", ctx.Rt("test_runtime_skill"), TestContext.DefaultSize, m => m.DebugMode = true);
        if (g == null)
            return;
        var main = g.Main;
        ctx.Check("skill: no mark at the start", !main.Vitals.CanEnhance);

        main.Skills.Note(new Snapshot { Messages = new[] { "You feel more confident in your weapon skills." } });
        var before = g.Snap;
        main.SendKey('s'); // any turn: the next Snapshot shows it
        await g.Until(() => g.Snap != before);
        ctx.Check("skill: the level diamond is marked", main.Vitals.CanEnhance);
        await ctx.Shot("skill_diamond_1280");

        // Pad A: the Hero's own commands (the Here panel's Other… on the start staircase), Enhance first.
        await ctx.Pad(JoyButton.A);
        var labels = main.Here.OtherOpen() ? main.Here.OtherLabels() : main.Ring.Labels();
        ctx.Check("skill: pad A lists Enhance first among the Hero's commands",
            labels.Count > 0 && labels[0].AsString() == "Enhance", string.Join("|", labels));
        main.Here.CloseOther();
        main.Ring.Close();
        await ctx.WaitFrame();

        // A click on the diamond: the Core's #enhance (debug mode asks "Advance skills without practice?" first).
        var diamond = main.Vitals.GetGlobalRect();
        var at = new Vector2(diamond.GetCenter().X, diamond.Position.Y + 26);
        await ctx.Click(at);
        bool asked = await g.Until(() => g.Snap.Prompt.Contains("without practice") || g.Snap.Menu != null);
        ctx.Check("skill: a click on the diamond runs #enhance", asked, $"prompt '{g.Snap.Prompt}' menu '{g.Snap.Menu?.Prompt}'");
        if (g.Snap.Prompt.Contains("without practice"))
        {
            main.SendKey('n');
            await g.Until(() => g.Snap.Menu != null);
        }
        ctx.Check("skill: the Core shows its skills menu", g.Snap.Menu?.Prompt.StartsWith("Current skills:") == true || g.Snap.Menu?.Prompt.StartsWith("Pick a skill to advance:") == true,
            g.Snap.Menu?.Prompt ?? "(none)");
        if (g.Snap.Menu?.Prompt.StartsWith("Current skills:") == true)
            ctx.Check("skill: \"Current skills:\" (nothing to raise) takes the mark away", !main.Vitals.CanEnhance);
        else if (g.Snap.Menu?.Prompt.StartsWith("Pick a skill to advance:") == true)
            ctx.Skip("skill: \"Current skills:\" (nothing to raise) takes the mark away", "the Core offers a skill to raise");
        main.SendKey(27);
        await g.Until(() => g.Snap.Menu == null);

        main.Skills.Note(new Snapshot { Messages = new[] { "You feel more confident in your weapon skills." } });
        main.Skills.Note(new Snapshot { Messages = new[] { "You are now more skilled in long sword." } });
        before = g.Snap;
        main.SendKey('s');
        await g.Until(() => g.Snap != before);
        ctx.Check("skill: a raise takes the mark away", !main.Vitals.CanEnhance);
        ctx.Check("skill: no Enhance among the Hero's commands then",
            TileCommands.ForTile(g.Snap, g.Snap.Hero, null, main.Skills.Ready).All(e => e.Label != "Enhance"));

        await g.End();
    }
}
