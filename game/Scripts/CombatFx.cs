using System.Collections.Generic;
using Godot;

namespace NetHack3D;

/// <summary>
/// Plays the combat events of a Snapshot over the models LevelView drew: hits
/// flash and knock the target back, attackers lunge, misses puff dust, words
/// rise over the creatures. Events play in order, EventStagger seconds apart;
/// nothing here holds up a Command (ADR 0003: the view only shows).
/// </summary>
[GlobalClass]
public partial class CombatFx : Node3D
{
    public const float EventStagger = 0.1f;
    public const float WordTime = 0.8f;
    public const float WordRise = 0.6f;
    public const float WordY = 1.3f;
    public const float FlashTime = 0.25f;
    public static readonly Color FlashColor = new(1, 0.15f, 0.1f, 0.6f);
    public const float KnockDist = 0.15f;
    public const float KnockTime = 0.2f;
    public const float LungeDist = 0.3f;
    public const float LungeTime = 0.25f;
    public const float DustTime = 0.4f;
    public static readonly Color HitColor = new(1, 0.95f, 0.85f);
    public static readonly Color MissColor = new(0.7f, 0.7f, 0.7f);
    public static readonly Color KillColor = new(1, 0.4f, 0.2f);
    public const float FallTime = 0.4f;
    public const float SinkTime = 1.0f;
    public const float SinkDepth = 0.4f;
    public const float BloodSize = 0.9f;
    public const float BloodSpread = 1.5f;
    public const float BloodFade = 60.0f;
    public static readonly Color BloodColor = new(0.35f, 0.02f, 0.02f, 0.85f);
    public static readonly Color CorpseShade = new(0, 0, 0, 0.45f);
    public static readonly Color HeroRimColor = new(1.0f, 0.88f, 0.65f);
    public static readonly Color MonsterRimColor = new(0.92f, 0.46f, 0.38f);
    public static readonly Color DeathDissolveColor = new(1.0f, 0.40f, 0.08f);
    public const float VanishDissolveTime = 0.35f;

    private const string RimShaderCode = """
shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back;

uniform vec3 rim_color : source_color = vec3(0.65, 0.82, 1.0);
uniform float rim_power : hint_range(1.0, 8.0) = 3.2;
uniform float rim_strength : hint_range(0.0, 2.0) = 0.55;

void fragment() {
	float ndv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float rim = pow(1.0 - ndv, rim_power);
	ALBEDO = rim_color * (rim * rim_strength);
}
""";

    private const string DissolveShaderCode = """
shader_type spatial;
render_mode cull_disabled;

uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D albedo_tex : source_color, hint_default_white;
uniform float roughness : hint_range(0.0, 1.0) = 0.7;
uniform float metallic : hint_range(0.0, 1.0) = 0.0;
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform float edge_width : hint_range(0.01, 0.3) = 0.09;
uniform vec3 edge_color : source_color = vec3(1.0, 0.40, 0.08);
uniform float edge_energy : hint_range(0.0, 6.0) = 2.6;
uniform float noise_scale = 5.5;

varying vec3 local_pos;

float hash3(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float n000 = hash3(i + vec3(0.0, 0.0, 0.0));
	float n100 = hash3(i + vec3(1.0, 0.0, 0.0));
	float n010 = hash3(i + vec3(0.0, 1.0, 0.0));
	float n110 = hash3(i + vec3(1.0, 1.0, 0.0));
	float n001 = hash3(i + vec3(0.0, 0.0, 1.0));
	float n101 = hash3(i + vec3(1.0, 0.0, 1.0));
	float n011 = hash3(i + vec3(0.0, 1.0, 1.0));
	float n111 = hash3(i + vec3(1.0, 1.0, 1.0));
	float nx00 = mix(n000, n100, f.x);
	float nx10 = mix(n010, n110, f.x);
	float nx01 = mix(n001, n101, f.x);
	float nx11 = mix(n011, n111, f.x);
	float nxy0 = mix(nx00, nx10, f.y);
	float nxy1 = mix(nx01, nx11, f.y);
	return mix(nxy0, nxy1, f.z);
}

void vertex() {
	local_pos = VERTEX;
}

void fragment() {
	float n = noise3(local_pos * noise_scale) * 0.65 + noise3(local_pos * (noise_scale * 2.1) + vec3(3.7, 1.9, 5.3)) * 0.35;
	float h_bias = clamp(local_pos.y * 0.5, 0.0, 1.0);
	float mask = clamp(mix(n, h_bias, 0.22), 0.0, 1.0);
	float cut = amount * (1.0 + edge_width) - edge_width;
	if (mask <= cut) {
		discard;
	}
	float e = smoothstep(cut, cut + edge_width, mask);
	vec3 tex = texture(albedo_tex, UV).rgb * albedo_color.rgb;
	ALBEDO = mix(edge_color, tex, e);
	ROUGHNESS = roughness;
	METALLIC = metallic;
	EMISSION = edge_color * (edge_energy * (1.0 - e));
}
""";

