using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// One kind of Level block (wall, floor, a debris piece…): a MultiMesh per <see cref="MapChunks"/> chunk, all of one mesh
/// and material. The renderer culls a MultiMesh only as a whole, so chunks keep what is off screen, or out of a torch's
/// shadow, from being drawn.
/// </summary>
public sealed class BlockLayer
{
    /// <summary>A chunk's MultiMesh, and the transforms it holds (to skip rewriting a chunk a Snapshot left as it was).</summary>
    private sealed class Chunk
    {
        public required MultiMeshInstance3D Inst;
        public List<Transform3D> Held = new();
        public List<Transform3D> Pending = new();
    }

    private readonly Node3D _root;
    private readonly Chunk?[] _chunks = new Chunk?[MapChunks.Count];
    private GeometryInstance3D.ShadowCastingSetting _castShadow = GeometryInstance3D.ShadowCastingSetting.On;

    public Mesh Mesh { get; private set; }

    public void SetMesh(Mesh mesh)
    {
        Mesh = mesh;
        foreach (var chunk in Chunks)
            chunk.Multimesh.Mesh = mesh;
    }

    /// <summary>The material every chunk draws with, shared: setting a parameter on it reaches them all.</summary>
    public Material Material { get; }

    /// <summary>An empty block under <paramref name="parent"/>, lifted <paramref name="y"/>; its chunks are made as instances arrive.</summary>
    public BlockLayer(Node parent, string name, Mesh mesh, Material material, float y)
    {
        Mesh = mesh;
        Material = material;
        _root = new Node3D { Name = name, Position = new Vector3(0, y, 0) };
        parent.AddChild(_root);
    }

    /// <summary>Whether the block casts shadows: every chunk, those made later included.</summary>
    public GeometryInstance3D.ShadowCastingSetting CastShadow
    {
        get => _castShadow;
        set
        {
            _castShadow = value;
            foreach (var c in _chunks)
                if (c != null)
                    c.Inst.CastShadow = value;
        }
    }

    /// <summary>For tests: the chunks made so far, those that have held an instance.</summary>
    public IEnumerable<MultiMeshInstance3D> Chunks
    {
        get
        {
            foreach (var c in _chunks)
                if (c != null)
                    yield return c.Inst;
        }
    }

    /// <summary>For tests: the instances placed, in every chunk.</summary>
    public int InstanceCount
    {
        get
        {
            int n = 0;
            foreach (var c in Chunks)
                n += c.Multimesh.InstanceCount;
            return n;
        }
    }

    /// <summary>
    /// Places one instance at each of <paramref name="transforms"/> (world, origin on its Tile), in its Tile's chunk; a
    /// chunk whose instances are what it already holds is left alone, one left without any is hidden.
    /// </summary>
    public void Fill(List<Transform3D> transforms)
    {
        foreach (var c in _chunks)
            c?.Pending.Clear();
        foreach (var t in transforms)
        {
            var tile = LevelView.TileOf(t.Origin);
            int i = MapChunks.Of(tile.X, tile.Y);
            (_chunks[i] ??= NewChunk(i)).Pending.Add(t);
        }

        foreach (var c in _chunks)
        {
            if (c == null || Same(c.Pending, c.Held))
                continue;
            (c.Held, c.Pending) = (c.Pending, c.Held);
            var mm = c.Inst.Multimesh;
            mm.InstanceCount = c.Held.Count;
            for (int i = 0; i < c.Held.Count; i++)
                mm.SetInstanceTransform(i, c.Held[i]);
            c.Inst.Visible = c.Held.Count > 0;
        }
    }

    private static bool Same(List<Transform3D> a, List<Transform3D> b)
    {
        if (a.Count != b.Count)
            return false;
        for (int i = 0; i < a.Count; i++)
            if (a[i] != b[i])
                return false;
        return true;
    }

    private Chunk NewChunk(int chunk)
    {
        var inst = NewInstances(Mesh, Material);
        inst.Name = $"Chunk{chunk}";
        inst.CastShadow = _castShadow;
        inst.Visible = false;
        _root.AddChild(inst);
        return new Chunk { Inst = inst };
    }

    /// <summary>A MultiMeshInstance3D of <paramref name="mesh"/> in <paramref name="material"/>, no instances yet (<paramref name="customData"/>: a colour each).</summary>
    public static MultiMeshInstance3D NewInstances(Mesh mesh, Material material, bool customData = false)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = customData, Mesh = mesh };
        return new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material };
    }
}
