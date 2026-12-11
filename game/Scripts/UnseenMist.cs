using Godot;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Draws each remembered unseen creature (<see cref="TerrainShapes.IsUnseenMarker"/>) as a faint breathing mist with a
/// few warm motes in it, in place of its 'I' Card: one billboard quad per marker, all drawn by one shader. A blow at
/// the marker, or one coming from it, makes it flare.
/// </summary>
internal sealed class UnseenMist(Node3D owner)
{
    private static readonly StringName SeenParameter = "seen";
    private static readonly StringName FlareParameter = "flare";
    private static readonly StringName SeedParameter = "seed";
    private static Shader? _shader; // shared by every LevelView's mist (tests make several)
    private const float Size = 1.4f;        // the quad's side; the mist fades out well inside it
    private const float Remembered = 0.45f; // brightness of a marker out of sight
    public const float FlareTime = 0.6f;    // how long a flare takes to settle

    /// <summary>One marker's quad, the Tile it last stood on and its flare (1 at a blow, settling to 0).</summary>
    private sealed class Mist(MeshInstance3D quad)
    {
        public readonly MeshInstance3D Quad = quad;
        public TilePos Tile = new(-1, -1);
        public float Flare = -1f; // forces the first SetFlare to write
    }

    private readonly List<Mist> _mists = new();
    private readonly Dictionary<TilePos, Mist> _byTile = new();
    private QuadMesh? _mesh;
    private int _used;

    /// <summary>For tests: every quad made so far, shown or hidden.</summary>
    public IEnumerable<MeshInstance3D> Quads => _mists.Select(m => m.Quad);

    /// <summary>For tests: the flare of the marker on <paramref name="tile"/>, or null if none is shown there.</summary>
    public float? FlareAt(TilePos tile) => _byTile.TryGetValue(tile, out var m) ? m.Flare : null;

    /// <summary>Starts a new placement pass; markers not placed again before <see cref="End"/> are hidden.</summary>
    public void Begin()
    {
        _used = 0;
        _byTile.Clear();
    }

    /// <summary>Shows a marker on Tile (<paramref name="x"/>, <paramref name="y"/>), dimmer when out of sight.</summary>
    public void Place(int x, int y, bool seen)
    {
        if (_used == _mists.Count)
            AddMist();
        var m = _mists[_used++];
        var tile = new TilePos(x, y);
        if (m.Tile != tile)
        {
            m.Tile = tile;
            SetFlare(m, 0f); // a reused quad doesn't carry another marker's flare
        }
        m.Quad.Position = new Vector3(x, LevelView.MonsterCardY, y);
        m.Quad.SetInstanceShaderParameter(SeenParameter, seen ? 1.0f : Remembered);
        m.Quad.SetInstanceShaderParameter(SeedParameter, (x * 7.31f + y * 3.17f) % Mathf.Tau); // tiles don't breathe in step
        m.Quad.Visible = true;
        _byTile[tile] = m;
    }

    /// <summary>Hides the markers this pass didn't place, then flares those in a blow in <paramref name="events"/>.</summary>
    public void End(IReadOnlyList<CombatEvent> events)
    {
        for (int i = _used; i < _mists.Count; i++)
            Hide(_mists[i]);
        foreach (var e in events)
            if (e.MonsterTile is { } at && _byTile.TryGetValue(at, out var m))
                SetFlare(m, 1f);
    }

    /// <summary>Hides every marker: a new game or Level.</summary>
    public void Clear()
    {
        _used = 0;
        _byTile.Clear();
        foreach (var m in _mists)
            Hide(m);
    }

    /// <summary>Settles the flares by <paramref name="dt"/> seconds.</summary>
    public void Tick(float dt)
    {
        for (int i = 0; i < _used; i++)
            if (_mists[i].Flare > 0f)
                SetFlare(_mists[i], Mathf.Max(0f, _mists[i].Flare - dt / FlareTime));
    }

    private void Hide(Mist m)
    {
        m.Quad.Visible = false;
        m.Tile = new TilePos(-1, -1);
        SetFlare(m, 0f);
    }

    private static void SetFlare(Mist m, float v)
    {
        if (m.Flare == v)
            return;
        m.Flare = v;
        m.Quad.SetInstanceShaderParameter(FlareParameter, v);
    }

    private void AddMist()
    {
        _mesh ??= new QuadMesh
        {
            Size = new Vector2(Size, Size),
            Material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = MistShader } },
        };
        var q = new MeshInstance3D { Mesh = _mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        owner.AddChild(q);
        var m = new Mist(q);
        _mists.Add(m);
        SetFlare(m, 0f);
    }

    // Breathing mist: five soft puffs circling slowly, swelling and dimming at breathing pace; six warm motes pulse
    // with the breath. `flare` swells the mist and throws the motes outward. Additive and unshaded, so it reads as
    // light in the dark and never darkens what is behind it.
    private const string MistShader = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

instance uniform float seen = 1.0;
instance uniform float flare = 0.0;
instance uniform float seed = 0.0;
uniform vec3 mist_color : source_color = vec3(0.67, 0.63, 0.75);
uniform vec3 mote_color : source_color = vec3(1.0, 0.80, 0.55);
uniform float mist_strength = 0.065;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

float puff(vec2 p, vec2 c, float r) {
	vec2 d = p - c;
	return exp(-dot(d, d) / (r * r));
}

void fragment() {
	vec2 p = (UV - 0.5) * vec2(1.0, -1.0);
	float t = mod(TIME, 3600.0) + seed;
	float breath = sin(t * 1.6) * 0.5 + 0.5;
	float swell = 1.0 + breath * 0.22 + flare * 0.35;

	float mist = 0.0;
	for (int i = 0; i < 5; i++) {
		float fi = float(i);
		float a = fi * 1.26 + t * 0.08;
		float r = (0.12 + 0.07 * sin(t * 0.4 + fi * 2.0)) * swell;
		vec2 c = vec2(cos(a) * r, sin(a) * r * 0.7 + sin(t * 0.7 + fi) * 0.03);
		mist += puff(p, c, (0.12 + 0.03 * sin(t * 0.5 + fi * 1.7)) * swell);
	}
	mist *= mist_strength * (1.0 + breath * 0.6 + flare * 0.8);

	float motes = 0.0;
	for (int i = 0; i < 6; i++) {
		float fi = float(i);
		float ph = t * (0.3 + 0.2 * fract(fi * 0.618)) + fi * 2.1;
		float s = 0.12 + breath * 0.08;
		vec2 c = vec2(cos(ph) * s, sin(ph) * s * 0.8 + 0.02 * sin(ph * 0.3));
		c += normalize(c + vec2(1e-4)) * flare * 0.18;
		motes += puff(p, c, 0.03) * 0.45 + puff(p, c, 0.008) * 0.9;
	}
	motes *= (0.4 + 0.6 * breath) * (1.0 + flare);

	float edge = smoothstep(0.5, 0.35, length(p));
	ALBEDO = (mist_color * mist + mote_color * motes) * edge * seen;
}
""";
}
