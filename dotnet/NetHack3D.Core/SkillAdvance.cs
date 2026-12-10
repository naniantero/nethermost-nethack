namespace NetHack3D.Core;

/// <summary>
/// Whether a skill can be raised (#enhance), read from the Core's messages: NetHack raises no
/// skill by itself and says so only once, so the HUD keeps showing it until the Hero acts.
/// </summary>
public sealed class SkillAdvance
{
    private const string Confident = "You feel more confident in your "; // weapon/spell casting/fighting skills
    private const string MoreLeft = "You feel you could be more dangerous!"; // after a raise, another can rise
    private const string Raised = "You are now "; // "more/most skilled in <skill>."
    private const string NothingToPick = "Current skills:"; // the #enhance menu with no skill to raise

    /// <summary>True while a skill can be raised.</summary>
    public bool Ready { get; private set; }

    /// <summary>Reads the Snapshot's new messages, in order, and its menu.</summary>
    public void Note(Snapshot s)
    {
        foreach (string m in s.Messages)
        {
            if (m.StartsWith(Confident, StringComparison.Ordinal) || m == MoreLeft)
                Ready = true;
            else if (m.StartsWith(Raised, StringComparison.Ordinal) && m.Contains(" skilled in ", StringComparison.Ordinal))
                Ready = false;
        }
        if (s.Menu?.Prompt.StartsWith(NothingToPick, StringComparison.Ordinal) == true) // debug mode adds "  (N slots available)"
            Ready = false;
    }

    /// <summary>A new game: nothing to raise.</summary>
    public void Clear() => Ready = false;
}
