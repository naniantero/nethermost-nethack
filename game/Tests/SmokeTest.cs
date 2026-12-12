using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D.Tests;

public static class SmokeTest
{
    private static InputEventMouseButton MakeMouse(Vector2 at, MouseButton btn, bool pressed) => new()
    {
        Position = at,
        ButtonIndex = btn,
        Pressed = pressed,
    };

    private static int GlyphNamed(string name) => TestContext.FirstGlyph(g => NetHackBridgeClient.GlyphName(g) == name);

    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("smoke", ctx.Rt("test_runtime"), TestContext.DefaultSize);
        if (g == null)
            return;
        var main = g.Main;

        var start = g.Snap.Hero;
        ctx.Check("smoke: HP bar shows", main.HudHp.Visible);
        ctx.Check("smoke: vitals show HP", main.Vitals.HpText() == $"{g.Snap.Hp} / {g.Snap.HpMax}", main.Vitals.HpText());
        ctx.Check("smoke: level info shows Dlvl 1", main.LevelInfo.Values()["dlvl"].AsString() == "1", main.LevelInfo.Values()["dlvl"].AsString());
        ctx.Check("smoke: invent carries wielded spear",
            g.Snap.Invent.Count > 0 && g.Snap.Invent[0].Letter == "a" && g.Snap.Invent[0].Slot == SlotId.Weapon
            && g.Snap.Invent[0].Name.Contains("spear"));

        int jc = GlyphNamed("jackal corpse");
        ctx.Check("smoke: corpse glyphs name species",
            NetHackBridgeClient.CorpseSpecies(-1) == -1 && jc >= 0
            && NetHackBridgeClient.MonsterName(NetHackBridgeClient.CorpseSpecies(jc)) == "jackal");

        foreach (string name in new[] { "werejackal", "wererat", "werewolf" })
        {
            var forms = new List<string>();
            for (int mon = 0; NetHackBridgeClient.MonsterName(mon) is { Length: > 0 } species; mon++)
                if (species == name)
                    forms.Add(LevelView.ModelId(mon));
            ctx.Check($"smoke: distinct {name} models",
                forms.SequenceEqual(new[] { name, name + "_human" })
                && forms.All(id => ResourceLoader.Exists(LevelView.ModelPath(id))));
        }

        bool moved = false;
        foreach (char ch in "hjklyubn")
        {
            main.Bridge.SendKey(ch);
            await g.NextSnap();
            if (g.Snap.Hero != start) { moved = true; break; }
        }
        ctx.Check("smoke: key moves Hero", moved, $"{start} -> {g.Snap.Hero}");

        var here = g.Snap.Hero;
        var target = new TilePos(-1, -1);
        int best = 0;
        for (int i = 0; i < g.Snap.Terrain.Length; i++)
        {
            var p = TilePos.FromIndex(i);
            int d = Math.Abs(p.X - here.X) + Math.Abs(p.Y - here.Y);
            if ((TerrainKind)g.Snap.Terrain[i] == TerrainKind.Floor && MapConstants.CanSee(g.Snap.Flags, i) && d > best)
            {
                best = d;
                target = p;
            }
        }
        if (main.Menu.IsOpen())
        {
            ctx.Root.PushInput(TestContext.KeyEvent(Key.Escape));
            await g.NextSnap();
        }
        for (int tries = 0; tries < 5 && g.Snap.Hero == here; tries++)
        {
            main.Bridge.SendClick(target.X, target.Y);
            for (int k = 0; k < 10; k++)
                if (!await g.NextSnap(1.0) || g.Snap.Hero == target) break;
        }
        ctx.Check("smoke: click travels", g.Snap.Hero != here, $"{here} -> {g.Snap.Hero}");

        var shown = main.Messages.Lines();
        ctx.Check("smoke: messages show in log", g.Said.Count > 0 && shown.Count == Math.Min(g.Said.Count, MessageLog.MAX_LINES));
        main.Messages.Clear();
        ctx.Check("smoke: Clear empties the log and its history", main.Messages.Lines().Count == 0 && main.Messages.History.Lines().Count == 0);

        main.SendKey('i');
        ctx.Check("smoke: i opens the Items view, no menu", main.Items.IsOpen() && !main.Menu.IsOpen());
        main.CloseViews();

        for (int f = 0; f < 40; f++) await ctx.WaitFrame();
        var me = main.Cam.UnprojectPosition(LevelView.TileCentre(g.Snap.Hero));
        ctx.Root.PushInput(MakeMouse(me, MouseButton.Right, true));
        var labels = main.Ring.Labels();
        ctx.Check("smoke: right click opens ring", main.Ring.IsOpen() && labels.Contains("Search"));
        int invIdx = labels.IndexOf("Inventory");
        var at = main.Ring.EntryPoint(invIdx);
        ctx.Hover(at);
        ctx.Root.PushInput(MakeMouse(at, MouseButton.Right, false));
        await ctx.WaitFrame();
        ctx.Check("smoke: drag & release on Inventory opens the Items view",
            !main.Ring.IsOpen() && !main.Menu.IsOpen() && main.Items.IsOpen());
        main.CloseViews();

