using System.Collections.Generic;
using Godot;

namespace NetHack3D.Bench;

/// <summary>
/// Catches what Godot logs during a bench part (registered with <c>OS.AddLogger</c>): counts errors and warnings, keeps
/// their text, and keeps the last <see cref="TailLines"/> lines of everything for a part's LogTail. Godot may call it from
/// any thread; it calls no Godot API itself.
/// </summary>
public partial class BenchLogger : Logger
{
    /// <summary>How many of the last logged lines <see cref="Tail"/> gives.</summary>
    public const int TailLines = 40;

    private readonly object _lock = new();
    private readonly Queue<string> _tail = new();
    private readonly List<string> _errors = new();
    private int _warnings;

    /// <summary>Errors seen so far: push_error, script and shader errors, unhandled C# exceptions.</summary>
    public int ErrorCount
    {
        get
        {
            lock (_lock)
                return _errors.Count;
        }
    }

    /// <summary>Warnings seen so far (push_warning): counted, not judged.</summary>
    public int WarningCount
    {
        get
        {
            lock (_lock)
                return _warnings;
        }
    }

    /// <summary>The text of every error seen so far, in order: its message line (no "ERROR:" head), then where it was raised.</summary>
    public IReadOnlyList<string> Errors()
    {
        lock (_lock)
            return _errors.ToArray();
    }

    /// <summary>The last <see cref="TailLines"/> lines logged (prints, errors, warnings), one per line.</summary>
    public string Tail()
    {
        lock (_lock)
            return string.Join("\n", _tail);
    }

    public override void _LogMessage(string message, bool error)
    {
        lock (_lock)
            AddTail(message);
    }

    public override void _LogError(string function, string file, int line, string code, string rationale,
        bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        bool warning = errorType == (int)ErrorType.Warning;
        string text = $"{(rationale.Length > 0 ? rationale : code)}\n   at: {function} ({file}:{line})";
        lock (_lock)
        {
            if (warning)
                _warnings++;
            else
                _errors.Add(text);
            AddTail($"{(warning ? "WARNING" : "ERROR")}: {text}");
        }
    }

    private void AddTail(string text)
    {
        foreach (var line in text.TrimEnd('\n').Split('\n'))
        {
            _tail.Enqueue(line);
            if (_tail.Count > TailLines)
                _tail.Dequeue();
        }
    }
}
