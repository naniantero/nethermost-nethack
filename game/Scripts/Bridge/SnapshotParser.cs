using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D.Bridge;

/// <summary>
/// Converts a Godot Dictionary emitted by NetHackBridge's `snapshot` signal
/// into a strongly-typed NetHack3D.Core.Snapshot.
/// </summary>
public static class SnapshotParser
{
    public static Snapshot Parse(Dictionary d)
    {
        var heroV = GetOrDefault(d, "hero", Vector2I.Zero).AsVector2I();
        return new Snapshot
        {
            Step = GetOrDefault(d, "step", false).AsBool(),
            Terrain = GetBytes(d, "terrain"),
            Flags = GetBytes(d, "flags"),
            GClass = GetBytes(d, "gclass"),
            Color = GetBytes(d, "color"),
            Chars = GetInts(d, "chars"),
            Monsters = GetInts(d, "monsters"),
            Glyphs = GetInts(d, "glyphs"),
            Lights = ParseLights(d),
            Hero = new TilePos(heroV.X, heroV.Y),
            Depth = GetOrDefault(d, "depth", 0).AsInt32(),
            Dnum = GetOrDefault(d, "dnum", 0).AsInt32(),
            QuestRole = GetOrDefault(d, "quest_role", "").AsString(),
            Hp = GetOrDefault(d, "hp", 0).AsInt32(),
            HpMax = GetOrDefault(d, "hp_max", 0).AsInt32(),
            Events = ParseEvents(d),
            Vanishes = ParseVanishes(d),
            Status = ParseStatus(d),
            StatusInfo = ParseStatusInfo(d),
            Conditions = GetStrings(d, "conditions"),
            Invent = ParseInvent(d),
            Here = ParseInvent(d, "here"),
            HereTotal = GetOrDefault(d, "here_total", 0).AsInt32(),
            HereFeature = GetOrDefault(d, "here_feature", "").AsString(),
            Spells = ParseSpells(d),
            Messages = GetStrings(d, "messages"),
            Prompt = GetOrDefault(d, "prompt", "").AsString(),
            Choices = GetOrDefault(d, "choices", "").AsString(),
            Menu = ParseMenu(d),
            TextInput = ParseTextInput(d),
            Getpos = d.TryGetValue("getpos", out var gp) && gp.VariantType == Variant.Type.Vector2I
                ? new TilePos(gp.AsVector2I().X, gp.AsVector2I().Y) : null,
        };
    }

    private static TextInputRequest? ParseTextInput(Dictionary d)
    {
        if (!d.TryGetValue("text_input", out var v) || v.VariantType != Variant.Type.Dictionary)
            return null;
        var t = v.AsGodotDictionary();
        if (!t.ContainsKey("kind"))
            return null;
        var cmds = new List<ExtCommand>();
        if (t.TryGetValue("commands", out var cv))
        {
            foreach (var pair in cv.AsGodotArray())
            {
                var p = pair.AsGodotArray();
                cmds.Add(new ExtCommand(p[0].AsString(), p[1].AsString()));
            }
        }
        return new TextInputRequest(t["kind"].AsString(), GetOrDefault(t, "prompt", "").AsString(), cmds);
    }

    private static Variant GetOrDefault(Dictionary d, string key, Variant fallback) =>
        d.TryGetValue(key, out var v) ? v : fallback;

