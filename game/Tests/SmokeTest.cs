using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class SmokeTest
{
    private const string Rt = "user://test_runtime";

    private static InputEventKey MakeKey(uint unicode, Key keycode = Key.None) => new()
    {
        Pressed = true,
        Unicode = unicode,
        Keycode = keycode,
    };

    private static InputEventMouseButton MakeMouse(Vector2 at, MouseButton btn, bool pressed) => new()
    {
        Position = at,
        ButtonIndex = btn,
        Pressed = pressed,
    };

    private static InputEventMouseMotion MakeMotion(Vector2 at) => new() { Position = at };

    private static int GlyphNamed(string name)
    {
        for (int g = 0; g < 20000; g++)
        {
            if (NetHackBridgeClient.GlyphName(g) == name)
                return g;
        }
        return -1;
    }

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1280, 800); // a real screen: in the headless 64×64 window the hero sits under the corner buttons
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Snapshot? snap = null;
        int count = 0;
        var said = new List<string>();

        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            count++;
            said.AddRange(s.Messages);
        };

        async Task<bool> NextSnap(double timeout = 5.0)
        {
            int before = count;
            ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
            while ((count == before || (snap != null && snap.Step) || main.IsStepping()) && Time.GetTicksMsec() < end)
                await ctx.WaitFrame();
            return count != before && snap != null && !snap.Step && !main.IsStepping();
        }

        async Task Until(Func<bool> cond, int max = 6)
        {
            for (int i = 0; i < max; i++)
            {
                if (!await NextSnap() || cond())
                    return;
            }
        }

        ctx.Check("smoke: Core starts and publishes Snapshot", await NextSnap());
        if (snap == null)
        {
            main.QueueFree();
            return;
        }

        var start = snap.Hero;
        ctx.Check("smoke: Hero on Level", start.X > 0, start.ToString());
        ctx.Check("smoke: HP bar shows", main.HudHp.Visible);
        ctx.Check("smoke: vitals show HP", main.Vitals.HpText() == $"{snap.Hp} / {snap.HpMax}", main.Vitals.HpText());
        ctx.Check("smoke: level info shows Dlvl 1", main.LevelInfo.Values()["dlvl"].AsString() == "Dlvl 1");
        ctx.Check("smoke: invent carries wielded spear",
            snap.Invent.Count > 0 && snap.Invent[0].Letter == "a" && snap.Invent[0].Slot == "weapon"
            && snap.Invent[0].Name.Contains("spear"));

        int jc = GlyphNamed("jackal corpse");
        ctx.Check("smoke: corpse glyphs name species",
            NetHackBridgeClient.CorpseSpecies(-1) == -1 && jc >= 0
            && NetHackBridgeClient.MonsterName(NetHackBridgeClient.CorpseSpecies(jc)) == "jackal");

        bool moved = false;
        foreach (char ch in "hjklyubn")
        {
            main.Bridge.SendKey(ch);
            await NextSnap();
            if (snap.Hero != start) { moved = true; break; }
        }
        ctx.Check("smoke: key moves Hero", moved, $"{start} -> {snap.Hero}");

        var here = snap.Hero;
        var target = new TilePos(-1, -1);
        int best = 0;
        for (int i = 0; i < snap.Terrain.Length; i++)
        {
            var p = new TilePos(i % MapConstants.Cols, i / MapConstants.Cols);
            int d = Math.Abs(p.X - here.X) + Math.Abs(p.Y - here.Y);
            if ((TerrainKind)snap.Terrain[i] == TerrainKind.Floor && (snap.Flags[i] & (byte)TileFlags.CanSee) != 0 && d > best)
            {
                best = d;
                target = p;
            }
        }
        if (main.Menu.IsOpen())
        {
            ctx.Root.PushInput(MakeKey(0, Key.Escape));
            await NextSnap();
        }
        for (int tries = 0; tries < 5 && snap.Hero == here; tries++)
        {
            main.Bridge.SendClick(target.X, target.Y);
            for (int k = 0; k < 10; k++)
                if (!await NextSnap(1.0) || snap.Hero == target) break;
        }
        ctx.Check("smoke: click travels", snap.Hero != here, $"{here} -> {snap.Hero}");

        int wantTorches = LightLayout.Torches(main.Level.KnownTerrain, snap.Flags).Count;
        int visibleLights = main.Level.Lights.Count(l => l.Visible);
        int casters = main.Level.Lights.Count(l => l.Visible && l.ShadowEnabled);
        ctx.Check("smoke: lit area gets torches", visibleLights >= wantTorches);
        ctx.Check("smoke: shadow casters bounded", casters <= snap.Lights.Count + LevelView.TorchShadows);

        var shown = main.Messages.Lines();
        ctx.Check("smoke: messages show in log", said.Count > 0 && shown.Count == Math.Min(said.Count, MessageLog.MAX_LINES));

        main.SendKey('i');
        ctx.Check("smoke: i opens the Items view, no menu", main.Items.IsOpen() && !main.Menu.IsOpen());
        main.CloseViews();

        for (int f = 0; f < 40; f++) await ctx.WaitFrame();
        var me = main.Cam.UnprojectPosition(new Vector3(snap.Hero.X, 0, snap.Hero.Y));
        ctx.Root.PushInput(MakeMouse(me, MouseButton.Right, true));
        var labels = main.Ring.Labels();
        ctx.Check("smoke: right click opens ring", main.Ring.IsOpen() && labels.Contains("Search"));
        int invIdx = labels.IndexOf("Inventory");
        var at = main.Ring.EntryPoint(invIdx);
        ctx.Root.PushInput(MakeMotion(at));
        ctx.Root.PushInput(MakeMouse(at, MouseButton.Right, false));
        await ctx.WaitFrame();
        ctx.Check("smoke: drag & release on Inventory opens the Items view",
            !main.Ring.IsOpen() && !main.Menu.IsOpen() && main.Items.IsOpen());
        main.CloseViews();

        var col = main.Items;
        void Verb(string letter, string verb)
        {
            main.OpenView(HubTab.Items);
            col.SelectLetter(letter);
            col.PickVerb(System.Array.IndexOf(col.VerbLabels(), verb));
        }
        var loose = snap.Invent.FirstOrDefault(it => it.Slot == "" && it.ItemClass != "$");
        if (loose != null)
        {
            string dropLetter = loose.Letter;
            Verb(dropLetter, "Drop");
            ctx.Check("smoke: a verb closes the Items view", !col.IsOpen());
            await Until(() => !snap.Invent.Any(it => it.Letter == dropLetter));
            ctx.Check("smoke: inventory Drop works", !snap.Invent.Any(it => it.Letter == dropLetter));
        }

        Verb("a", "Unwield");
        await Until(() => snap.Invent.Any(it => it.Letter == "a" && it.Slot == ""));
        ctx.Check("smoke: inventory Unwield works", snap.Invent.Any(it => it.Letter == "a" && it.Slot == ""));

        Verb("a", "Wield");
        await Until(() => snap.Invent.Any(it => it.Letter == "a" && it.Slot == "weapon"));
        ctx.Check("smoke: inventory Wield works", snap.Invent.Any(it => it.Letter == "a" && it.Slot == "weapon"));

        main._UnhandledInput(MakeKey(27, Key.Escape));
        ctx.Check("smoke: Esc opens the Hub", main.Hub.IsOpen());
        main._UnhandledInput(MakeKey(27, Key.Escape));
        ctx.Check("smoke: Esc again closes it", !main.Hub.IsOpen());

        string turnBefore = snap.Status.GetValueOrDefault("time", "");
        main._UnhandledInput(MakeKey(0, Key.F1));
        ctx.Check("smoke: F1 opens Favourites", main.Favs.IsOpen());
        await ctx.WaitSeconds(0.3);
        ctx.Check("smoke: opening Favourites takes no turn", snap.Status.GetValueOrDefault("time", "") == turnBefore);
        main._UnhandledInput(MakeKey(0, Key.F1));
        ctx.Check("smoke: F1 again closes it", !main.Favs.IsOpen());

        main._UnhandledInput(MakeKey('s', Key.S));
        await Until(() => snap.Status.GetValueOrDefault("time", "") != turnBefore);
        ctx.Check("smoke: s searches", snap.Status.GetValueOrDefault("time", "") != turnBefore);

        int hadCount = snap.Invent.Count;
        main._UnhandledInput(MakeKey(',', Key.Comma));
        await Until(() => snap.Invent.Count > hadCount);
        ctx.Check("smoke: , picks up", snap.Invent.Count > hadCount);

        main.Bridge.SaveAndStop();
        var saves = DirAccess.GetFilesAt(Rt + "/save");
        ctx.Check("smoke: quit does Background save", saves.Length > 0, string.Join(", ", saves));

        main.QueueFree();
        await ctx.WaitFrame();
    }
}
