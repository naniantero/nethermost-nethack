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
    private const string Rt = "user://test_runtime_skill";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1280, 800);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        main.DebugMode = true;
        ctx.Root.AddChild(main);
        Snapshot? snap = null;
        main.Bridge.SnapshotReceived += (s, _) => snap = s;

        async Task<bool> Until(System.Func<bool> ok, double seconds = 5)
        {
            ulong until = Time.GetTicksMsec() + (ulong)(seconds * 1000);
            while (!(ok() && snap is { Step: false } && !main.IsStepping()) && Time.GetTicksMsec() < until)
                await ctx.WaitFrame();
            await ctx.WaitSeconds(0.1);
            return ok();
        }

        ctx.Check("skill: Core starts", await Until(() => snap != null));
        if (snap == null)
        {
            main.QueueFree();
            return;
        }
        ctx.Check("skill: no mark at the start", !main.Vitals.CanEnhance);

        main.Skills.Note(new Snapshot { Messages = new[] { "You feel more confident in your weapon skills." } });
        var before = snap;
        main.SendKey('s'); // any turn: the next Snapshot shows it
        await Until(() => snap != before);
        ctx.Check("skill: the level diamond is marked", main.Vitals.CanEnhance);
        string shots = OS.GetEnvironment("HUD_SHOTS");
        if (shots != "")
        {
            await ctx.WaitSeconds(0.3);
            ctx.Root.GetTexture().GetImage().SavePng($"{shots}/skill_diamond_1280.png");
        }

        // Pad A: the Hero's own commands (the Here panel's Other… on the start staircase), Enhance first.
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = false });
        for (int i = 0; i < 3; i++)
            await ctx.WaitFrame();
        var labels = main.Here.OtherOpen() ? main.Here.OtherLabels() : main.Ring.Labels();
        ctx.Check("skill: pad A lists Enhance first among the Hero's commands",
            labels.Count > 0 && labels[0].AsString() == "Enhance", string.Join("|", labels));
        main.Here.CloseOther();
        main.Ring.Close();
        await ctx.WaitFrame();

        // A click on the diamond: the Core's #enhance (debug mode asks "Advance skills without practice?" first).
        var diamond = main.Vitals.GetGlobalRect();
        var at = new Vector2(diamond.GetCenter().X, diamond.Position.Y + 26);
        main.GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        main.GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true });
        main.GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false });
        bool asked = await Until(() => snap!.Prompt.Contains("without practice") || snap.Menu != null);
        ctx.Check("skill: a click on the diamond runs #enhance", asked, $"prompt '{snap!.Prompt}' menu '{snap.Menu?.Prompt}'");
        if (snap.Prompt.Contains("without practice"))
        {
            main.SendKey('n');
            await Until(() => snap!.Menu != null);
        }
        ctx.Check("skill: the Core shows its skills menu", snap!.Menu?.Prompt.StartsWith("Current skills:") == true || snap.Menu?.Prompt.StartsWith("Pick a skill to advance:") == true,
            snap.Menu?.Prompt ?? "(none)");
        if (snap.Menu?.Prompt.StartsWith("Current skills:") == true)
            ctx.Check("skill: \"Current skills:\" (nothing to raise) takes the mark away", !main.Vitals.CanEnhance);
        else if (snap.Menu?.Prompt.StartsWith("Pick a skill to advance:") == true)
            ctx.Skip("skill: \"Current skills:\" (nothing to raise) takes the mark away", "the Core offers a skill to raise");
        main.SendKey(27);
        await Until(() => snap!.Menu == null);

        main.Skills.Note(new Snapshot { Messages = new[] { "You feel more confident in your weapon skills." } });
        main.Skills.Note(new Snapshot { Messages = new[] { "You are now more skilled in long sword." } });
        before = snap;
        main.SendKey('s');
        await Until(() => snap != before);
        ctx.Check("skill: a raise takes the mark away", !main.Vitals.CanEnhance);
        ctx.Check("skill: no Enhance among the Hero's commands then",
            TileCommands.ForTile(snap!, snap!.Hero, null, main.Skills.Ready).All(e => e.Label != "Enhance"));

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