    private static byte[] GetBytes(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsByteArray() : System.Array.Empty<byte>();

    private static int[] GetInts(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsInt32Array() : System.Array.Empty<int>();

    private static string[] GetStrings(Dictionary d, string key) =>
        d.TryGetValue(key, out var v) ? v.AsStringArray() : System.Array.Empty<string>();

    private static LightSource[] ParseLights(Dictionary d)
    {
        if (!d.TryGetValue("lights", out var v))
            return System.Array.Empty<LightSource>();
        var arr = v.AsGodotArray();
        var list = new LightSource[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            var lv = arr[i].AsVector3I();
            list[i] = new LightSource(lv.X, lv.Y, lv.Z);
        }
        return list;
    }

    private static CombatEvent[] ParseEvents(Dictionary d)
    {
        if (!d.TryGetValue("events", out var v))
            return System.Array.Empty<CombatEvent>();
        var arr = v.AsGodotArray();
        var list = new CombatEvent[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            var ev = arr[i].AsGodotDictionary();
            list[i] = new CombatEvent(
                GetOrDefault(ev, "kind", "").AsString(),
                GetOrDefault(ev, "x", 0).AsInt32(),
                GetOrDefault(ev, "y", 0).AsInt32(),
                GetOrDefault(ev, "from_x", 0).AsInt32(),
                GetOrDefault(ev, "from_y", 0).AsInt32(),
                GetOrDefault(ev, "mon", -1).AsInt32());
        }
        return list;
    }

    private static MonsterVanish[] ParseVanishes(Dictionary d)
    {
        if (!d.TryGetValue("vanishes", out var v))
            return System.Array.Empty<MonsterVanish>();
        var arr = v.AsGodotArray();
        var list = new MonsterVanish[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            var vd = arr[i].AsGodotDictionary();
            list[i] = new MonsterVanish(
                GetOrDefault(vd, "from_x", 0).AsInt32(),
                GetOrDefault(vd, "from_y", 0).AsInt32(),
                GetOrDefault(vd, "x", 0).AsInt32(),
                GetOrDefault(vd, "y", 0).AsInt32(),
                GetOrDefault(vd, "mon", -1).AsInt32());
        }
        return list;
    }

    private static System.Collections.Generic.Dictionary<string, string> ParseStatus(Dictionary d)
    {
        var result = new System.Collections.Generic.Dictionary<string, string>();
        if (!d.TryGetValue("status", out var v))
            return result;
        var sd = v.AsGodotDictionary();
        foreach (var kv in sd)
            result[kv.Key.AsString()] = kv.Value.AsString();
        return result;
    }

    private static System.Collections.Generic.Dictionary<string, StatusFieldInfo> ParseStatusInfo(Dictionary d)
    {
        var result = new System.Collections.Generic.Dictionary<string, StatusFieldInfo>();
        if (!d.TryGetValue("status_info", out var v))
            return result;
        var sd = v.AsGodotDictionary();
        foreach (var kv in sd)
        {
            var fd = kv.Value.AsGodotDictionary();
            result[kv.Key.AsString()] = new StatusFieldInfo(
                GetOrDefault(fd, "color", -1).AsInt32(),
                GetOrDefault(fd, "percent", 0).AsInt32(),
                GetOrDefault(fd, "change", 0).AsInt32());
        }
        return result;
    }

    private static InventoryItem[] ParseInvent(Dictionary d, string key = "invent")
    {
        if (!d.TryGetValue(key, out var v))
            return System.Array.Empty<InventoryItem>();
        var arr = v.AsGodotArray();
        var list = new InventoryItem[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            var it = arr[i].AsGodotDictionary();
            list[i] = new InventoryItem(
                GetOrDefault(it, "letter", "").AsString(),
                GetOrDefault(it, "class", "").AsString(),
                GetOrDefault(it, "glyph", -1).AsInt32(),
                GetOrDefault(it, "glyph_ch", "").AsString(),
                GetOrDefault(it, "glyph_color", 0).AsInt32(),
                GetOrDefault(it, "quantity", 1L).AsInt64(),
                ItemsList.ParseBuc(GetOrDefault(it, "buc", "").AsString()),
                GetOrDefault(it, "slot", "").AsString(),
                GetOrDefault(it, "name", "").AsString());
        }
        return list;
    }

    private static SpellEntry[] ParseSpells(Dictionary d)
    {
        if (!d.TryGetValue("spells", out var v))
            return System.Array.Empty<SpellEntry>();
        var arr = v.AsGodotArray();
        var list = new SpellEntry[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            var sp = arr[i].AsGodotDictionary();
            list[i] = new SpellEntry(
                GetOrDefault(sp, "letter", "").AsString(),
                GetOrDefault(sp, "name", "").AsString(),
                GetOrDefault(sp, "level", 0).AsInt32(),
                GetOrDefault(sp, "school", "").AsString(),
                GetOrDefault(sp, "pw", 0).AsInt32(),
                GetOrDefault(sp, "fail", 0).AsInt32(),
                GetOrDefault(sp, "retention", "").AsString());
        }
        return list;
    }

    private static MenuData? ParseMenu(Dictionary d)
    {
        if (!d.TryGetValue("menu", out var v))
            return null;
        var md = v.AsGodotDictionary();
        if (!md.TryGetValue("how", out var how))
            return null; // the Bridge sends "how" with every menu; an empty "menu" is none
        var itemsArr = GetOrDefault(md, "items", new Godot.Collections.Array()).AsGodotArray();
        var items = new MenuLine[itemsArr.Count];
        for (int i = 0; i < itemsArr.Count; i++)
        {
            var it = itemsArr[i].AsGodotDictionary();
            items[i] = new MenuLine(
                GetOrDefault(it, "letter", "").AsString(),
                GetOrDefault(it, "text", "").AsString(),
                GetOrDefault(it, "selectable", false).AsBool(),
                GetOrDefault(it, "selected", false).AsBool(),
                GetOrDefault(it, "glyph_ch", "").AsString(),
                GetOrDefault(it, "glyph_color", 0).AsInt32(),
                GetOrDefault(it, "is_object", false).AsBool());
        }
        return new MenuData(
            (MenuHow)how.AsInt32(),
            GetOrDefault(md, "prompt", "").AsString(),
            items);
    }
}
