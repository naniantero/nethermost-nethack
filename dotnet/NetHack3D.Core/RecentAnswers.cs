namespace NetHack3D.Core;

/// <summary>
/// The answers given to each of the Core's text questions this game, by the question's text, newest first: the pad's
/// on-screen keyboard offers them again (a second Elbereth, the same wish).
/// </summary>
public sealed class RecentAnswers
{
    /// <summary>How many answers a question keeps (and for tests).</summary>
    public const int Kept = 3;

    private readonly Dictionary<string, List<string>> _byPrompt = new();

    /// <summary>The answers given to <paramref name="prompt"/>, newest first: a copy, so a later answer leaves it as it is.</summary>
    public IReadOnlyList<string> For(string prompt) =>
        _byPrompt.TryGetValue(prompt, out var answers) ? answers.ToArray() : Array.Empty<string>();

    /// <summary>The player answered <paramref name="prompt"/> with <paramref name="answer"/> (a blank one is not kept).</summary>
    public void Remember(string prompt, string answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
            return;
        if (!_byPrompt.TryGetValue(prompt, out var answers))
            _byPrompt[prompt] = answers = new List<string>();
        answers.Remove(answer);
        answers.Insert(0, answer);
        if (answers.Count > Kept)
            answers.RemoveAt(Kept);
    }

    /// <summary>A new game: no answers.</summary>
    public void Clear() => _byPrompt.Clear();
}
