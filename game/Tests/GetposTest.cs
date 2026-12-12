using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// getpos and the full map, end to end with the real Core through the Bridge.
/// </summary>
public static class GetposTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("getpos", ctx.Rt("test_runtime_getpos"), TestContext.WideSize, m => m.DebugMode = true); // ^F maps for travel
        if (g == null)
            return;
        var main = g.Main;
        ctx.Check("getpos: none in normal play", g.Snap.Getpos == null, $"{g.Snap.Getpos}");

        // `;` asks for a spot: the Core waits in getpos with its cursor on the Hero.
        var hero = g.Snap.Hero;
        main.SendKey(';');
        await g.NextSnap();
        if (g.Snap.Menu != null) // the Core's one-time farlook tip comes first
        {
            main.SendMenu(System.Array.Empty<int>());
            await g.NextSnap();
        }
        ctx.Check("getpos: `;` publishes the cursor on the Hero", g.Snap.Getpos == hero,
            $"{g.Snap.Getpos} vs {hero} menu={g.Snap.Menu?.Items.Count} prompt={g.Snap.Prompt}");

        // A key the Core handles moves its cursor; the new spot is published.
        main.SendKey('l');
        await g.NextSnap();
        ctx.Check("getpos: a move key moves the published cursor",
            g.Snap.Getpos == new TilePos(hero.X + 1, hero.Y), $"{g.Snap.Getpos}");

        // A click picks a spot and ends getpos.
        main.Bridge.SendClick(hero.X, hero.Y);
        await g.NextSnap();
        ctx.Check("getpos: a click picks the spot and ends getpos",
            g.Snap.Getpos == null && g.Snap.Messages.Count > 0, $"{g.Snap.Getpos} {string.Join(" | ", g.Snap.Messages)}");

        // ESC cancels.
        main.SendKey(';');
        await g.NextSnap();
        main.SendKey(KeyCodes.Esc);
        await g.NextSnap();
        ctx.Check("getpos: ESC cancels", g.Snap.Getpos == null && g.Snap.Prompt.Length == 0, $"{g.Snap.Getpos} '{g.Snap.Prompt}'");

        // ---- UI ----
        // Ctrl-M opens the full-screen map; Esc closes it.
        ctx.Root.PushInput(TestContext.KeyEvent(Key.M, ctrl: true));
        await ctx.WaitFrame();
        ctx.Check("getpos: Ctrl-M opens the full-screen map", main.MapScreen.IsOpen());
        // Early in a Level the map frames the explored part large, the Hero in it, not all 80 × 21 small.
        await ctx.Settle();
        var frame = main.MapScreen.View.Frame;
        var mapRect = main.MapScreen.View.GetGlobalRect();
        ctx.Check("getpos: the full map frames the explored part, not all 80 × 21, the Hero in it",
            frame.Cols < MapConstants.Cols && frame.Contains(g.Snap.Hero)
                && mapRect.HasPoint(main.MapScreen.View.PointOf(g.Snap.Hero)), $"{frame} in {mapRect}");
        ctx.Root.PushInput(TestContext.KeyEvent(Key.Escape));
        await ctx.WaitFrame();
        ctx.Check("getpos: Esc closes the full-screen map", !main.MapScreen.IsOpen());

        // getpos opens the tile cursor and the info line; hovering a tile moves the cursor.
        hero = g.Snap.Hero;
        main.SendKey(';');
        await g.NextSnap();
        ctx.Check("getpos: the cursor opens on the Hero with an info line",
            main.Getpos.IsOpen() && main.Getpos.Cursor?.At == hero && main.Getpos.InfoText().Length > 0,
            $"{main.Getpos.IsOpen()} {main.Getpos.Cursor?.At} '{main.Getpos.InfoText()}'");
        Rect2 box = main.Getpos.BoxRect();
        float stackTop = main.Here.Visible ? main.Here.GetGlobalRect().Position.Y : main.Vitals.ShownRect().Position.Y;
        ctx.Check("getpos: the info line sits PanelGap above the bottom centre's stack (the Here panel, or the vitals)",
            Mathf.Abs(stackTop - box.End.Y - HudTheme.PanelGap) < 1,
            $"box {box} vitals {main.Vitals.ShownRect()} here {main.Here.Visible} {main.Here.GetGlobalRect()}");
        var next = new TilePos(hero.X + 1, hero.Y);
        main.MapScreen.View.Hover(next);
        await ctx.WaitFrame();
        ctx.Check("getpos: pointing at the full map moves the cursor", main.Getpos.Cursor?.At == next, $"{main.Getpos.Cursor?.At}");

        // On the full map in getpos the pad moves getpos's cursor, not a map cursor of its own.
        await ctx.Pad(JoyButton.Back);
        ctx.Check("getpos: Back opens the full map with no pad cursor of its own",
            main.MapScreen.IsOpen() && main.MapScreen.PadCursor == null, $"{main.MapScreen.PadCursor}");
        ctx.Check("getpos: in getpos the full map shows the whole Level: unexplored spots can be picked",
            main.MapScreen.View.Frame is { X: 0, Y: 0, Cols: MapConstants.Cols, Rows: MapConstants.Rows }, $"{main.MapScreen.View.Frame}");
        await ctx.Pad(JoyButton.DpadDown);
        var below = new TilePos(next.X, next.Y + 1);
        ctx.Check("getpos: the D-pad on the full map moves getpos's cursor",
            main.Getpos.Cursor?.At == below && main.MapScreen.PadCursor == null && main.MapScreen.View.Cursor == below,
            $"{main.Getpos.Cursor?.At} {main.MapScreen.PadCursor} {main.MapScreen.View.Cursor}");
        await ctx.Pad(JoyButton.Back);
        ctx.Check("getpos: Back closes the full map, getpos goes on", !main.MapScreen.IsOpen() && main.Getpos.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Key.Escape));
        await g.NextSnap();
        ctx.Check("getpos: Esc closes the cursor", !main.Getpos.IsOpen() && g.Snap.Getpos == null);

        // `;` then the info line's Select button picks the cursor's tile.
        main.SendKey(';');
        await g.NextSnap();
        main.Getpos.ConfirmButton.EmitSignal(BaseButton.SignalName.Pressed);
        await g.NextSnap();
        ctx.Check("getpos: the Select button picks the tile", !main.Getpos.IsOpen() && g.Snap.Getpos == null && g.Snap.Messages.Count > 0,
            string.Join(" | ", g.Snap.Messages));

        // Travel: `_` then `>` puts the cursor on the stairs down, typed as the agent port types (agent-tester issue 06);
        // the same after a count. The level mapped first (wizard mode) so the stairs are known.
        main.SendKey(KeyCodes.Ctrl('f'));
        await g.NextSnap();
        int downAt = System.Array.IndexOf(g.Snap.Terrain, (byte)TerrainKind.StairsDown);
        var down = TilePos.FromIndex(downAt);
        async Task Type(string keys)
        {
            foreach (char c in keys)
                await ctx.Key((Key)c, c);
            await g.Until(() => g.Snap.Getpos != null, 2);
        }
        foreach (var (keys, name) in new[] { ("_>", "_ >"), ("20_>", "a count, then _ >") })
        {
            await Type(keys);
            ctx.Check($"getpos: {name} puts travel's cursor on the stairs down",
                downAt >= 0 && g.Snap.Getpos == down, $"{g.Snap.Getpos} vs {down}; prompt '{g.Snap.Prompt}' said {string.Join(" | ", g.Snap.Messages)}");
            main.SendKey(KeyCodes.Esc);
            await g.Until(() => g.Snap.Getpos == null, 2);
        }

        main.Bridge.SaveAndStop();
        await g.End();
    }
}
