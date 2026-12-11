using System.Text.RegularExpressions;

namespace NetHack3D.Core;

public enum MessageKind { Combat, Item, System }

public sealed record MessageLine(string Text, MessageKind Kind);

/// <summary>
/// Every message the Core printed this game, kept from the Snapshots (the
/// Core's own getmsghistory stays stubbed). Each line gets a type from its text.
/// </summary>
public sealed class MessageHistory
{
    private static readonly Regex ItemLine = new(@"^[a-zA-Z$#-] - |^You see here |^There (are|is) (several|many) objects here|^"
        + Regex.Escape(CoreText.ThingsHere), RegexOptions.Compiled);
    private static readonly Regex CombatLine = new(@"\b(hit|hits|miss|misses|kill|killed|bite|bites|destroy|destroyed)\b", RegexOptions.Compiled);

    private const int DefaultCapacity = 500;

    private readonly List<MessageLine> _lines = new();
    private readonly int _capacity;

    public MessageHistory(int capacity = DefaultCapacity) => _capacity = capacity;

    public void Add(IEnumerable<string> messages)
    {
        foreach (string m in messages)
            _lines.Add(new MessageLine(m, KindOf(m)));
        if (_lines.Count > _capacity)
            _lines.RemoveRange(0, _lines.Count - _capacity);
    }

    /// <summary>The lines oldest first; with a type, only lines of that type.</summary>
    public IReadOnlyList<MessageLine> Lines(MessageKind? only = null) =>
        only is null ? _lines : _lines.Where(l => l.Kind == only).ToList();

    public static MessageKind KindOf(string text)
    {
        if (ItemLine.IsMatch(text))
            return MessageKind.Item;
        if (CombatLine.IsMatch(text))
            return MessageKind.Combat;
        return MessageKind.System;
    }
}