        // A pointer Command that asks a direction: the compass ring opens on the Hero, its question beside it.
        main.Run(TileCommands.KeysEntry("Kick", KeyCodes.Ctrl('d')));
        await g.Until(() => main.Ring.IsOpen() && g.Snap.Prompt.Contains("direction"));
        Rect2 ringR = main.Ring.RingRect(), promptR = main.Messages.PromptRect();
        ctx.Check("smoke: a prompt's question sits PanelGap right of its ring, centred on it, on screen",
            main.Ring.IsOpen() && promptR.HasArea() && !promptR.Intersects(ringR)
                && Mathf.Abs(promptR.Position.X - ringR.End.X - HudTheme.PanelGap) < 1
                && Mathf.Abs(promptR.GetCenter().Y - ringR.GetCenter().Y) < 1 && promptR.End.X <= ctx.Root.Size.X,
            $"prompt {promptR} ring {ringR}");
        main.SendKey(KeyCodes.Esc);
        await g.Until(() => g.Snap.Prompt == "");
        main.Messages.PromptBeside(new Rect2(ctx.Root.Size.X - 320, 200, 300, 300)); // a ring at the right edge
        main.Messages.Apply(new Snapshot { Prompt = "In what direction?" });
        await ctx.WaitFrame();
        promptR = main.Messages.PromptRect();
        ctx.Check("smoke: with no room right of the ring, the question sits PanelGap left of it",
            Mathf.Abs(promptR.End.X - (ctx.Root.Size.X - 320 - HudTheme.PanelGap)) < 1, $"prompt {promptR}");
        main.Messages.PromptBeside(null);
        main.Messages.Apply(new Snapshot());

        var col = main.Items;
        void Verb(string letter, string verb)
        {
            main.OpenView(HubTab.Items);
            col.SelectLetter(letter);
            col.PickVerb(System.Array.IndexOf(col.VerbLabels(), verb));
        }
        var loose = g.Snap.Invent.FirstOrDefault(it => it.Slot == "" && !ItemsList.IsGold(it.ItemClass));
        if (loose != null)
        {
            string dropLetter = loose.Letter;
            Verb(dropLetter, "Drop");
            ctx.Check("smoke: a verb closes the Items view", !col.IsOpen());
            await g.Until(() => !g.Snap.Invent.Any(it => it.Letter == dropLetter));
            ctx.Check("smoke: inventory Drop works", !g.Snap.Invent.Any(it => it.Letter == dropLetter));
        }
        else
        {
            const string why = "nothing loose in the start kit to drop";
            ctx.Skip("smoke: a verb closes the Items view", why);
            ctx.Skip("smoke: inventory Drop works", why);
        }

        Verb("a", "Unwield");
        await g.Until(() => g.Snap.Invent.Any(it => it.Letter == "a" && it.Slot == ""));
        ctx.Check("smoke: inventory Unwield works", g.Snap.Invent.Any(it => it.Letter == "a" && it.Slot == ""));

        Verb("a", "Wield");
        await g.Until(() => g.Snap.Invent.Any(it => it.Letter == "a" && it.Slot == SlotId.Weapon));
        ctx.Check("smoke: inventory Wield works", g.Snap.Invent.Any(it => it.Letter == "a" && it.Slot == SlotId.Weapon));

        main._UnhandledInput(TestContext.KeyEvent(Key.Escape, (char)KeyCodes.Esc));
        ctx.Check("smoke: Esc opens the Hub", main.Hub.IsOpen());
        main._UnhandledInput(TestContext.KeyEvent(Key.Escape, (char)KeyCodes.Esc));
        ctx.Check("smoke: Esc again closes it", !main.Hub.IsOpen());

        string turnBefore = g.Snap.Status.GetValueOrDefault("time", "");
        main._UnhandledInput(TestContext.KeyEvent(Key.F1));
        ctx.Check("smoke: F1 opens Favourites", main.Favs.IsOpen());
        await g.Quiet();
        ctx.Check("smoke: opening Favourites takes no turn", g.Snap.Status.GetValueOrDefault("time", "") == turnBefore);
        main._UnhandledInput(TestContext.KeyEvent(Key.F1));
        ctx.Check("smoke: F1 again closes it", !main.Favs.IsOpen());

        main._UnhandledInput(TestContext.KeyEvent(Key.S));
        await g.Until(() => g.Snap.Status.GetValueOrDefault("time", "") != turnBefore);
        ctx.Check("smoke: s searches", g.Snap.Status.GetValueOrDefault("time", "") != turnBefore);

        if (loose != null)
        {
            int hadCount = g.Snap.Invent.Count;
            main._UnhandledInput(TestContext.KeyEvent(Key.Comma, ','));
            await g.Until(() => g.Snap.Invent.Count > hadCount);
            ctx.Check("smoke: , picks up", g.Snap.Invent.Count > hadCount);
        }
        else
            ctx.Skip("smoke: , picks up", "nothing was dropped to pick up");

        main.Bridge.SaveAndStop();
        var saves = DirAccess.GetFilesAt(main.RuntimeDir + "/save");
        ctx.Check("smoke: quit does Background save", saves.Length > 0, string.Join(", ", saves));

        await g.End();
    }
}