    // GDScript-compatible constant getters
    public static float event_stagger() => EventStagger;
    public static float word_time() => WordTime;
    public static float flash_time() => FlashTime;
    public static float lunge_time() => LungeTime;
    public static float fall_time() => FallTime;
    public static float sink_time() => SinkTime;
    public static Color corpse_shade() => CorpseShade;

    private static ImageTexture? _bloodTex;
    private static SphereMesh? _dustMesh;
    private static Shader? _rimShader;
    private static Shader? _dissolveShader;
    private static ShaderMaterial? _heroRimMat;
    private static ShaderMaterial? _monsterRimMat;
    private static readonly Dictionary<(Material, bool), Material> _rimmedCache = new();

    public static Shader GetRimShader() => _rimShader ??= new Shader { Code = RimShaderCode };
    public static Shader GetDissolveShader() => _dissolveShader ??= new Shader { Code = DissolveShaderCode };

    /// <summary>
    /// Attaches an additive Fresnel rim NextPass to every opaque surface of a live
    /// character model without touching MaterialOverlay (so combat flashes still work).
    /// </summary>
    public static void ApplyRim(Node3D model, bool isHero)
    {
        var rimMat = isHero
            ? (_heroRimMat ??= MakeRimMaterial(HeroRimColor, 3.0f, 0.55f))
            : (_monsterRimMat ??= MakeRimMaterial(MonsterRimColor, 3.3f, 0.42f));

        foreach (var mi in Meshes(model))
        {
            if (mi.Mesh == null)
                continue;
            int surfaces = mi.Mesh.GetSurfaceCount();
            for (int s = 0; s < surfaces; s++)
            {
                var src = mi.GetActiveMaterial(s);
                if (src == null)
                    continue;
                var key = (src, isHero);
                if (!_rimmedCache.TryGetValue(key, out var wrapped))
                {
                    wrapped = (Material)src.Duplicate();
                    wrapped.NextPass = rimMat;
                    _rimmedCache[key] = wrapped;
                }
                mi.SetSurfaceOverrideMaterial(s, wrapped);
            }
        }
    }

    private static ShaderMaterial MakeRimMaterial(Color color, float power, float strength)
    {
        var m = new ShaderMaterial { Shader = GetRimShader() };
        m.SetShaderParameter("rim_color", color);
        m.SetShaderParameter("rim_power", power);
        m.SetShaderParameter("rim_strength", strength);
        return m;
    }

    /// <summary>
    /// Replaces a model's surface materials with glowing noise-dissolve materials and
    /// returns them so a Tween can drive their "amount" parameter from 0 to 1.
    /// </summary>
    public static List<ShaderMaterial> PrepareDissolve(Node3D model, Color edgeColor, float edgeEnergy = 2.6f)
    {
        var mats = new List<ShaderMaterial>();
        var shader = GetDissolveShader();
        foreach (var mi in Meshes(model))
        {
            if (mi.Mesh == null)
                continue;
            int surfaces = mi.Mesh.GetSurfaceCount();
            for (int s = 0; s < surfaces; s++)
            {
                var src = mi.GetActiveMaterial(s);
                var dm = new ShaderMaterial { Shader = shader };
                dm.SetShaderParameter("edge_color", edgeColor);
                dm.SetShaderParameter("edge_energy", edgeEnergy);
                dm.SetShaderParameter("amount", 0.0f);
                if (src is BaseMaterial3D bm)
                {
                    dm.SetShaderParameter("albedo_color", bm.AlbedoColor);
                    if (bm.AlbedoTexture != null)
                        dm.SetShaderParameter("albedo_tex", bm.AlbedoTexture);
                    dm.SetShaderParameter("roughness", bm.Roughness);
                    dm.SetShaderParameter("metallic", bm.Metallic);
                }
                mi.SetSurfaceOverrideMaterial(s, dm);
                mats.Add(dm);
            }
        }
        return mats;
    }

