using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;
using Array = Godot.Collections.Array;

namespace NetHack3D.Tests;

/// <summary>
/// <see cref="SnapshotParser"/> without a Core: a Dictionary shaped as the Bridge sends it (<see cref="TestContext.MakeSnap"/>
/// plus every other key the parser reads, each field a value of its own) comes back field by field in the typed Snapshot,
/// so a key renamed in SnapshotParser fails here instead of as a distant -- smoke failure.
/// </summary>
public static class SnapshotParserTest
{
    public static Task Run(TestContext ctx)
    {
        var snap = Filled();
        var s = SnapshotParser.Parse(snap);
        var keys = new HashSet<string>();
        void Check(string name, bool ok, params string[] read)
        {
            ctx.Check($"parser: {name}", ok, ok ? "" : $"keys {string.Join(", ", read)}");
            keys.UnionWith(read);
        }

        Check("terrain comes back", s.Terrain.SequenceEqual(snap["terrain"].AsByteArray()), "terrain");
        Check("flags come back", s.Flags.SequenceEqual(snap["flags"].AsByteArray()), "flags");
        Check("glyph classes come back", s.GClass.SequenceEqual(snap["gclass"].AsByteArray()), "gclass");
        Check("colours come back", s.Color.SequenceEqual(snap["color"].AsByteArray()), "color");
        Check("characters come back", s.Chars.SequenceEqual(snap["chars"].AsInt32Array()), "chars");
        Check("monsters come back", s.Monsters.SequenceEqual(snap["monsters"].AsInt32Array()), "monsters");
        Check("glyphs come back", s.Glyphs.SequenceEqual(snap["glyphs"].AsInt32Array()), "glyphs");
        Check("the hero's Tile, depth and dungeon come back", s.Hero == new TilePos(12, 4) && s.Depth == 3 && s.Dnum == 2,
            "hero", "depth", "dnum");
        Check("hit points and their maximum come back", s.Hp == 9 && s.HpMax == 16, "hp", "hp_max");
        Check("the serial and the step flag come back", s.Serial == 41 && s.Step, "serial", "step");
        Check("light sources come back", s.Lights.SequenceEqual(new[] { new LightSource(30, 12, 1) }), "lights");
        Check("combat events come back", s.Events.SequenceEqual(new[] { new CombatEvent("hit", 5, 6, 4, 7, 9) }), "events");
        Check("vanishes come back", s.Vanishes.SequenceEqual(new[] { new MonsterVanish(10, 5, 14, 6, 3) }), "vanishes");
        Check("the pack comes back",
            s.Invent.SequenceEqual(new[] { new InventoryItem("a", ")", 1234, ")", 6, 2, "uncursed", "weapon in hand", "long sword") }),
            "invent");
        Check("what is here comes back, without letters or slots",
            s.Here.SequenceEqual(new[] { new InventoryItem("", "%", 77, "%", 2, 3, "", "", "3 apples") })
            && s.HereTotal == 4 && s.HereFeature == "fountain", "here", "here_total", "here_feature");
        Check("status fields come back", s.Status.Count == 2 && s.Status["hp"] == "9" && s.Status["gold"] == "40", "status");
        Check("status colours come back", s.StatusInfo.Count == 1 && s.StatusInfo["hp"] == new StatusFieldInfo(1, 56, -1),
            "status_info");
        Check("conditions come back", s.Conditions.SequenceEqual(new[] { "Blind", "Stun" }), "conditions");
        Check("messages come back", s.Messages.SequenceEqual(new[] { "Hello.", "You see here 3 apples." }), "messages");
        Check("the prompt and its choices come back", s.Prompt == "Really attack?" && s.Choices == "yn", "prompt", "choices");
        Check("spells come back",
            s.Spells.SequenceEqual(new[] { new SpellEntry("a", "force bolt", 1, "attack", 5, 10, "100%") }), "spells");
        Check("the menu comes back", s.Menu is { How: MenuHow.One, Prompt: "Pick one" } m
            && m.Items.SequenceEqual(new[] { new MenuLine("b", "a long sword", true, true, ")", 6, false) }), "menu");
        Check("the text input comes back", s.TextInput is { Kind: "ext", Prompt: "#" } t
            && t.Commands.SequenceEqual(new[] { new ExtCommand("pray", "pray to your god") }), "text_input");
        Check("the getpos Tile comes back", s.Getpos == new TilePos(20, 8), "getpos");

        var missing = TestContext.MakeSnap().Keys.Select(k => k.AsString()).Except(keys).ToArray();
        ctx.Check("parser: every key MakeSnap sets is checked here", missing.Length == 0, string.Join(", ", missing));

        var bare = SnapshotParser.Parse(TestContext.MakeSnap());
        ctx.Check("parser: MakeSnap's empty lists parse empty, with no menu",
            bare.Invent.Count == 0 && bare.Here.Count == 0 && bare.Status.Count == 0 && bare.Messages.Count == 0
            && bare.Spells.Count == 0 && bare.Menu == null && bare.Lights.Count == 0 && bare.Events.Count == 0);
        return Task.CompletedTask;
    }

