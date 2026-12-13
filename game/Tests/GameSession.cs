using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// A game with the real Core under test (<see cref="TestContext.StartGame"/>): Main in the tree, its Snapshots kept and
/// counted, and the waits on them. "Settled" means the last Snapshot is not a travel Step and Main is not playing steps back.
/// </summary>
public sealed class GameSession
{
    /// <summary>How long the waits give the Core to answer.</summary>
    public const double CoreTimeout = 5;

    private readonly TestContext _ctx;
    private Snapshot? _snap;

    public Main Main { get; }

    /// <summary>The latest Snapshot; there is one once StartGame has returned the session.</summary>
    public Snapshot Snap => _snap ?? throw new InvalidOperationException("no Snapshot yet");

    /// <summary>Snapshots received so far.</summary>
    public int Count { get; private set; }

    /// <summary>Every message line the Core has said, in order.</summary>
    public List<string> Said { get; } = new();

    internal GameSession(TestContext ctx, Main main)
    {
        _ctx = ctx;
        Main = main;
        main.Bridge.SnapshotReceived += s =>
        {
            _snap = s;
            Count++;
            Said.AddRange(s.Messages);
        };
    }

    private bool Settled(bool waitSteps) => _snap is { Step: false } && !(waitSteps && Main.IsStepping());

    /// <summary>
    /// Waits up to <paramref name="seconds"/> for a new settled Snapshot, then <paramref name="extraFrames"/> frames.
    /// <paramref name="waitSteps"/> false returns while Main still plays a travel back (TravelAnimTest watches that).
    /// </summary>
    public async Task<bool> NextSnap(double seconds = CoreTimeout, bool waitSteps = true, int extraFrames = 1)
    {
        int before = Count;
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while ((Count == before || !Settled(waitSteps)) && Time.GetTicksMsec() < end)
            await _ctx.WaitFrame();
        bool ok = Count != before && Settled(waitSteps);
        for (int i = 0; i < extraFrames; i++)
            await _ctx.WaitFrame();
        return ok;
    }

    /// <summary>Waits up to <paramref name="seconds"/> until <paramref name="ok"/> holds with the game settled, then 0.1 s; returns <paramref name="ok"/>.</summary>
    public async Task<bool> Until(Func<bool> ok, double seconds = CoreTimeout)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (!(ok() && Settled(true)) && Time.GetTicksMsec() < end)
            await _ctx.WaitFrame();
        await _ctx.WaitSeconds(0.1);
        return ok();
    }

    /// <summary>Wizard mode's ^W: wishes for <paramref name="what"/>; the item that came into the pack, or null.</summary>
    public async Task<InventoryItem?> Wish(string what)
    {
        var had = Snap.Invent.Select(i => i.Letter).ToHashSet();
        Main.SendKey(KeyCodes.Ctrl('w'));
        await Until(() => Snap.TextInput != null);
        Main.Bridge.SendText(what);
        await Until(() => Snap.TextInput == null);
        await Quiet();
        return Snap.Invent.FirstOrDefault(i => !had.Contains(i.Letter));
    }

    /// <summary>Gives the game time to do something it shouldn't, before a check that nothing happened (no Snapshot, no turn).</summary>
    public Task Quiet(double seconds = 0.3) => _ctx.WaitSeconds(seconds);

    /// <summary>Frees the game.</summary>
    public async Task End()
    {
        Main.QueueFree();
        await _ctx.WaitFrame();
    }
}
