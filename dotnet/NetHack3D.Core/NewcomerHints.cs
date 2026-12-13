namespace NetHack3D.Core;

/// <summary>One Newcomer hint: its words for a pad player, a keyboard/mouse player and a touch-screen player,
/// the Tile it is about (null: about nothing on the map), and a Command the card offers as a button (null: none).</summary>
public sealed record NewcomerHint(string Id, string Title, string PadText, string KeysText, string TouchText, TilePos? Target,
    CommandEntry? Action = null)
{
    /// <summary>The words for the device in use: the pad's after a pad input (a phone's too, as its pad keycaps),
    /// else touch where no keys are shown (a phone or tablet), else the keys and mouse.</summary>
    public string TextFor(bool pad, bool keysShown) => pad ? PadText : !keysShown ? TouchText : KeysText;
}

/// <summary>
/// The Newcomer hints: a NetHack tutorial layer, one short card the first time something happens.
/// </summary>
public sealed class NewcomerHints
{
    private const string StartId = "start";
    private const string LowHpId = "low_hp";
    private const string PushTry = "You try to move "; // hack.c cannot_push_msg: "You try to move the boulder, but in vain."
    private const string PushInVain = ", but in vain.";

    /// <summary>The `start` card's last line on every device: a dark Level is the player's to lift (issue 07).</summary>
    public const string TooDark = " Too dark? Brightness in Settings.";

    private readonly string _path;
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    /// <summary>Where the Hero stood when the welcome card came: it goes once she has moved (she has done what it teaches).</summary>
    private TilePos _startAt;

    /// <summary>On by default; "No more hints" turns them off for good (saved).</summary>
    public bool On { get; private set; } = true;

    /// <summary>Reads the saved state at `path` (Godot ConfigFile-compatible INI); a missing file is a fresh start.</summary>
    public NewcomerHints(string path)
    {
        _path = path;
        Load();
    }

    /// <summary>The card to show now, or null; a card returned here is seen (and saved) and never comes again.</summary>
    /// <param name="canEnhance">A skill can be raised (SkillAdvance.Ready).</param>
    public NewcomerHint? Next(Snapshot s, Func<int, string> glyphName, bool canEnhance = false)
    {
        if (!On)
            return null;
        foreach (var card in Candidates(s, glyphName, canEnhance))
        {
            if (_seen.Add(card.Id))
            {
                if (card.Id == StartId)
                    _startAt = s.Hero;
                Save();
                return card;
            }
        }
        return null;
    }

    /// <summary>The shown card against a new Snapshot: a card about a Tile points at its thing where
    /// it is now, or is null once the thing is gone (the door opened, the monster left) or the Hero
    /// stands on its Tile (the Here panel takes over there); the welcome card goes once the Hero has moved; any other card
    /// about no Tile stays until Got it.</summary>
    public NewcomerHint? Follow(NewcomerHint shown, Snapshot s, Func<int, string> glyphName)
    {
        if (shown.Id == StartId)
            return s.Hero == _startAt ? shown : null;
        if (shown.Id == LowHpId) // stays until Got it; its Pray only while HP is low (issue 82)
            return shown with { Action = LowHp(s) ? Commands.Pray : null };
        if (shown.Target == null)
            return shown;
        if (shown.Target == s.Hero)
            return null;
        return Candidates(s, glyphName, false).FirstOrDefault(c => c.Id == shown.Id);
    }

    /// <summary>The Off note's words: where Settings is, for the device in use (as <see cref="NewcomerHint.TextFor"/>).</summary>
    public static string OffNote(bool pad, bool keysShown) =>
        pad ? "Turn them back on in Settings (Select, Main menu)."
        : !keysShown ? "Turn them back on in Settings (the Hub's Main menu)."
        : "Turn them back on in Settings (Esc, Main menu).";

    public void TurnOff()
    {
        On = false;
        Save();
    }

    /// <summary>Every hint's id, in Candidates' order.</summary>
    private static readonly string[] Ids =
        { StartId, LowHpId, "monster", "hungry", "enhance", "stairs", "altar", "fountain", "door", "boulder", "dead_end" };

    /// <summary>How many hints there are.</summary>
    public static int Total => Ids.Length;

    /// <summary>How many of them were seen.</summary>
    public int SeenCount => Ids.Count(_seen.Contains);

    /// <summary>Settings: "Show seen hints again" — every hint can come once more (saved).</summary>
    public void ForgetSeen()
    {
        _seen.Clear();
        Save();
    }

