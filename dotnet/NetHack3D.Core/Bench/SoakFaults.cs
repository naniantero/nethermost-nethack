namespace NetHack3D.Core.Bench;

/// <summary>
/// The Core's own faults as a soak records them (<see cref="BenchCompare.ErrorSignature"/>): a line of its paniclog, or,
/// when it wrote none, its "Program in disorder" message after an <c>impossible()</c>.
/// </summary>
public static class SoakFaults
{
    /// <summary>What the Core says right after an <c>impossible()</c>'s own message line.</summary>
    public const string Disorder = "Program in disorder";

    /// <summary>The paniclog's word for an <c>impossible()</c>.</summary>
    public const string Impossible = "impossible";

    /// <summary>The word for a paniclog line whose type can't be read.</summary>
    public const string Panic = "panic";

    /// <summary>Where a paniclog line's head (version, date, time, uid, play mode) ends.</summary>
    private const string HeadEnd = ": ";

    /// <summary>
    /// The signature of a paniclog line, "&lt;version&gt; &lt;date&gt; &lt;time&gt; &lt;uid&gt; &lt;mode&gt;: &lt;type&gt; &lt;reason&gt;"
    /// (files.c <c>paniclog</c>): "type:reason".
    /// </summary>
    public static string PanicSignature(string line)
    {
        int head = line.IndexOf(HeadEnd, StringComparison.Ordinal);
        string rest = head >= 0 ? line[(head + HeadEnd.Length)..] : line;
        int space = rest.IndexOf(' ');
        return head >= 0 && space > 0
            ? BenchCompare.ErrorSignature(rest[..space], rest[(space + 1)..])
            : BenchCompare.ErrorSignature(Panic, rest);
    }

    /// <summary>
    /// The signature of the <c>impossible()</c> whose "Program in disorder" is <paramref name="said"/>[<paramref name="index"/>],
    /// from its message line just before; null when that line isn't one.
    /// </summary>
    public static string? DisorderSignature(IReadOnlyList<string> said, int index) =>
        said[index].Contains(Disorder, StringComparison.Ordinal)
            ? BenchCompare.ErrorSignature(Impossible, said[Math.Max(index - 1, 0)])
            : null;
}
