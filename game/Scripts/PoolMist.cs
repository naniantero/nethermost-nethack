using Godot;
using NetHack3D.Core;

namespace NetHack3D;

internal sealed class PoolMist(Node3D owner)
{
    private static readonly StringName WorldToLevelParameter = "world_to_level";
    private static readonly StringName CoverageParameter = "water_coverage";
    private static Shader? _shader; // shared by every LevelView's mist (tests make several)
    private const float Height = 0.3f;
    private const int MaskWidth = MapConstants.Cols + 2;
    private const int MaskHeight = MapConstants.Rows + 2;
    private readonly byte[] _coverage = new byte[MaskWidth * MaskHeight];
    private readonly List<FogVolume> _volumes = new();
    private readonly List<Rect2I> _rectangles = new();
    private readonly Dictionary<(int Left, int Width), int> _lastRun = new();
    private ImageTexture? _mask;
    private ShaderMaterial? _material;

    /// <summary>For tests: every mist volume made so far, shown or hidden, in the order they were made.</summary>
    public IReadOnlyList<FogVolume> Volumes => _volumes;

    public void Rebuild(byte[] terrain, byte[] flags, float surfaceY)
    {
        bool changed = false;
        for (int z = 0; z < MapConstants.Rows; z++)
            for (int x = 0; x < MapConstants.Cols; x++)
            {
                int tile = z * MapConstants.Cols + x;
                byte wet = terrain[tile] == (byte)TerrainKind.Water && MapConstants.CanSee(flags, tile)
                    ? byte.MaxValue
                    : (byte)0;
                int pixel = MaskIndex(x, z);
                changed |= wet != _coverage[pixel];
                _coverage[pixel] = wet;
            }

        if (_material != null)
            _material.SetShaderParameter(WorldToLevelParameter, owner.GlobalTransform.AffineInverse());
        if (!changed)
            return;

        CollectRectangles();
        if (_rectangles.Count > 0)
        {
            using var image = Image.CreateFromData(MaskWidth, MaskHeight, false, Image.Format.R8, _coverage);
            if (_material == null)
            {
                _mask = ImageTexture.CreateFromImage(image);
                _material = new ShaderMaterial { Shader = _shader ??= new Shader { Code = MistShader } };
                _material.SetShaderParameter(CoverageParameter, _mask);
                _material.SetShaderParameter(WorldToLevelParameter, owner.GlobalTransform.AffineInverse());
            }
            else
            {
                _mask!.Update(image);
            }
        }

        for (int i = 0; i < _rectangles.Count; i++)
        {
            if (i == _volumes.Count)
            {
                var newVolume = new FogVolume { Shape = RenderingServer.FogVolumeShape.Box, Material = _material };
                owner.AddChild(newVolume);
                _volumes.Add(newVolume);
            }
            var rect = _rectangles[i];
            var volume = _volumes[i];
            volume.Size = new Vector3(rect.Size.X, Height, rect.Size.Y);
            volume.Position = new Vector3(rect.Position.X + (rect.Size.X - 1) * 0.5f,
                surfaceY + Height * 0.5f, rect.Position.Y + (rect.Size.Y - 1) * 0.5f);
            volume.Visible = true;
        }
        for (int i = _rectangles.Count; i < _volumes.Count; i++)
            _volumes[i].Visible = false;
    }

    public void Clear()
    {
        Array.Clear(_coverage);
        foreach (var volume in _volumes)
            volume.Visible = false;
    }

    private void CollectRectangles()
    {
        _rectangles.Clear();
        _lastRun.Clear();
        for (int z = 0; z < MapConstants.Rows; z++)
        {
            int x = 0;
            while (x < MapConstants.Cols)
            {
                if (_coverage[MaskIndex(x, z)] == 0)
                {
                    x++;
                    continue;
                }
                int left = x;
                do { x++; } while (_coverage[MaskIndex(x, z)] != 0); // zero-padded mask border
                int width = x - left;
                var run = (left, width);
                if (_lastRun.TryGetValue(run, out int index) && _rectangles[index].End.Y == z)
                {
                    var rect = _rectangles[index];
                    _rectangles[index] = new Rect2I(left, rect.Position.Y, width, rect.Size.Y + 1);
                }
                else
                {
                    _lastRun[run] = _rectangles.Count;
                    _rectangles.Add(new Rect2I(left, z, width, 1));
                }
            }
        }
    }

    private static int MaskIndex(int x, int z) => (z + 1) * MaskWidth + x + 1;

    private const string MistShader = """
shader_type fog;

uniform sampler2D water_coverage : filter_nearest, repeat_disable;
uniform mat4 world_to_level;
uniform float density = 0.85;

bool water_at(ivec2 tile) {
	return texelFetch(water_coverage, tile, 0).r > 0.5;
}

float density_at(vec3 p, vec3 uv) {
	// Each froxel belongs to at most one rectangle, even where two boxes meet.
	if (any(lessThan(uv, vec3(0.0))) || any(greaterThanEqual(uv, vec3(1.0)))) {
		return 0.0;
	}

	vec2 tile = floor(p.xz + vec2(0.5));
	vec2 offset = p.xz - tile;
	vec2 edge_distance = vec2(0.5) - abs(offset);
	ivec2 cell = ivec2(tile) + ivec2(1); // padded texture border
	ivec2 direction = ivec2(sign(offset));
	float shore = 1.0;
	if (!water_at(cell + ivec2(direction.x, 0))) {
		shore = min(shore, edge_distance.x);
	}
	if (!water_at(cell + ivec2(0, direction.y))) {
		shore = min(shore, edge_distance.y);
	}
	if (!water_at(cell + direction)) {
		shore = min(shore, length(edge_distance)); // round off a dry inside corner
	}

	float vertical = smoothstep(0.0, 0.22, uv.y) * (1.0 - smoothstep(0.24, 1.0, uv.y));
	return density * vertical * smoothstep(0.17, 0.34, shore);
}

void fog() {
	vec3 p = (world_to_level * vec4(WORLD_POSITION, 1.0)).xyz;
	vec3 center = (world_to_level * vec4(OBJECT_POSITION, 1.0)).xyz;
	vec3 uv = (p - center) / SIZE + vec3(0.5);
	// Reading SDF replaces Godot's per-box edge fade with a sharp geometry bound.
	DENSITY = SDF <= 0.0 ? density_at(p, uv) : 0.0;
	ALBEDO = vec3(0.78);
	EMISSION = vec3(0.0);
}
""";
}
