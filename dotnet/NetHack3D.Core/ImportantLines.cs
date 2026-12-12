namespace NetHack3D.Core;

/// <summary>
/// The Core's lines the message log keeps longer and in gold, so they don't scroll away in a fight: an amulet of life
/// saving's run of lines, the Hero's (end.c `done`) or a monster's in sight (mon.c `lifesaved_monster`), from "But
/// wait..." to "The medallion crumbles to dust!", and the Hero's "You survived that attempt on your life." (agent-tester
/// issue 32, developer's choice 2026-12-12). Fed every line in order: inside a run every line counts ("You feel much
/// better!", "You vomit ..."), as the same words from a potion don't.
/// </summary>
public sealed class ImportantLines
{
    private const string ButWait = "But wait...";
    private const string Glows = "medallion begins to glow!"; // "Your …" or "<monster>'s …"
    private const string FeelsWarm = "Your medallion feels warm!"; // blind
    private const string CrumblesToDust = "The medallion crumbles to dust!";
    private const string Survived = "You survived that attempt on your life.";

    private bool _inRun; // from "But wait..." (or the medallion's line) up to its crumbling

    /// <summary>The next line the Core said: whether it is one to keep.</summary>
    public bool Note(string line)
    {
        if (line == ButWait || line.EndsWith(Glows, StringComparison.Ordinal) || line == FeelsWarm)
            _inRun = true;
        bool important = _inRun || line == Survived;
        if (line == CrumblesToDust)
            _inRun = false;
        return important;
    }

    /// <summary>A new game.</summary>
    public void Clear() => _inRun = false;
}
