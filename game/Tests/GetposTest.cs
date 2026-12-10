using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// getpos and the minimap, end to end with the real Core through the Bridge.
/// </summary>
public static class GetposTest
{
    private const string Rt = "user://test_runtime_getpos";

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

        ctx.Check("getpos: Core starts", await NextSnap());
        ctx.Check("getpos: none in normal play", snap?.Getpos == null, $"{snap?.Getpos}");

        // `;` asks for a spot: the Core waits in getpos with its cursor on the Hero.
        var hero = snap!.Hero;
        main.SendKey(';');
        await NextSnap();
        if (snap?.Menu != null) // the Core's one-time farlook tip comes first
        {
            main.SendMenu(System.Array.Empty<int>());
            await NextSnap();
        }
        ctx.Check("getpos: `;` publishes the cursor on the Hero", snap?.Getpos == hero,
            $"{snap?.Getpos} vs {hero} menu={snap?.Menu?.Items.Count} prompt={snap?.Prompt}");

        // A key the Core handles moves its cursor; the new spot is published.
        main.SendKey('l');
        await NextSnap();
        ctx.Check("getpos: a move key moves the published cursor",
            snap?.Getpos == new TilePos(hero.X + 1, hero.Y), $"{snap?.Getpos}");

        // A click picks a spot and ends getpos.
        main.Bridge.SendClick(hero.X, hero.Y);
        await NextSnap();
        ctx.Check("getpos: a click picks the spot and ends getpos",
            snap?.Getpos == null && snap!.Messages.Count > 0, $"{snap?.Getpos} {string.Join(" | ", snap?.Messages ?? System.Array.Empty<string>())}");

        // ESC cancels.
        main.SendKey(';');
        await NextSnap();
        main.SendKey(27);
        await NextSnap();
        ctx.Check("getpos: ESC cancels", snap?.Getpos == null && snap!.Prompt.Length == 0, $"{snap?.Getpos} '{snap?.Prompt}'");

        // ---- UI ----
        ctx.Check("getpos: the minimap shows the Hero",
            main.Minimap.Visible && main.Minimap.Model?.Markers.Any(m => m.Kind == MinimapMarkerKind.Hero && m.At == snap!.Hero) == true);

        // Ctrl-M opens the full-screen map; Esc closes it.
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.M, CtrlPressed = true });
        await ctx.WaitFrame();
        ctx.Check("getpos: Ctrl-M opens the full-screen map", main.MapScreen.IsOpen());
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.Escape });
        await ctx.WaitFrame();
        ctx.Check("getpos: Esc closes the full-screen map", !main.MapScreen.IsOpen());

        // getpos opens the tile cursor and the info line; hovering a tile moves the cursor.
        hero = snap!.Hero;
        main.SendKey(';');
        await NextSnap();
        ctx.Check("getpos: the cursor opens on the Hero with an info line",
            main.Getpos.IsOpen() && main.Getpos.Cursor?.At == hero && main.Getpos.InfoText().Length > 0,
            $"{main.Getpos.IsOpen()} {main.Getpos.Cursor?.At} '{main.Getpos.InfoText()}'");
        Rect2 box = main.Getpos.BoxRect();
        ctx.Check("getpos: the info line sits PanelGap above the vitals, clear of the Here panel",
            Mathf.Abs(main.Vitals.ShownRect().Position.Y - box.End.Y - HudTheme.PanelGap) < 1
                && !(main.Here.Visible && box.Intersects(main.Here.GetGlobalRect())),
            $"box {box} vitals {main.Vitals.ShownRect()} here {main.Here.Visible} {main.Here.GetGlobalRect()}");
        var next = new TilePos(hero.X + 1, hero.Y);
        main.Minimap.SetHoverForTest(next);
        await ctx.WaitFrame();
        ctx.Check("getpos: pointing at the minimap moves the cursor", main.Getpos.Cursor?.At == next, $"{main.Getpos.Cursor?.At}");

        // On the full map in getpos the pad moves getpos's cursor, not a map cursor of its own.
        async Task Pad(JoyButton b)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
            await ctx.WaitFrame();
            await ctx.WaitFrame();
        }
        await Pad(JoyButton.Back);
        ctx.Check("getpos: Back opens the full map with no pad cursor of its own",
            main.MapScreen.IsOpen() && main.MapScreen.PadCursor == null, $"{main.MapScreen.PadCursor}");
        await Pad(JoyButton.DpadDown);
        var below = new TilePos(next.X, next.Y + 1);
        ctx.Check("getpos: the D-pad on the full map moves getpos's cursor",
            main.Getpos.Cursor?.At == below && main.MapScreen.PadCursor == null && main.MapScreen.View.Cursor == below,
            $"{main.Getpos.Cursor?.At} {main.MapScreen.PadCursor} {main.MapScreen.View.Cursor}");
        await Pad(JoyButton.Back);
        ctx.Check("getpos: Back closes the full map, getpos goes on", !main.MapScreen.IsOpen() && main.Getpos.IsOpen());
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Keycode = Key.Escape });
        await NextSnap();
        ctx.Check("getpos: Esc closes the cursor", !main.Getpos.IsOpen() && snap?.Getpos == null);

        // `;` then the info line's Select button picks the cursor's tile.
        main.SendKey(';');
        await NextSnap();
        main.Getpos.ConfirmButton.EmitSignal(BaseButton.SignalName.Pressed);
        await NextSnap();
        ctx.Check("getpos: the Select button picks the tile", !main.Getpos.IsOpen() && snap?.Getpos == null && snap!.Messages.Count > 0,
            string.Join(" | ", snap?.Messages ?? System.Array.Empty<string>()));

        // Clicking a tile on the minimap travels there.
        var target = FarFloor(snap!);
        if (target.HasValue)
        {
            main.Minimap.ClickForTest(target.Value);
            for (int i = 0; i < 20 && snap!.Hero != target.Value; i++)
                if (!await NextSnap(1.0))
                    break;
            ctx.Check("getpos: clicking the minimap travels there", snap!.Hero == target.Value, $"{snap.Hero} vs {target}");
        }
        else
        {
            GD.Print("skipped getpos: clicking the minimap travels there (no remembered floor 3+ tiles away)");
        }

        main.Bridge.SaveAndStop();
        main.QueueFree();
        await ctx.WaitFrame();
    }

    // A remembered floor tile 3+ tiles from the Hero, nothing on it.
    private static TilePos? FarFloor(Snapshot s)
    {
        for (int i = 0; i < MapConstants.TileCount; i++)
        {
            var p = new TilePos(i % MapConstants.Cols, i / MapConstants.Cols);
            int d = System.Math.Max(System.Math.Abs(p.X - s.Hero.X), System.Math.Abs(p.Y - s.Hero.Y));
            if (d >= 3 && s.Terrain[i] == (byte)TerrainKind.Floor && s.Glyphs[i] >= 0
                && s.GClass[i] == (byte)GlyphClass.Terrain && (s.Flags[i] & (byte)TileFlags.Seen) != 0)
                return p;
        }
        return null;
    }
}
