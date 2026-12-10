using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The pad on the map, end to end with the real Core: A shows the Tile's commands in the Here panel, the
/// D-pad no longer walks (↑ opens Favourites), the left stick does; the full map through the Hub
/// (Start, ↓, A) moves its cursor with the D-pad and travels with A.
/// </summary>
public static class PadTest
{
    private const string Rt = "user://test_runtime_pad";

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Snapshot? snap = null;
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            count++;
        };

        async Task<bool> NextSnap(double timeout = 5.0)
        {
            int before = count;
            ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
            while ((count == before || (snap != null && snap.Step) || main.IsStepping()) && Time.GetTicksMsec() < end)
                await ctx.WaitFrame();
            await ctx.WaitFrame();
            return count != before && snap != null && !snap.Step;
        }

        async Task Pad(JoyButton b)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
        }

        ctx.Check("pad: Core starts", await NextSnap());
        await ctx.WaitSeconds(0.3);

        await Pad(JoyButton.A);
        ctx.Check("pad: A on the map shows the Tile's commands in the Here panel, Back the only button",
            main.Here.OtherOpen() && !main.Ring.IsOpen() && main.Here.OtherLabels().Contains("Search")
                && main.Here.ButtonTexts().Count == 1 && main.Here.ButtonTexts()[0].StartsWith("Back"),
            string.Join("|", main.Here.ButtonTexts()));
        ctx.Check("pad: the list's first line has the pad focus",
            main.GetViewport().GuiGetFocusOwner() is Button fb && fb.Text == main.Here.OtherLabels()[0].AsString());
        await Pad(JoyButton.B);
        ctx.Check("pad: B goes back to the Here panel's things and buttons",
            !main.Here.OtherOpen() && main.Here.ButtonTexts()[^1].StartsWith("Other…"));

        var start = snap!.Hero;
        await Pad(JoyButton.DpadLeft);
        await Pad(JoyButton.DpadRight);
        await NextSnap(0.5);
        ctx.Check("pad: the D-pad does not walk on the map", snap!.Hero == start, snap.Hero.ToString());
        await Pad(JoyButton.DpadUp);
        ctx.Check("pad: D-pad ↑ opens Favourites", main.Favs.IsOpen());
        await Pad(JoyButton.B);
        ctx.Check("pad: B closes Favourites", !main.Favs.IsOpen());

        // The left stick walks: push it toward a free floor tile until the Hero moves.
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            int i = (start.Y + dy) * MapConstants.Cols + start.X + dx;
            if (snap!.Terrain[i] != (byte)TerrainKind.Floor || snap.GClass[i] != (byte)GlyphClass.Terrain)
                continue;
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = dx != 0 ? JoyAxis.LeftX : JoyAxis.LeftY, AxisValue = dx + dy });
            for (int n = 0; n < 10 && snap!.Hero == start; n++)
                if (!await NextSnap(0.5))
                    break;
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = dx != 0 ? JoyAxis.LeftX : JoyAxis.LeftY, AxisValue = 0 });
            await NextSnap(0.5);
            break;
        }
        ctx.Check("pad: the left stick walks", snap!.Hero != start, snap.Hero.ToString());

        var at = snap!.Hero;
        await Pad(JoyButton.Start);
        await Pad(JoyButton.DpadDown);
        await Pad(JoyButton.A);
        ctx.Check("full map: the pad cursor starts on the Hero", main.MapScreen.IsOpen() && main.MapScreen.PadCursor == at,
            $"{main.MapScreen.PadCursor} vs {at}");
        ctx.Check("full map: no tip before the cursor rests", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        await ctx.WaitSeconds(MapScreen.TipDelay + 0.2);
        string atName = TileCommands.Describe(snap!, at, NetHack3D.Bridge.NetHackBridgeClient.GlyphName);
        ctx.Check("full map: a resting cursor shows the tile's tip",
            atName != "" && main.MapScreen.ShownTip().StartsWith(atName), $"'{main.MapScreen.ShownTip()}' vs '{atName}'");
        ctx.Check("full map: the tip's hint line has no A: (A travels)", !main.MapScreen.ShownTip().Contains("A:"), main.MapScreen.ShownTip());
        await Pad(JoyButton.DpadLeft);
        ctx.Check("full map: moving the cursor hides the tip", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());
        ctx.Check("full map: the D-pad moves the cursor",
            main.MapScreen.PadCursor == new TilePos(at.X - 1, at.Y), $"{main.MapScreen.PadCursor}");
        await NextSnap(0.5);
        ctx.Check("full map: the D-pad does not walk", snap!.Hero == at, snap.Hero.ToString());
        await Pad(JoyButton.RightShoulder);
        ctx.Check("full map: RB moves on to the next view, Items", !main.MapScreen.IsOpen() && main.Items.IsOpen());
        await Pad(JoyButton.LeftShoulder);
        ctx.Check("full map: LB comes back to it", main.MapScreen.IsOpen() && !main.Items.IsOpen());
        await Pad(JoyButton.B);
        ctx.Check("full map: B closes it", !main.MapScreen.IsOpen());
        ctx.Check("full map: closing it hides the tip", main.MapScreen.ShownTip() == "", main.MapScreen.ShownTip());

        await Pad(JoyButton.Start);
        await Pad(JoyButton.DpadDown);
        await Pad(JoyButton.A);
        ctx.Check("pad: Start, D-pad ↓, A opens the full map through the Hub", main.MapScreen.IsOpen() && main.MapScreen.PadCursor == at,
            $"{main.MapScreen.PadCursor}");
        // A travels to a free neighbouring floor tile.
        TilePos? step = null;
        foreach (var (dx, dy, b) in new[] { (-1, 0, JoyButton.DpadLeft), (1, 0, JoyButton.DpadRight), (0, -1, JoyButton.DpadUp), (0, 1, JoyButton.DpadDown) })
        {
            int i = (at.Y + dy) * MapConstants.Cols + at.X + dx;
            if (snap.Terrain[i] == (byte)TerrainKind.Floor && snap.GClass[i] == (byte)GlyphClass.Terrain)
            {
                await Pad(b);
                step = new TilePos(at.X + dx, at.Y + dy);
                break;
            }
        }
        if (step is TilePos target)
        {
            await Pad(JoyButton.A);
            ctx.Check("full map: A closes it", !main.MapScreen.IsOpen());
            for (int i = 0; i < 10 && snap!.Hero != target; i++)
                if (!await NextSnap(1.0))
                    break;
            ctx.Check("full map: A travels to the cursor", snap!.Hero == target, $"{snap.Hero} vs {target}");
        }
        else
        {
            const string why = "no free floor beside the Hero";
            ctx.Skip("full map: A closes it", why);
            ctx.Skip("full map: A travels to the cursor", why);
            await Pad(JoyButton.B);
        }
        ctx.Check("pad: the full map is closed", !main.MapScreen.IsOpen());

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
