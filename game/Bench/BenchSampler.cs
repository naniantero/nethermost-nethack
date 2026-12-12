using System.Collections.Generic;
using Godot;

namespace NetHack3D.Bench;

/// <summary>
/// Reads the render monitors once per process frame, first of all nodes, for the perf walk; times a Level's build; and
/// keeps the OS's input from the game.
/// <para>
/// It swallows every input event the OS sends the window (the developer's keys or mouse; a hover would show a tile tip,
/// a key or click would send a Command): only the runner's Commands may reach the game. It must be the Root's last
/// child for that, as input goes to the last child first.
/// </para>
/// </summary>
public partial class BenchSampler : Node
{
    private const double UsecPerMs = 1000.0;

    /// <summary>Frames the lists hold before they first grow: more than most walks take (medusa's takes ~57000).</summary>
    private const int FramesCapacity = 16384;

    private ulong _frameStartUsec;
    private ulong _arrivalFrame;
    private ulong _arrivalStartUsec;
    private bool _timingArrival;

    /// <summary>Triangles drawn per sampled frame.</summary>
    public List<int> Tris { get; } = new(capacity: FramesCapacity);

    /// <summary>Draw calls per sampled frame.</summary>
    public List<int> Draws { get; } = new(capacity: FramesCapacity);

    /// <summary>Every frame is sampled while this holds (the walk).</summary>
    public bool Sampling { get; set; }

    /// <summary>
    /// Sampled frames the window couldn't draw (hidden, minimized, covered on macOS): their monitors hold a stale frame's
    /// numbers, so a walk with any is not a measurement.
    /// </summary>
    public int UndrawnFrames { get; private set; }

    /// <summary>Input events from the OS swallowed so far.</summary>
    public int BlockedInputs { get; private set; }

    /// <summary>The arrival Snapshot's build time in ms, once <see cref="MarkArrival"/>'s next frame has started; else -1.</summary>
    public double BuildMs { get; private set; } = -1;

    public override void _Ready()
    {
        ProcessPriority = int.MinValue; // before the Bridge polls the Core, so a frame's start is before its Snapshots
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>
    /// The arrival Snapshot came in on this frame (Main rebuilt the Level view as it came). <see cref="BuildMs"/> becomes
    /// the wall time from this frame's start to the next frame's start: the rebuild plus the new Level's first draw.
    /// </summary>
    public void MarkArrival()
    {
        _arrivalFrame = Engine.GetProcessFrames();
        _arrivalStartUsec = _frameStartUsec;
        _timingArrival = true;
    }

    /// <summary>Swallows the OS's input event before any other node sees it.</summary>
    public override void _Input(InputEvent e)
    {
        BlockedInputs++;
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        _frameStartUsec = Time.GetTicksUsec();
        if (_timingArrival && Engine.GetProcessFrames() > _arrivalFrame)
        {
            BuildMs = (_frameStartUsec - _arrivalStartUsec) / UsecPerMs;
            _timingArrival = false;
        }
        if (!Sampling)
            return;
        if (!DisplayServer.WindowCanDraw())
            UndrawnFrames++;
        Tris.Add((int)Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame));
        Draws.Add((int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
    }
}
