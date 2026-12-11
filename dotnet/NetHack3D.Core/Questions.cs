namespace NetHack3D.Core;

/// <summary>Where the Core's question goes.</summary>
public enum QuestionKind
{
    /// <summary>A reply we owe it goes without the player.</summary>
    Reply,

    /// <summary>One item of the pack: asked in the Items view.</summary>
    Item,

    /// <summary>The Core's cast Menu: asked in the Spells view.</summary>
    Spell,

    /// <summary>Anything else: the Menu (or none), and the prompt's answers on the ring when there are some.</summary>
    Menu,
}

/// <summary>A question's route, with what its kind needs.</summary>
public sealed record QuestionRoute(QuestionKind Kind, Reply? Reply = null, ItemQuestion? Item = null,
    SpellQuestion? Spell = null, PromptRing? Prompt = null);

/// <summary>Which way each Snapshot's question is answered, in order: our owed reply, the Items view, the Spells view, the Menu.</summary>
public static class Questions
{
    /// <summary>
    /// The route of this Snapshot's question: a reply <paramref name="replies"/> owes it, else an item question of
    /// the <paramref name="pack"/>, else a spell question of <paramref name="spells"/>, else the Menu (none when no
    /// Menu) with the prompt's ring answers. The reply is spent from <paramref name="replies"/> as
    /// <see cref="PendingReplies.Next"/> spends it: call once per Snapshot.
    /// </summary>
    public static QuestionRoute Route(Snapshot s, PendingReplies replies, int hereRows,
        IReadOnlyList<InventoryItem> pack, IReadOnlyList<SpellEntry> spells)
    {
        if (replies.Next(s, hereRows) is { } reply)
            return new QuestionRoute(QuestionKind.Reply, Reply: reply);
        if (s.Menu != null && ItemQuestion.From(s.Menu, pack) is { } item)
            return new QuestionRoute(QuestionKind.Item, Item: item);
        if (s.Menu != null && SpellQuestion.From(s.Menu, spells) is { } spell)
            return new QuestionRoute(QuestionKind.Spell, Spell: spell);
        return new QuestionRoute(QuestionKind.Menu, Prompt: PromptAnswers.ForPrompt(s));
    }
}
