using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Things on the Hero's Tile while blind, with the real Core in debug mode: three things wished for and
/// dropped, a blindfold put on, then ':' (as arriving on the Tile would). The Here panel lists what the
/// Hero feels with Pick up, and the Core's "Things that you feel here" window is answered at once; the
/// pick-up menu's lines are items (tiles with class icons) and a click marks, the next unmarks.
/// </summary>
public static class PickupTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("pickup", ctx.Rt("test_runtime_pickup"), TestContext.DefaultSize,
            m =>
            {
                m.DebugMode = true;
                m.Character = "role:Valkyrie,race:human,gender:female,align:neutral,pettype:none"; // no pet on the Tile
            });
        if (g == null)
            return;
        var main = g.Main;

        async Task Wish(string what)
        {
            main.SendKey(KeyCodes.Ctrl('w'));
            await g.Until(() => g.Snap.TextInput != null);
            main.Bridge.SendText(what);
            await g.Until(() => g.Snap.TextInput == null);
            await g.Quiet();
        }

        async Task Answer(string letter)
        {
            await g.Until(() => g.Snap.Menu != null);
            ctx.Root.PushInput(TestContext.KeyEvent(Key.A + (letter[0] - 'a'), letter[0]));
            await g.Quiet(0.5);
        }

        foreach (var wish in new[] { "dagger", "food ration", "ring mail" })
        {
            await Wish(wish);
            string letter = g.Snap.Invent.Last(it => it.Name.Contains(wish.Split(' ')[0])).Letter;
            main.SendKey('d');
            await Answer(letter);
        }
        await Wish("blindfold");
        main.SendKey('P');
        await Answer(g.Snap.Invent.First(it => it.Name.Contains("blindfold")).Letter);
        ctx.Check("pickup: the blindfold is on", g.Said.Any(s => s.Contains("can't see")), string.Join(" | ", g.Said.TakeLast(3)));

        g.Said.Clear();
        main.SendKey(':');
        await g.Quiet(1.0);
        ctx.Check("pickup: blind, the Core lets the Hero feel the things", g.Said.Any(s => s.Contains("try to feel")), string.Join(" | ", g.Said));
        ctx.Check("pickup: blind, the Here panel shows the three things",
            main.Here.Visible && g.Snap.Here.Count == 3 && main.Here.TitleText().Contains("3 things"),
            $"visible={main.Here.Visible} here={g.Snap.Here.Count} title='{main.Here.TitleText()}'");
        ctx.Check("pickup: blind, the Here panel offers Pick up",
            main.Here.ButtonTexts().Any(b => b.StartsWith("Pick up")), string.Join(",", main.Here.ButtonTexts()));
        ctx.Check("pickup: the \"Things that you feel here\" window is answered at once (the panel lists them)",
            g.Snap.Menu == null && !main.Menu.IsOpen(), g.Snap.Menu?.Items.FirstOrDefault()?.Text ?? "");

        main.SendKey(',');
        await g.Until(() => main.Menu.IsOpen());
        await g.Quiet(0.3);
        var items = g.Snap.Menu!.Items.Where(l => l.Selectable).ToList();
        ctx.Check("pickup: the Core's pick-up lines are items (so the menu draws them as tiles with class icons)", items.Count == 3 && items.All(l => l.IsObject),
            string.Join(",", items.Select(l => $"{l.Text}:{l.IsObject}")));
        await ctx.Shot("pickup_blind_menu");
        var r = main.Menu.LineRect(1);
        await ctx.Click(r.GetCenter());
        bool once = main.Menu.IsMarked(1);
        await ctx.Click(r.GetCenter());
        ctx.Check("pickup: a click marks a tile, the next unmarks it", once && !main.Menu.IsMarked(1) && main.Menu.IsOpen());
        main.Menu.Cancel();

        await g.End();
        await ctx.WaitSeconds(0.3); // the Core's last words, before the next suite's game
    }
}