    /// <summary>MakeSnap with a value of its own in every field the parser reads: two fields mixed up cannot pass.</summary>
    private static Dictionary Filled()
    {
        var terrain = TestContext.FilledBytes((byte)TerrainKind.Floor);
        terrain[7] = (byte)TerrainKind.Wall;
        var snap = TestContext.MakeSnap(terrain: terrain, hero: new Vector2I(12, 4), depth: 3, dnum: 2,
            events: new Array { new Dictionary { ["kind"] = "hit", ["x"] = 5, ["y"] = 6, ["from_x"] = 4, ["from_y"] = 7, ["mon"] = 9 } });
        var gclass = snap["gclass"].AsByteArray();
        gclass[8] = (byte)GlyphClass.Monster;
        var color = snap["color"].AsByteArray();
        color[9] = 3;
        var chars = snap["chars"].AsInt32Array();
        chars[8] = 'd';
        var monsters = snap["monsters"].AsInt32Array();
        monsters[8] = 5;
        var glyphs = snap["glyphs"].AsInt32Array();
        glyphs[10] = 400;
        snap["gclass"] = gclass; // Variant copies arrays: fill first, then store
        snap["color"] = color;
        snap["chars"] = chars;
        snap["monsters"] = monsters;
        snap["glyphs"] = glyphs;
        snap["hp"] = 9;
        snap["serial"] = 41L;
        snap["step"] = true;
        snap["lights"] = new Array { new Vector3I(30, 12, 1) };
        snap["vanishes"] = new Array { new Dictionary { ["from_x"] = 10, ["from_y"] = 5, ["x"] = 14, ["y"] = 6, ["mon"] = 3 } };
        snap["invent"] = new Array
        {
            new Dictionary
            {
                ["letter"] = "a", ["class"] = ")", ["glyph"] = 1234, ["glyph_ch"] = ")", ["glyph_color"] = 6, ["quantity"] = 2L,
                ["buc"] = "uncursed", ["slot"] = "weapon in hand", ["name"] = "long sword",
            },
        };
        // The Bridge's here entries have no letter or slot.
        snap["here"] = new Array
        {
            new Dictionary
            {
                ["class"] = "%", ["glyph"] = 77, ["glyph_ch"] = "%", ["glyph_color"] = 2, ["quantity"] = 3L, ["name"] = "3 apples",
            },
        };
        snap["here_total"] = 4;
        snap["here_feature"] = "fountain";
        snap["status"] = new Dictionary { ["hp"] = "9", ["gold"] = "40" };
        snap["status_info"] = new Dictionary { ["hp"] = new Dictionary { ["color"] = 1, ["percent"] = 56, ["change"] = -1 } };
        snap["conditions"] = new[] { "Blind", "Stun" };
        snap["messages"] = new[] { "Hello.", "You see here 3 apples." };
        snap["prompt"] = "Really attack?";
        snap["choices"] = "yn";
        snap["spells"] = new Array
        {
            new Dictionary
            {
                ["letter"] = "a", ["name"] = "force bolt", ["level"] = 1, ["school"] = "attack", ["pw"] = 5,
                ["fail"] = 10, ["retention"] = "100%",
            },
        };
        snap["menu"] = new Dictionary
        {
            ["how"] = 1, ["prompt"] = "Pick one",
            ["items"] = new Array
            {
                new Dictionary
                {
                    ["letter"] = "b", ["text"] = "a long sword", ["selectable"] = true, ["selected"] = true,
                    ["glyph_ch"] = ")", ["glyph_color"] = 6, ["is_object"] = false,
                },
            },
        };
        snap["text_input"] = new Dictionary
        {
            ["kind"] = "ext", ["prompt"] = "#", ["commands"] = new Array { new Array { "pray", "pray to your god" } },
        };
        snap["getpos"] = new Vector2I(20, 8);
        return snap;
    }
}
