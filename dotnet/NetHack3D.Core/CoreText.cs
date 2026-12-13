namespace NetHack3D.Core;

/// <summary>
/// The Core's wording that more than one module matches, so a fork bump (ADR 0004) has one file to check. Wording
/// one module alone matches stays beside its rule; each module's tests pin the words it reads.
/// </summary>
public static class CoreText
{
    /// <summary>The word in every Core question that asks for a direction ("In what direction?").</summary>
    public const string DirectionAsk = "direction";

    /// <summary>How the Core's map names the Hero's pet: "tame kitten".</summary>
    public const string Tame = "tame ";

    /// <summary>The menu letter of getobj's "* (list everything)" line.</summary>
    public const string ListEverything = "*";

    /// <summary>The look_here window's heading (with a colon), also the message that opens it.</summary>
    public const string ThingsHere = "Things that are here";

    /// <summary>Dungeon features as the Core names them, in a glyph's name and the Hero's Tile's feature.</summary>
    public const string Fountain = "fountain";

    /// <summary>A sink, named like <see cref="Fountain"/>.</summary>
    public const string Sink = "sink";

    /// <summary>An altar; the Tile's feature adds its god ("altar to Tyr (lawful)").</summary>
    public const string Altar = "altar";

    /// <summary>The end of hack.c cannot_push_msg's line: "You try to move the boulder, but in vain."</summary>
    public const string PushInVain = ", but in vain.";
}