    /// <summary>
    /// Spawns a short-lived dissolving echo of a scene at world position `at` (for
    /// teleports and vanishes), freed automatically when the dissolve finishes.
    /// </summary>
    public Node3D SpawnDissolveEcho(PackedScene scene, Vector3 at, Vector3 faceToward, Color edgeColor, float duration = VanishDissolveTime)
    {
        var ghost = scene.Instantiate<Node3D>();
        AddChild(ghost);
        ghost.GlobalPosition = at;
        if (faceToward.LengthSquared() > 0.0001f)
            ghost.LookAt(at + new Vector3(faceToward.X, 0.0f, faceToward.Z), Vector3.Up, true);
        if (ghost.FindChild("AnimationPlayer", true, false) is AnimationPlayer anim)
            anim.Stop();

        var mats = PrepareDissolve(ghost, edgeColor, 3.0f);
        var tw = ghost.CreateTween();
        if (mats.Count > 0)
        {
            foreach (var dm in mats)
                tw.Parallel().TweenProperty(dm, "shader_parameter/amount", 1.0f, duration)
                    .SetEase(Tween.EaseType.In)
                    .SetTrans(Tween.TransitionType.Quad);
        }
        else
        {
            tw.TweenInterval(duration);
        }
        tw.Chain().TweenCallback(Callable.From(ghost.QueueFree));
        return ghost;
    }

    private readonly List<Decal> _blood = new();
    private int _gen;

    /// <summary>
    /// Schedules each event i * EventStagger seconds from now. Returns at once.
    /// </summary>
    public void Play(Godot.Collections.Array events, LevelView view)
    {
        int gen = _gen;
        for (int i = 0; i < events.Count; i++)
        {
            var ev = events[i].AsGodotDictionary();
            if (i == 0)
            {
                Fire(ev, view, gen);
            }
            else
            {
                var captured = ev;
                GetTree().CreateTimer(i * EventStagger).Timeout += () => Fire(captured, view, gen);
            }
        }
    }

    public void play(Godot.Collections.Array events, LevelView view) => Play(events, view);

    /// <summary>
    /// Frees every effect (words, dust, blood) and drops scheduled events: the
    /// Level changed or the game restarts.
    /// </summary>
    public void Clear()
    {
        _gen++;
        foreach (var child in GetChildren())
            child.QueueFree();
        _blood.Clear();
    }

    public void clear() => Clear();

    private void Fire(Godot.Collections.Dictionary e, LevelView view, int gen)
    {
        if (gen != _gen || !IsInstanceValid(view))
            return;

        var at = new Vector2I(e["x"].AsInt32(), e["y"].AsInt32());
        var from = new Vector2I(e["from_x"].AsInt32(), e["from_y"].AsInt32());
        var target = view.ModelAt(at);
        var attacker = from != at ? view.ModelAt(from) : null;
        var at3 = new Vector3(at.X, 0, at.Y);
        var from3 = new Vector3(from.X, 0, from.Y);
        string kind = e["kind"].AsString();

        switch (kind)
        {
            case "hit":
            case "hero_hit":
                if (target != null)
                {
                    Flash(target);
                    PlayOnce(view.AnimOf(target), "hurt");
                    Knock(view.BodyOf(target), at3 - from3);
                }
                if (attacker != null)
                    Attack(view, attacker, at3 - from3);
                if (kind == "hit")
                    Word(at3, "Hit", HitColor);
                break;

            case "miss":
            case "hero_miss":
                if (kind == "miss")
                    Dust(at3);
                if (attacker != null)
                    Attack(view, attacker, at3 - from3);
                Word(at3, "Miss", MissColor);
                break;

            case "hero_die":
                view.CollapseHero();
                break;

            case "kill":
                if (view.Dying.TryGetValue(at, out var dying))
                    Fall(dying, view.CorpseFollows(at));
                Blood(at3);
                Word(at3, "Killed", KillColor);
                break;
        }
    }

    private void Attack(LevelView view, Node3D attacker, Vector3 toward)
    {
        PlayOnce(view.AnimOf(attacker), "attack");
        Lunge(view.BodyOf(attacker), toward);
    }

