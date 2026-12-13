namespace NetHack3D.Core;

/// <summary>
/// When the message log's lines so far become "earlier" (drawn faded, so this press's stand out): a Snapshot that brings
/// lines, or whose turn moved on with none, a step that says nothing (agent-tester issue 47). A Snapshot in the same turn
/// with no lines (a prompt, a travel step's redraw) leaves them as they are.
/// </summary>
public sealed class LogPresses
{
    private int _turn;

    /// <summary>Whether <paramref name="s"/> starts a new press for the log.</summary>
    public bool NewPress(Snapshot s)
    {
        int turn = StatusLine.Turn(s);
        bool moved = turn != _turn;
        _turn = turn;
        return s.Messages.Count > 0 || moved;
    }

    /// <summary>A new game: no turn seen yet.</summary>
    public void Clear() => _turn = 0;
}
