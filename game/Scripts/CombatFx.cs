using System.Collections.Generic;
using Godot;
using NetHack3D.Core;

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
    // Node meta keys: the tween running on a node (so a new one kills it first), a rig's rest position, cached heights.
    public static readonly StringName WalkTweenMeta = "tween";
    private static readonly StringName FxTweenMeta = "fx_tween";
    private static readonly StringName ScaleTweenMeta = "scale_tween";
    private static readonly StringName RestMeta = "rest";
    private static readonly StringName HitHeightMeta = "hit_h";
    private static readonly StringName WordHeightMeta = "word_h";

    private const float EventStagger = 0.1f;
    public const float WordTime = 0.8f;
    public const float WordRise = 0.6f;
    public const float WordY = 1.3f;
    public const float WordGap = 0.35f;
    public const float FlashTime = 0.25f;
    public static readonly Color FlashColor = new(1, 0.15f, 0.1f, 0.6f);
    public const float KnockDist = 0.15f;
    public const float KnockTime = 0.2f;
    public const float LungeDist = 0.3f;
    private const float LungeTime = 0.25f;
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
    public const float SquashTime = 0.18f;
    public const float SparkTime = 0.35f;
    public const float DefaultHitHeight = 0.6f;
    public const float HitFraction = 0.6f;
    public static readonly Color HitSparkColor = new(1.0f, 0.88f, 0.55f);
    public static readonly Color HeroHitSparkColor = new(1.0f, 0.38f, 0.22f);
    public static readonly Color KillSparkColor = new(1.0f, 0.58f, 0.18f);
    public static readonly Color HeroDieSparkColor = new(1.0f, 0.22f, 0.12f);

    /// <summary>How much a combat event shakes, stops and sparks. Medium: for tests.</summary>
    public enum FeedbackTier
    {
        Small,
        Medium,
    }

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

    private static ImageTexture? _bloodTex;
    private static SphereMesh? _dustMesh;
    private static BoxMesh? _sparkMesh;
    private static Shader? _rimShader;
    private static Shader? _dissolveShader;
    private static ShaderMaterial? _heroRimMat;
    private static ShaderMaterial? _monsterRimMat;
    /// <summary>
    /// Each model material with its rim pass, shared by every model of that file: bounded by the model files'
    /// materials (LevelView keeps the scenes for the run), so never cleared.
    /// </summary>
    private static readonly Dictionary<(Material, bool), Material> _rimmedCache = new();

    public static Shader GetRimShader() => _rimShader ??= new Shader { Code = RimShaderCode };
    public static Shader GetDissolveShader() => _dissolveShader ??= new Shader { Code = DissolveShaderCode };

    /// <summary>For tests: whether <paramref name="model"/> wears the Fresnel rim of <see cref="ApplyRim"/>.</summary>
    public static bool HasRim(Node3D model) => AnySurfaceMaterial(model, m => m.NextPass is ShaderMaterial sm && sm.Shader == GetRimShader());

    /// <summary>For tests: whether <paramref name="model"/> wears the dissolve of <see cref="PrepareDissolve"/>.</summary>
    public static bool IsDissolving(Node3D model) => AnySurfaceMaterial(model, m => m is ShaderMaterial sm && sm.Shader == GetDissolveShader());

    /// <summary>For tests: whether an overlay covers <paramref name="model"/>: a hit's red flash on a live model (a corpse
    /// keeps its shade overlay).</summary>
    public static bool IsFlashing(Node3D model)
    {
        foreach (var mi in Meshes(model))
            if (mi.MaterialOverlay != null)
                return true;
        return false;
    }

    private static bool AnySurfaceMaterial(Node3D model, System.Func<Material, bool> test)
    {
        foreach (var mi in Meshes(model))
            if (mi.Mesh != null && mi.Mesh.GetSurfaceCount() > 0 && mi.GetActiveMaterial(0) is { } m && test(m))
                return true;
        return false;
    }

    /// <summary>For tests: the text of every combat word (Hit, Miss, Killed…) on screen.</summary>
    public List<string> WordsShown()
    {
        var shown = new List<string>();
        foreach (var c in GetChildren())
            if (c is Label3D { Visible: true } l)
                shown.Add(l.Text);
        return shown;
    }

    /// <summary>For tests: blood decals on screen.</summary>
    public int BloodShown()
    {
        int n = 0;
        foreach (var c in GetChildren())
            if (c is Decal { Visible: true })
                n++;
        return n;
    }

    /// <summary>For tests: spark and dust bursts still playing.</summary>
    public int BurstCount()
    {
        int n = 0;
        foreach (var c in GetChildren())
            if (c is CpuParticles3D)
                n++;
        return n;
    }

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
        LevelView.FindAnim(ghost)?.Stop();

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

    private ColorRect? _bloodMist;
    private Tween? _bloodMistFade;

    private int _gen;
    private int _hitStopId;

    /// <summary>Optional camera wired by Main for trauma-based shake.</summary>
    public FollowCamera? Camera { get; set; }

    public override void _ExitTree()
    {
        _gen++; // scheduled events (Play's timers) find nothing to do
        if (_hitStopId > 0 && !Mathf.IsEqualApprox((float)Engine.TimeScale, 1.0f))
        {
            _hitStopId++;
            Engine.TimeScale = 1.0;
        }
    }

    /// <summary>
    /// Schedules each event i * EventStagger seconds from now. Returns at once.
    /// </summary>
    public void Play(IReadOnlyList<CombatEvent> events, LevelView view)
    {
        int gen = _gen;
        for (int i = 0; i < events.Count; i++)
        {
            var ev = events[i];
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

    public void FlashBloodMist(float healthFractionLost)
    {
        if (_bloodMist == null)
        {
            _bloodMist = new ColorRect
            {
                Name = "BloodMist",
                Modulate = new Color(1f, 1f, 1f, 0f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/blood_mist.gdshader") },
            };
            AddChild(_bloodMist);
            _bloodMist.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }

        _bloodMistFade?.Kill();
        _bloodMist.Show();
        float addedOpacity = Mathf.Clamp(healthFractionLost, 0.12f, 0.45f);
        float opacity = Mathf.Min(_bloodMist.Modulate.A + addedOpacity, 0.8f);
        _bloodMist.Modulate = new Color(1f, 1f, 1f, opacity);
        _bloodMistFade = _bloodMist.CreateTween().SetIgnoreTimeScale(true);
        _bloodMistFade.TweenProperty(_bloodMist, "modulate:a", 0f, 2.4)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _bloodMistFade.TweenCallback(Callable.From(_bloodMist.Hide));
    }

    /// <summary>
    /// Frees every effect (words, dust, blood) and drops scheduled events: the
    /// Level changed or the game restarts.
    /// </summary>
    public void Clear()
    {
        _bloodMistFade?.Kill();
        _bloodMistFade = null;
        _bloodMist?.Hide();
        _bloodMist = null;
        _gen++;
        _hitStopId++;
        Engine.TimeScale = 1.0;
        foreach (var child in GetChildren())
            child.QueueFree();
    }

    private void Fire(CombatEvent e, LevelView view, int gen)
    {
        if (gen != _gen || !IsInstanceValid(view))
            return;

        var at = new Vector2I(e.X, e.Y);
        var from = new Vector2I(e.FromX, e.FromY);
        var target = view.ModelAt(at);
        var attacker = from != at ? view.ModelAt(from) : null;
        var at3 = LevelView.TileCentre(at);
        var from3 = LevelView.TileCentre(from);
        string kind = e.Kind;

        switch (kind)
        {
            case CombatEvent.Hit:
            case CombatEvent.HeroHit:
                bool isHeroHit = kind == CombatEvent.HeroHit;
                if (target != null)
                {
                    var targetBody = view.BodyOf(target);
                    Flash(target);
                    PlayOnce(view.AnimOf(target), "hurt");
                    Knock(targetBody, at3 - from3);
                    SquashStretch(targetBody,
                        isHeroHit ? new Vector3(1.28f, 0.72f, 1.28f) : new Vector3(1.25f, 0.75f, 1.25f),
                        isHeroHit ? 0.20f : SquashTime);
                }
                if (attacker != null)
                {
                    Attack(view, attacker, at3 - from3);
                    SquashStretch(view.BodyOf(attacker), new Vector3(0.88f, 1.12f, 1.12f), 0.16f);
                }
                if (kind == CombatEvent.Hit)
                    Word(at3, "Hit", HitColor, WordHeight(target));
                ApplyFeedback(
                    at3,
                    trauma: isHeroHit ? 0.48f : 0.34f,
                    hitStopDuration: isHeroHit ? 0.05f : 0.04f,
                    hitStopSlow: isHeroHit ? 0.06f : 0.08f,
                    sparkCount: isHeroHit ? 12 : 10,
                    sparkColor: isHeroHit ? HeroHitSparkColor : HitSparkColor,
                    sparkHeight: HitHeight(target));
                break;

            case CombatEvent.Miss:
            case CombatEvent.HeroMiss:
                if (kind == CombatEvent.Miss)
                    Dust(at3);
                if (attacker != null)
                {
                    Attack(view, attacker, at3 - from3);
                    SquashStretch(view.BodyOf(attacker), new Vector3(0.92f, 1.08f, 1.08f), 0.14f);
                }
                Word(at3, "Miss", MissColor, WordHeight(target));
                Feedback(FeedbackTier.Small, at3);
                break;

            case CombatEvent.HeroDie:
                view.CollapseHero();
                ApplyFeedback(
                    at3,
                    trauma: 0.95f,
                    hitStopDuration: 0.12f,
                    hitStopSlow: 0.04f,
                    sparkCount: 28,
                    sparkColor: HeroDieSparkColor,
                    sparkHeight: HitHeight(target));
                break;

            case CombatEvent.Kill:
                if (view.Dying.TryGetValue(at, out var dying))
                    Fall(dying, view.CorpseFollows(at));
                Blood(at3);
                Word(at3, "Killed", KillColor, WordHeight(dying ?? target));
                ApplyFeedback(
                    at3,
                    trauma: 0.72f,
                    hitStopDuration: 0.09f,
                    hitStopSlow: 0.05f,
                    sparkCount: 22,
                    sparkColor: KillSparkColor,
                    sparkHeight: HitHeight(dying ?? target));
                break;
        }
    }

    /// <summary>
    /// Fires a proportional feedback bundle for a discrete event tier.
    /// </summary>
    public void Feedback(FeedbackTier tier, Vector3 at)
    {
        switch (tier)
        {
            case FeedbackTier.Small:
                ApplyFeedback(at, trauma: 0.12f, hitStopDuration: 0.0f, hitStopSlow: 1.0f, sparkCount: 0, sparkColor: HitSparkColor);
                break;
            case FeedbackTier.Medium:
                ApplyFeedback(at, trauma: 0.38f, hitStopDuration: 0.045f, hitStopSlow: 0.08f, sparkCount: 10, sparkColor: HitSparkColor);
                break;
        }
    }

    private void ApplyFeedback(Vector3 at, float trauma, float hitStopDuration, float hitStopSlow, int sparkCount, Color sparkColor,
        float sparkHeight = DefaultHitHeight)
    {
        if (trauma > 0.0f && Camera != null && IsInstanceValid(Camera))
            Camera.AddTrauma(trauma);
        if (hitStopDuration > 0.0f)
            HitStop(hitStopDuration, hitStopSlow);
        if (sparkCount > 0)
            Sparks(at, sparkCount, sparkColor, sparkHeight);
    }

    /// <summary>
    /// Slows Engine.TimeScale for `duration` real seconds and restores it to 1.0.
    /// Overlapping calls advance _hitStopId so only the newest timer restores time.
    /// </summary>
    public void HitStop(float duration = 0.05f, float slow = 0.08f)
    {
        if (duration <= 0.0f || !IsInsideTree())
            return;
        int myId = ++_hitStopId;
        Engine.TimeScale = Mathf.Clamp(slow, 0.01f, 1.0f);
        var timer = GetTree().CreateTimer(duration, true, false, true);
        timer.Timeout += () =>
        {
            if (myId == _hitStopId)
                Engine.TimeScale = 1.0;
        };
    }

    /// <summary>
    /// Eased squash-and-stretch pop on a body/rig: kills any prior scale tween
    /// so overlapping hits always return cleanly to Vector3.One.
    /// </summary>
    public void SquashStretch(Node3D? body, Vector3 peakScale, float duration = SquashTime)
    {
        if (body == null || !IsInstanceValid(body))
            return;
        KillMetaTween(body, ScaleTweenMeta);
        body.Scale = peakScale;
        var tw = body.CreateTween();
        body.SetMeta(ScaleTweenMeta, tw);
        tw.TweenProperty(body, "scale", Vector3.One, duration)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
    }

    private void Attack(LevelView view, Node3D attacker, Vector3 toward)
    {
        PlayOnce(view.AnimOf(attacker), "attack");
        Lunge(view.BodyOf(attacker), toward);
    }

    /// <summary>
    /// A billboard word rising WordRise and fading over WordTime, then freed.
    /// </summary>
    public Label3D Word(Vector3 at, string text, Color color, float y = WordY)
    {
        var l = new Label3D
        {
            Text = text,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 64,
            PixelSize = 0.006f,
            OutlineSize = 12,
            OutlineModulate = LevelView.WordOutline,
            Modulate = color,
        };
        AddChild(l);
        l.GlobalPosition = at + new Vector3(0, y, 0);
        var tw = l.CreateTween().SetParallel();
        tw.TweenProperty(l, "position:y", l.Position.Y + WordRise, WordTime).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(l, "modulate:a", 0.0f, WordTime).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(l.QueueFree));
        return l;
    }

    /// <summary>
    /// Every mesh under the model gets one shared red overlay that fades out.
    /// </summary>
    private void Flash(Node3D model)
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

    private void Knock(Node3D? body, Vector3 away) => OutAndBack(body, away, KnockDist, KnockTime);

    private void Lunge(Node3D? body, Vector3 toward) => OutAndBack(body, toward, LungeDist, LungeTime);

    /// <summary>
    /// The model tips onto its side over FallTime. If a corpse model takes its
    /// place it is freed then; else it sinks and fades over SinkTime first.
    /// </summary>
    private void Fall(Node3D model, bool corpseFollows)
    {
        KillMetaTween(model, WalkTweenMeta);
        var body = RigOf(model);
        if (KillMetaTween(body, FxTweenMeta))
            body.Position = body.GetMeta(RestMeta, body.Position).AsVector3();
        if (KillMetaTween(body, ScaleTweenMeta))
            body.Scale = Vector3.One;
        var tw = model.CreateTween();
        var anim = LevelView.FindAnim(model);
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

    /// <summary>
    /// A dark red pool spreading on the floor, fading over BloodFade, then freed.
    /// </summary>
    private Decal Blood(Vector3 at)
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
        var tw = d.CreateTween().SetParallel();
        tw.TweenProperty(d, "scale", Vector3.One, BloodSpread)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        tw.TweenProperty(d, "modulate:a", 0.0f, BloodFade).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(d.QueueFree));
        return d;
    }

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

    /// <summary>Kills the tween kept in `node`'s meta `key`, if it still runs; true when the node has that meta at all.</summary>
    public static bool KillMetaTween(Node node, StringName key)
    {
        if (!node.HasMeta(key))
            return false;
        if (node.GetMeta(key).AsGodotObject() is Tween tw && IsInstanceValid(tw))
            tw.Kill();
        return true;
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

    /// <summary>
    /// A small grey puff on the floor, freed when done.
    /// </summary>
    private void Dust(Vector3 at)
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

    /// <summary>
    /// Bright HDR impact spark burst at hit height, freed automatically when done.
    /// </summary>
    public CpuParticles3D Sparks(Vector3 at, int amount, Color color, float height = DefaultHitHeight)
    {
        if (_sparkMesh == null)
        {
            _sparkMesh = new BoxMesh
            {
                Size = new Vector3(0.03f, 0.11f, 0.03f),
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    AlbedoColor = new Color(2.4f, 2.4f, 2.4f),
                },
            };
        }
        var p = new CpuParticles3D
        {
            OneShot = true,
            Amount = Mathf.Max(amount, 1),
            Lifetime = SparkTime,
            Explosiveness = 1.0f,
            ParticleFlagAlignY = true,
            Direction = Vector3.Up,
            Spread = 140.0f,
            InitialVelocityMin = 1.8f,
            InitialVelocityMax = 3.8f,
            Gravity = new Vector3(0, -7.5f, 0),
            DampingMin = 1.0f,
            DampingMax = 2.0f,
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.2f,
            Color = color,
            Mesh = _sparkMesh,
        };
        AddChild(p);
        p.GlobalPosition = at + new Vector3(0, height, 0);
        p.Emitting = true;
        var tw = p.CreateTween();
        tw.TweenInterval(SparkTime + 0.2f);
        tw.TweenCallback(Callable.From(p.QueueFree));
        return p;
    }

    /// <summary>
    /// Where a blow lands on a model: HitFraction of its rest-pose height above its
    /// feet (monsters range from 0.12 to 2.3 units tall), measured once and kept in
    /// the "hit_h" meta. DefaultHitHeight without a model.
    /// </summary>
    public static float HitHeight(Node3D? model)
    {
        if (model == null || !IsInstanceValid(model))
            return DefaultHitHeight;
        if (model.HasMeta(HitHeightMeta))
            return model.GetMeta(HitHeightMeta).AsSingle();
        var b = BoundsOf(model);
        float h = b is Aabb box ? Mathf.Max(box.Position.Y + box.Size.Y * HitFraction, 0.05f) : DefaultHitHeight;
        model.SetMeta(HitHeightMeta, h);
        return h;
    }

    /// <summary>
    /// Where a floating word starts: WordGap above the model's rest-pose top, so it
    /// clears a giant's head and doesn't float high over a newt; kept in the
    /// "word_h" meta. WordY (just over the hero) without a model.
    /// </summary>
    public static float WordHeight(Node3D? model)
    {
        if (model == null || !IsInstanceValid(model))
            return WordY;
        if (model.HasMeta(WordHeightMeta))
            return model.GetMeta(WordHeightMeta).AsSingle();
        float h = BoundsOf(model) is Aabb box ? box.Position.Y + box.Size.Y + WordGap : WordY;
        model.SetMeta(WordHeightMeta, h);
        return h;
    }

    private void OutAndBack(Node3D? body, Vector3 dir, float dist, float secs)
    {
        if (body == null || dir.LengthSquared() < 0.0001f)
            return;
        if (!body.HasMeta(RestMeta))
            body.SetMeta(RestMeta, body.Position);
        var rest = body.GetMeta(RestMeta).AsVector3();
        KillMetaTween(body, FxTweenMeta);
        body.Position = rest;
        var local = dir.Normalized() * dist;
        if (body.GetParent() is Node3D parent)
            local = parent.GlobalBasis.Inverse() * local;
        var tw = body.CreateTween();
        body.SetMeta(FxTweenMeta, tw);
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

    /// <summary>
    /// The model's meshes' bounds in the model's own space, null without meshes.
    /// A skinned mesh's AABB (Godot 4.7) already holds the rig's scale but not its
    /// rotation, so it takes the transform with the scale removed; a plain mesh
    /// takes the whole transform.
    /// </summary>
    public static Aabb? BoundsOf(Node3D model)
    {
        Aabb? all = null;
        var inv = model.GlobalTransform.AffineInverse();
        foreach (var mi in Meshes(model))
        {
            var rel = inv * mi.GlobalTransform;
            if (mi.Skin != null || !mi.Skeleton.IsEmpty)
                rel.Basis = rel.Basis.Orthonormalized();
            var box = rel * mi.GetAabb();
            all = all is Aabb a ? a.Merge(box) : box;
        }
        return all;
    }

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