    /// <summary>
    /// A billboard word rising WordRise and fading over WordTime, then freed.
    /// </summary>
    public Label3D Word(Vector3 at, string text, Color color)
    {
        var l = new Label3D
        {
            Text = text,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 64,
            PixelSize = 0.006f,
            OutlineSize = 12,
            OutlineModulate = new Color(0, 0, 0, 0.8f),
            Modulate = color,
        };
        AddChild(l);
        l.GlobalPosition = at + new Vector3(0, WordY, 0);
        var tw = l.CreateTween().SetParallel();
        tw.TweenProperty(l, "position:y", l.Position.Y + WordRise, WordTime).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(l, "modulate:a", 0.0f, WordTime).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(l.QueueFree));
        return l;
    }

    public Label3D word(Vector3 at, string text, Color color) => Word(at, text, color);

    /// <summary>
    /// Every mesh under the model gets one shared red overlay that fades out.
    /// </summary>
    public void Flash(Node3D model)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = FlashColor,
        };
        var meshes = Meshes(model);
        foreach (var mi in meshes)
            mi.MaterialOverlay = mat;
        var tw = model.CreateTween();
        tw.TweenProperty(mat, "albedo_color:a", 0.0f, FlashTime);
        tw.TweenCallback(Callable.From(() =>
        {
            foreach (var mi in meshes)
            {
                if (IsInstanceValid(mi) && mi.MaterialOverlay == mat)
                    mi.MaterialOverlay = null;
            }
        }));
    }

    public void flash(Node3D model) => Flash(model);

    public void Knock(Node3D? body, Vector3 away) => OutAndBack(body, away, KnockDist, KnockTime);
    public void knock(Node3D? body, Vector3 away) => Knock(body, away);

    public void Lunge(Node3D? body, Vector3 toward) => OutAndBack(body, toward, LungeDist, LungeTime);
    public void lunge(Node3D? body, Vector3 toward) => Lunge(body, toward);

    /// <summary>
    /// The model tips onto its side over FallTime. If a corpse model takes its
    /// place it is freed then; else it sinks and fades over SinkTime first.
    /// </summary>
    public void Fall(Node3D model, bool corpseFollows)
    {
        if (model.HasMeta("tween"))
        {
            if (model.GetMeta("tween").AsGodotObject() is Tween walkTw && IsInstanceValid(walkTw))
                walkTw.Kill();
        }
        var body = RigOf(model);
        if (body.HasMeta("fx_tween"))
        {
            if (body.GetMeta("fx_tween").AsGodotObject() is Tween fxTw && IsInstanceValid(fxTw))
                fxTw.Kill();
            body.Position = body.GetMeta("rest", body.Position).AsVector3();
        }
        var tw = model.CreateTween();
        var anim = model.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        if (PlayOnce(anim, "die"))
        {
            tw.TweenInterval(FallTime);
        }
        else
        {
            tw.TweenProperty(body, "rotation:z", Mathf.Pi / 2.0f, FallTime)
                .SetEase(Tween.EaseType.In)
                .SetTrans(Tween.TransitionType.Quad);
        }
        if (!corpseFollows)
        {
            var dissolveMats = PrepareDissolve(model, DeathDissolveColor);
            tw.TweenProperty(model, "position:y", model.Position.Y - SinkDepth * 0.25f, SinkTime);
            foreach (var dm in dissolveMats)
                tw.Parallel().TweenProperty(dm, "shader_parameter/amount", 1.0f, SinkTime)
                    .SetEase(Tween.EaseType.In)
                    .SetTrans(Tween.TransitionType.Quad);
        }
        tw.TweenCallback(Callable.From(model.QueueFree));
    }

    public void fall(Node3D model, bool corpseFollows) => Fall(model, corpseFollows);

    /// <summary>
    /// A dark red pool spreading on the floor, fading over BloodFade, then freed.
    /// </summary>
    public Decal Blood(Vector3 at)
    {
        var d = new Decal
        {
            Size = new Vector3(BloodSize, 0.6f, BloodSize),
            TextureAlbedo = BloodTexture(),
            Modulate = BloodColor,
        };
        var rot = d.Rotation;
        rot.Y = Mathf.PosMod(at.X * 1.7f + at.Z * 2.9f, Mathf.Tau);
        d.Rotation = rot;
        AddChild(d);
        d.GlobalPosition = at;
        d.Scale = new Vector3(0.3f, 1.0f, 0.3f);
        _blood.Add(d);
        var tw = d.CreateTween().SetParallel();
        tw.TweenProperty(d, "scale", Vector3.One, BloodSpread)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        tw.TweenProperty(d, "modulate:a", 0.0f, BloodFade).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(() =>
        {
            _blood.Remove(d);
            d.QueueFree();
        }));
        return d;
    }

    public Decal blood(Vector3 at) => Blood(at);

    private static ImageTexture BloodTexture()
    {
        if (_bloodTex != null)
            return _bloodTex;

        const int n = 64;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) / n * 2.0f - Vector2.One;
                float a = p.Angle();
                float edge = 0.72f + 0.12f * Mathf.Sin(3.0f * a + 0.7f) + 0.07f * Mathf.Sin(5.0f * a + 2.1f) + 0.04f * Mathf.Sin(11.0f * a);
                float r = p.Length();
                float alpha = 1.0f - Mathf.SmoothStep(edge - 0.08f, edge, r);
                alpha *= 0.8f + 0.2f * (1.0f - r);
                img.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp(alpha, 0.0f, 1.0f)));
            }
        }
        _bloodTex = ImageTexture.CreateFromImage(img);
        return _bloodTex;
    }

    /// <summary>
    /// The part of a monster model effects move: its first child (the rig), so walk
    /// tweens on the model itself aren't disturbed.
    /// </summary>
    public static Node3D RigOf(Node3D model)
    {
        foreach (var c in model.GetChildren())
        {
            if (c is Node3D n3d)
                return n3d;
        }
        return model;
    }

    public static Node3D rig_of(Node3D model) => RigOf(model);

    /// <summary>
    /// A small grey puff on the floor, freed when done.
    /// </summary>
    public void Dust(Vector3 at)
    {
        if (_dustMesh == null)
        {
            _dustMesh = new SphereMesh
            {
                Radius = 0.05f,
                Height = 0.1f,
                RadialSegments = 6,
                Rings = 3,
                Material = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.55f, 0.52f, 0.48f),
                    Roughness = 1.0f,
                },
            };
        }
        var p = new CpuParticles3D
        {
            OneShot = true,
            Amount = 8,
            Lifetime = DustTime,
            Explosiveness = 1.0f,
            Direction = Vector3.Up,
            Spread = 70.0f,
            InitialVelocityMin = 0.6f,
            InitialVelocityMax = 1.2f,
            Gravity = new Vector3(0, -2, 0),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.0f,
            Mesh = _dustMesh,
        };
        AddChild(p);
        p.GlobalPosition = at + new Vector3(0, 0.1f, 0);
        p.Emitting = true;
        var tw = p.CreateTween();
        tw.TweenInterval(DustTime + 0.2f);
        tw.TweenCallback(Callable.From(p.QueueFree));
    }

    public void dust(Vector3 at) => Dust(at);

    private void OutAndBack(Node3D? body, Vector3 dir, float dist, float secs)
    {
        if (body == null || dir.LengthSquared() < 0.0001f)
            return;
        if (!body.HasMeta("rest"))
            body.SetMeta("rest", body.Position);
        var rest = body.GetMeta("rest").AsVector3();
        if (body.HasMeta("fx_tween"))
        {
            if (body.GetMeta("fx_tween").AsGodotObject() is Tween oldTw && IsInstanceValid(oldTw))
                oldTw.Kill();
        }
        body.Position = rest;
        var local = dir.Normalized() * dist;
        if (body.GetParent() is Node3D parent)
            local = parent.GlobalBasis.Inverse() * local;
        var tw = body.CreateTween();
        body.SetMeta("fx_tween", tw);
        tw.TweenProperty(body, "position", rest + local, secs * 0.5f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Quad);
        tw.TweenProperty(body, "position", rest, secs * 0.5f)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Quad);
    }

    public static Godot.Collections.Array<MeshInstance3D> Meshes(Node3D model)
    {
        var list = new Godot.Collections.Array<MeshInstance3D>();
        if (model is MeshInstance3D selfMi)
            list.Add(selfMi);
        foreach (var n in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is MeshInstance3D mi)
                list.Add(mi);
        }
        return list;
    }

    public static Godot.Collections.Array<MeshInstance3D> _meshes(Node3D model) => Meshes(model);

    public static bool PlayOnce(AnimationPlayer? anim, string name)
    {
        if (anim == null || !anim.HasAnimation(name))
            return false;
        anim.GetAnimation(name).LoopMode = Animation.LoopModeEnum.None;
        anim.ClearQueue();
        anim.Play(name, 0.05);
        anim.Seek(0.0, true);
        if (name != "die" && anim.HasAnimation("idle"))
        {
            anim.GetAnimation("idle").LoopMode = Animation.LoopModeEnum.Linear;
            anim.Queue("idle");
        }
        return true;
    }
}