    /// <summary>Settings: hints back on; seen ones stay seen.</summary>
    public void TurnOn()
    {
        On = true;
        Save();
    }

    private void Load()
    {
        foreach (var (key, val) in CoreFiles.ReadValues(_path))
        {
            if (key == "on")
                On = val != "false";
            else if (key == "seen")
            {
                foreach (string id in val.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    _seen.Add(id);
            }
        }
    }

    private void Save()
    {
        var ids = _seen.OrderBy(x => x, StringComparer.Ordinal);
        CoreFiles.WriteAll(_path, $"[hints]\non={(On ? "true" : "false")}\nseen=\"{string.Join(",", ids)}\"\n");
    }

    private static IEnumerable<NewcomerHint> Candidates(Snapshot s, Func<int, string> glyphName, bool canEnhance)
    {
        yield return new NewcomerHint(StartId, "Welcome to the dungeon",
            "Ⓐ shows your own Tile's commands; Start opens the Hub (your items, spells and the map). Hold RT as you push the left stick to run along a corridor. Move with the left stick. Pull the camera back with the right stick, or with Camera distance in Settings." + TooDark,
            "Click a tile to walk there, or move with the arrow keys. Right-click a tile for its Command ring. Pull the camera back with the mouse wheel, or with Camera distance in Settings." + TooDark,
            "Tap a tile to walk there. Touch and hold a tile for its Command ring. Pinch with two fingers to pull the camera back, or use Camera distance in Settings." + TooDark,
            null);

        if (LowHp(s))
        {
            yield return new NewcomerHint(LowHpId, "You are badly hurt",
                "Step back from fights and rest (Ⓨ), or quaff a potion. When HP is very low, Pray (Ⓐ, More…) can save you, but not often.",
                "Step back from fights and rest (s), or quaff a potion (q). When HP is very low, Pray (#pray) can save you, but not often.",
                "Step back from fights and rest (touch and hold yourself, then hold Search: " + PadDirection.HeldSearchCount + " turns), or quaff a potion. When HP is very low, Pray (in More…) can save you, but not often.",
                null, Commands.Pray);
        }

        if (Nearest(s, i => (GlyphClass)s.GClass[i] == GlyphClass.Monster && Hostiles.IsHostileName(glyphName(s.Glyphs[i])))
            is TilePos mon)
        {
            yield return new NewcomerHint("monster", "A monster!",
                "Walk into it to attack. To see what it is first, open the Map in the Hub (Start) and rest its cursor on it: some are best left alone.",
                "Walk into it to attack, or click it. Rest the mouse on it first to see what it is: some are best left alone.",
                "Walk into it to attack. Touch and hold it first to see what it is: some are best left alone.",
                mon);
        }

        if (s.Status.TryGetValue("hunger", out var hunger) && hunger != "")
        {
            yield return new NewcomerHint("hungry", "You are hungry",
                "Eat something soon: open Items in the Hub (Start), pick a food item, then Eat. Starving kills.",
                "Eat something soon: e, then pick a food item, or click it in the inventory. Starving kills.",
                "Eat something soon: open Items in the Hub (the compass, top left), tap a food item, then Eat. Starving kills.",
                null);
        }

        if (canEnhance)
        {
            yield return new NewcomerHint("enhance", "You can raise a skill",
                "Skills never rise by themselves. Press Ⓐ and pick Enhance: it comes first while a skill can rise.",
                "Skills never rise by themselves. Right-click yourself and pick Enhance (it comes first while a skill can rise), or type #enhance.",
                "Skills never rise by themselves. Touch and hold yourself and pick Enhance (it comes first while a skill can rise), or tap the level diamond.",
                null);
        }

        if (Nearest(s, i => (TerrainKind)s.Terrain[i] == TerrainKind.StairsDown) is TilePos stairs)
        {
            yield return new NewcomerHint("stairs", "Stairs down",
                "Stand on them and press Ⓧ: Go down. Deeper levels are harder, and richer.",
                "Stand on them and press > (or right-click yourself, Go down). Deeper levels are harder, and richer.",
                "Stand on them, touch and hold yourself and pick Go down. Deeper levels are harder, and richer.",
                stairs);
        }

        if (Nearest(s, i => FeatureIs(s, i, glyphName, CoreText.Altar)) is TilePos altar)
        {
            const string noKeys = "Drop items on it to learn whether they are blessed or cursed: a black flash means cursed.";
            yield return new NewcomerHint("altar", "An altar",
                noKeys,
                "Drop items on it (d) to learn whether they are blessed or cursed: a black flash means cursed.",
                noKeys,
                altar);
        }

        if (Nearest(s, i => FeatureIs(s, i, glyphName, CoreText.Fountain) || FeatureIs(s, i, glyphName, CoreText.Sink)) is TilePos water)
        {
            const string noKeys = "Quaffing or dipping here can bring wishes, but far more often water moccasins and curses. Best left alone at first.";
            yield return new NewcomerHint("fountain", "Fountains and sinks",
                noKeys,
                "Quaffing (q) or dipping (#dip) here can bring wishes, but far more often water moccasins and curses. Best left alone at first.",
                noKeys,
                water);
        }

        if (Nearest(s, i => (TerrainKind)s.Terrain[i] == TerrainKind.DoorClosed) is TilePos door)
        {
            yield return new NewcomerHint("door", "A closed door",
                "Push the stick into it, or press Ⓐ and pick Open. A run (RT) stops in front of it. Locked? Kick it from the ring that opens, or find another way.",
                "Walk into it or press o to open it. Locked? Kick it (Ctrl-D), or find another way.",
                "Walk into it to open it. Locked? Stand next to it, touch and hold it and pick Kick, or find another way.",
                door);
        }

        if (s.Messages.Any(m => m.StartsWith(PushTry, StringComparison.Ordinal) && m.EndsWith(PushInVain, StringComparison.Ordinal)))
        {
            // cannot_push_msg's causes (hack.c): rock, a wall, iron bars, another boulder, a closed door, a diagonal push
            // into a doorway. A creature behind it gives another line.
            const string why = "Something blocks it on the far side: another boulder, a wall or a door. It won't go diagonally through a doorway either. Push it from another side, or find another way.";
            yield return new NewcomerHint("boulder", "A boulder that won't move", why, why, why, null); // agent-tester issue 96
        }

        if (AtDeadEnd(s))
        {
            yield return new NewcomerHint("dead_end", "A dead end?",
                "Dead ends often hide a passage. Press Ⓨ to search here, or hold it to search for a while: hidden doors and corridors show up.",
                "Dead ends often hide a passage. Press s a few times (or " + PadDirection.HeldSearchCount + "s) to search here: hidden doors and corridors show up.",
                "Dead ends often hide a passage. Touch and hold yourself, then hold Search to search " + PadDirection.HeldSearchCount + " turns: hidden doors and corridors show up.",
                null);
        }
    }

    /// <summary>HP under a third of its most, the Hero alive.</summary>
    private static bool LowHp(Snapshot s) => s.Hp > 0 && s.HpMax > 0 && s.Hp * 3 < s.HpMax;

    /// <summary>
    /// The Hero in a corridor with solid rock or wall all round but the way in: one open neighbour, or two side by side
    /// (one step past a bend, the bend's corner is open too). The corner of a bend itself has its two open sides apart.
    /// </summary>
    private static bool AtDeadEnd(Snapshot s)
    {
        if ((TerrainKind)s.Terrain[s.Hero.Index] != TerrainKind.Corridor)
            return false;
        var open = TileCommands.MoveKeys.Select(m => // round the Hero, clockwise: ring neighbours side by side
        {
            var t = s.Hero + m.Step;
            return t.InBounds && (TerrainKind)s.Terrain[t.Index] is not (TerrainKind.Stone or TerrainKind.Wall);
        }).ToArray();
        int count = open.Count(o => o);
        if (count == 1)
            return true;
        if (count != 2)
            return false;
        int first = Array.IndexOf(open, true);
        return open[(first + 1) % 8] || (first == 0 && open[7]);
    }

    private static bool FeatureIs(Snapshot s, int i, Func<int, string> glyphName, string name) =>
        (TerrainKind)s.Terrain[i] == TerrainKind.Feature
        && (GlyphClass)s.GClass[i] == GlyphClass.Terrain
        && glyphName(s.Glyphs[i]) == name;

    /// <summary>The Tile in view nearest the Hero (not the Hero's own) that `what` picks.</summary>
    private static TilePos? Nearest(Snapshot s, Func<int, bool> what)
    {
        TilePos? best = null;
        int bestD = int.MaxValue;
        for (int i = 0; i < s.Flags.Length; i++)
        {
            if (!MapConstants.CanSee(s.Flags, i) || i == s.Hero.Index || !what(i))
                continue;
            var p = TilePos.FromIndex(i);
            int d = Math.Max(Math.Abs(p.X - s.Hero.X), Math.Abs(p.Y - s.Hero.Y));
            if (d < bestD)
            {
                best = p;
                bestD = d;
            }
        }
        return best;
    }
}
