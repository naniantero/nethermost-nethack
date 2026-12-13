namespace NetHack3D.Core;

/// <summary>
/// The Here panel's quick actions: what the Hero would most likely do with what lies on their own
/// Tile (Snapshot.Here, Snapshot.HereFeature). At most two, each an existing NetHack Command's keys;
/// everything else stays behind the Command ring.
/// </summary>
public static class HereActions
{
    private const int Max = 2;

    /// <summary>Up to two actions, the most likely first: Dig down while in a pit with a digging tool (dig.c stops a dig
    /// down at the pit, agent-tester issue 44), stairs, then Pick up, Loot, then the feature's verbs.</summary>
    public static IReadOnlyList<CommandEntry> For(Snapshot s)
    {
        var list = new List<CommandEntry>();
        if (s.Hero.Index < s.Flags.Length && MapConstants.InPit(s.Flags, s.Hero.Index) && TileCommands.DigDown(s) is { } digDown)
            list.Add(digDown);
        string f = s.HereFeature;
        if (StairsDown(f))
            list.Add(Commands.GoDown);
        else if (StairsUp(f))
            list.Add(Commands.GoUp);
        if (s.Here.Count > 0)
            list.Add(Commands.PickUp);
        if (s.Here.Any(IsContainer))
            list.Add(Commands.Loot);
        if (f == CoreText.Fountain)
        {
            list.Add(Commands.Quaff);
            list.Add(TileCommands.KeysEntry("Dip", KeyCodes.Meta('d')));
        }
        else if (f == CoreText.Sink)
            list.Add(Commands.Quaff);
        else if (f.Contains(CoreText.Altar, StringComparison.Ordinal))
        {
            list.Add(TileCommands.KeysEntry("Drop items", "D"));
            list.Add(Commands.Offer);
        }
        else if (f.Contains("throne", StringComparison.Ordinal))
            list.Add(Commands.Sit);
        return list.Count > Max ? list.GetRange(0, Max) : list;
    }

    // stairs_description(): "staircase down to level 3", "branch ladder up to …", "staircase up out of the dungeon".
    private const string StaircaseDown = "staircase down", LadderDown = "ladder down";
    private const string StaircaseUp = "staircase up", LadderUp = "ladder up";
    private static bool StairsDown(string f) =>
        f.Contains(StaircaseDown, StringComparison.Ordinal) || f.Contains(LadderDown, StringComparison.Ordinal);
    private static bool StairsUp(string f) =>
        f.Contains(StaircaseUp, StringComparison.Ordinal) || f.Contains(LadderUp, StringComparison.Ordinal);

    /// <summary>True on stairs or a ladder, either way: there a desktop's Here panel starts folded, as a veteran met it on
    /// every staircase (agent-tester issue 99).</summary>
    public static bool OnStairs(Snapshot s) => StairsDown(s.HereFeature) || StairsUp(s.HereFeature);

    /// <summary>True when the Tile holds something to show: objects, or a feature with an action.</summary>
    public static bool Worth(Snapshot s) => s.HereTotal > 0 || s.Here.Count > 0 || For(s).Count > 0;

    /// <summary>
    /// The Here panel's title: "2 things here", one thing by its name ("Dagger"), or the feature first
    /// ("Fountain · Dagger", "Fountain · 2 things").
    /// </summary>
    public static string Title(Snapshot s)
    {
        int total = Total(s);
        string? one = OneByName(s);
        string things = one ?? (total == 0 ? "" : total == 1 ? "1 thing" : $"{total} things");
        if (s.HereFeature == "")
            return one ?? (things == "" ? "" : things + " here");
        return ItemsList.Capitalise(s.HereFeature) + (things != "" ? " · " + things : "");
    }

    /// <summary>How many things are here: the Core's count, or the named ones if it gave more names.</summary>
    public static int Total(Snapshot s) => Math.Max(s.HereTotal, s.Here.Count);

    /// <summary>The one thing here by its name ("Dagger"), when it is the only one and named: the title says it.</summary>
    public static string? OneByName(Snapshot s) => Total(s) == 1 && s.Here.Count == 1 ? ThingName(s.Here[0]) : null;

    /// <summary>A thing's name in the Here panel, as in the pick-up menu ("2 uncursed daggers" -> "2 Uncursed
    /// daggers"); unlike <see cref="ItemsList.RowName"/> the BUC word stays.</summary>
    public static string ThingName(InventoryItem it) => ItemsList.Capitalise(ItemsList.NoArticle(it.Name));

    /// <summary>The panel's rows, at most `rows`: how many things it lists and how many "+N more" counts.
    /// One thing named in the title has no row; past `rows` things, the last row gives way to the count.</summary>
    public static (int Shown, int More) Rows(Snapshot s, int rows)
    {
        if (OneByName(s) != null)
            return (0, 0);
        int total = Total(s);
        int shown = Math.Min(s.Here.Count, total > rows ? rows - 1 : rows);
        return (shown, total - shown);
    }

    /// <summary>
    /// Whether a Menu is the Core's look_here text window ("Things that are here:") and the Here panel,
    /// with <paramref name="rows"/> rows, already lists every one of those things; then the window
    /// only repeats the panel and can be answered at once.
    /// </summary>
    public static bool PanelListsWindow(MenuData m, Snapshot s, int rows) =>
        m.Items.Count > 0
        && m.Items.All(i => !i.Selectable)
        && m.Items.Any(i => i.Text.TrimEnd() is CoreText.ThingsHere + ":" or "Things that you feel here:")
        && s.Here.Count > 0
        && Total(s) <= rows;

    private static bool IsContainer(InventoryItem it) =>
        it.ItemClass == "(" && (it.Name.Contains("box", StringComparison.Ordinal)
            || it.Name.Contains("chest", StringComparison.Ordinal)
            || it.Name.Contains("bag", StringComparison.Ordinal)
            || it.Name.Contains("sack", StringComparison.Ordinal));
}
