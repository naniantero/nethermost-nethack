using System;
using System.Collections.Generic;
using Godot;

namespace NetHack3D;

/// <summary>
/// Nodes kept per key (a species' model id) and reused from Snapshot to Snapshot: <see cref="Begin"/>, then each
/// thing drawn takes its key's next node (<see cref="Next"/>, or <see cref="Add"/> a new one when the key runs short),
/// and <see cref="End"/> hides the nodes no one took.
/// </summary>
public sealed class NodePool
{
    private readonly Dictionary<string, List<Node3D>> _nodes = new();
    private readonly Dictionary<string, int> _used = new();
    private readonly Action<Node3D> _hide;

    /// <param name="hide">How an untaken node hides; by default it turns invisible.</param>
    public NodePool(Action<Node3D>? hide = null) => _hide = hide ?? (n => n.Visible = false);

    /// <summary>For tests: the nodes of key <paramref name="key"/>, in the order they are taken (none yet: empty).</summary>
    public IReadOnlyList<Node3D> this[string key] => _nodes.TryGetValue(key, out var nodes) ? nodes : Array.Empty<Node3D>();

    /// <summary>A new Snapshot: no node taken yet.</summary>
    public void Begin() => _used.Clear();

    /// <summary>Takes the next node of <paramref name="key"/>; null when there is none yet (then <see cref="Add"/> one).</summary>
    public Node3D? Next(string key)
    {
        var nodes = Of(key);
        int j = _used.GetValueOrDefault(key, 0);
        _used[key] = j + 1;
        return j < nodes.Count ? nodes[j] : null;
    }

    /// <summary>Keeps <paramref name="node"/> as the node <see cref="Next"/> just found missing, and returns it.</summary>
    public Node3D Add(string key, Node3D node)
    {
        Of(key).Add(node);
        return node;
    }

    /// <summary>Hides every node this Snapshot did not take.</summary>
    public void End()
    {
        foreach (var (key, nodes) in _nodes)
        {
            for (int j = _used.GetValueOrDefault(key, 0); j < nodes.Count; j++)
                _hide(nodes[j]);
        }
    }

    /// <summary>Hides every node (a new Level).</summary>
    public void HideAll()
    {
        foreach (var nodes in _nodes.Values)
        {
            foreach (var n in nodes)
                _hide(n);
        }
    }

    /// <summary>Lets go of <paramref name="node"/> (it leaves the pool, e.g. to die on its own).</summary>
    public void Remove(Node3D node)
    {
        foreach (var nodes in _nodes.Values)
            nodes.Remove(node);
    }

    private List<Node3D> Of(string key)
    {
        if (!_nodes.TryGetValue(key, out var nodes))
        {
            nodes = new List<Node3D>();
            _nodes[key] = nodes;
        }
        return nodes;
    }
}
