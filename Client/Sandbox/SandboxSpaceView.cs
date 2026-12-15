using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Full 3D Star-System Sandbox renderer inside a dedicated SubViewport.
/// Reuses the project's authentic Blender `.spa` spacecraft & orbital station assets (`SpaceArt`),
/// maps the LIVE 2D `SandboxTerrain` planet map onto the spinning 3D Home Planet, renders boiling
/// stars, ringed gas giants, black hole accretion disks, Dyson megastructures, asteroid belts,
/// 3D laser/orbital beams, and particle shockwaves.
/// </summary>
public sealed partial class SandboxSpaceView : SubViewportContainer
{
    public readonly record struct SpacePopView(Vector3 WorldPos, string Text, Color Col, float Alpha);

    private sealed class BodyVisual
    {
        public Node3D Root = null!;
        public MeshInstance3D MainMesh = null!;
        public MeshInstance3D? ExtraA; // Corona / Atmosphere / Accretion Disk / Ring
        public MeshInstance3D? ExtraB; // Dyson Ring / Colony Halo
        public OmniLight3D? StarLight;
        public StandardMaterial3D? Mat;
        public ShaderMaterial? ShaderMat;
        public CelestialKind Kind;
        public bool HasRings;
        public bool HasDyson;
        public uint LastOwnerCol;
        public int LastColonyLevel;
    }

    private sealed class CraftVisual
    {
        public Node3D Root = null!;
        public MeshInstance3D Hull = null!;
        public MeshInstance3D Glow = null!;
        public SpaceCraftKind Kind;
    }

    private sealed class ExplosionVfx
    {
        public MeshInstance3D Mesh = null!;
        public StandardMaterial3D Mat = null!;
        public float Life, MaxLife, MaxScale;
    }

    private struct SpaceFloatPop
    {
        public Vector3 Pos;
        public string Text;
        public Color Col;
        public float Life, MaxLife;
    }

    private SubViewport _vp = null!;
    private Node3D _root3D = null!;
    private Camera3D _cam = null!;
    private DirectionalLight3D _fillLight = null!;
    private MeshInstance3D _skyDome = null!;
    private ShaderMaterial _skyMat = null!;
    private ImmediateMesh _linesMesh = null!;
    private MeshInstance3D _linesNode = null!;
    private MultiMesh _asteroidMm = null!;
    private MultiMeshInstance3D _asteroidNode = null!;

    private readonly Dictionary<int, BodyVisual> _bodyVisuals = new();
    private readonly Dictionary<int, CraftVisual> _craftVisuals = new();
    private readonly List<ExplosionVfx> _explosions = new(24);
    private readonly List<MeshInstance3D> _beamPool = new(32);
    private readonly List<SpaceFloatPop> _pops = new(20);
    private readonly List<SpacePopView> _popViews = new(20);
    private readonly Dictionary<string, ArrayMesh?> _spaCache = new();
    private readonly List<int> _staleIds = new(32);

    private SphereMesh _sphereHi = null!;
    private SphereMesh _sphereLo = null!;
    private TorusMesh _dysonMesh = null!;
    private TorusMesh _shockRingMesh = null!;
    private CylinderMesh _beamCylMesh = null!;
    private BoxMesh _fallbackCraftMesh = null!;
    private Shader _starShader = null!;
    private Shader _coronaShader = null!;
    private Shader _blackHoleDiskShader = null!;
    private Shader _planetSurfaceShader = null!;
    private Shader _atmoShader = null!;

    private SpaceSystem? _space;
    private SandboxTerrain? _terrain;
    private float _clock;

    // Smooth 3D orbital camera parameters
    public float CamYaw { get; set; } = 0.55f;
    public float CamPitch { get; set; } = 0.62f;
    public float CamDistance { get; set; } = 124f;
    public float TargetDistance { get; set; } = 124f;
    public Vector3 CamFocus { get; set; } = Vector3.Zero;
    public Vector3 TargetFocus { get; set; } = Vector3.Zero;
    public int FollowBodyId { get; set; }
    public int SelectedBodyId { get; set; }
    public int SelectedCraftId { get; set; }
    public float ShakeIntensity { get; private set; }
    public Action<string, Color>? OnGlobalAnnouncement { get; set; }
    public IReadOnlyList<SpacePopView> ActivePops => _popViews;

    private const string SkyDomeShader = """
shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never;
uniform float clock = 0.0;

vec3 hash33(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return fract((p.xxy + p.yxx) * p.zyx);
}

vec3 star_layer(vec3 d, float scale, float density, float size_pow, float clock_t) {
    vec3 p = d * scale;
    vec3 cell = floor(p);
    vec3 f = fract(p) - 0.5;
    vec3 h = hash33(cell);
    if (h.z < density) return vec3(0.0);
    vec3 jitter = (h - 0.5) * 0.62;
    float dist = length(f - jitter);
    float pinpoint = exp(-dist * dist * size_pow);
    float tw = 0.78 + 0.22 * sin(clock_t * 2.2 + h.x * 80.0);
    vec3 tint = mix(vec3(0.68, 0.85, 1.0), vec3(1.0, 0.86, 0.65), h.y);
    tint = mix(tint, vec3(1.0, 0.70, 0.52), smoothstep(0.84, 1.0, h.x));
    float lum = smoothstep(density, 1.0, h.z);
    return tint * pinpoint * tw * (0.45 + 1.35 * lum);
}

void fragment() {
    vec3 d = normalize(VERTEX);
    // Rich dark cosmic cosmos with subtle galactic nebula ribbon
    float band = exp(-abs(d.y * 1.55 + sin(d.x * 2.2 + d.z * 1.6) * 0.24) * 3.4);
    float swirl = 0.5 + 0.5 * sin(d.x * 5.0 + d.z * 4.0) * cos(d.y * 5.0 - d.x * 3.0);
    vec3 col = vec3(0.012, 0.018, 0.038);
    col += mix(vec3(0.04, 0.08, 0.17), vec3(0.14, 0.07, 0.22), swirl) * band * 0.75;
    col += star_layer(d, 72.0, 0.968, 95.0, clock);
    col += star_layer(d + vec3(0.37, 0.19, 0.51), 155.0, 0.962, 130.0, clock * 0.7) * 0.65;
    ALBEDO = col;
}
""";

    private const string StarSurfaceCode = """
shader_type spatial;
render_mode unshaded, cull_back;
uniform float clock = 0.0;
uniform vec3 tint = vec3(1.0, 0.72, 0.24);

float n3(vec3 p) {
    return sin(p.x) * cos(p.y) * sin(p.z);
}

void fragment() {
    vec3 p = normalize(VERTEX);
    float t = clock * 0.45;
    float f1 = n3(p * 6.5 + vec3(t, -t * 0.5, t * 0.4));
    float f2 = n3(p * 15.0 - vec3(t * 0.9, t * 0.7, -t * 0.8));
    float f3 = n3(p * 30.0 + vec3(-t * 1.2, t * 1.1, t * 0.6));
    float cells = clamp(0.52 + 0.28 * f1 + 0.16 * f2 + 0.08 * f3, 0.0, 1.0);
    float ndv = clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0);
    vec3 deep = tint * vec3(0.75, 0.34, 0.08);
    vec3 mid = tint * vec3(1.0, 0.78, 0.32);
    vec3 bright = vec3(1.0, 0.96, 0.72);
    vec3 col = mix(deep, mid, smoothstep(0.15, 0.65, cells));
    col = mix(col, bright, smoothstep(0.62, 0.95, cells) * (0.45 + 0.55 * ndv));
    // Warm limb darkening like a real star!
    col *= (0.68 + 0.42 * pow(ndv, 0.45));
    ALBEDO = col;
}
""";

    private const string CoronaGlowCode = """
shader_type spatial;
render_mode unshaded, cull_back, blend_add, depth_draw_never;
uniform float clock = 0.0;
uniform vec3 tint = vec3(1.0, 0.55, 0.14);

void fragment() {
    float ndv = clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0);
    float halo = pow(ndv, 1.8) * smoothstep(0.0, 0.55, ndv);
    float rays = 0.85 + 0.15 * sin(clock * 2.4 + VERTEX.x * 5.0 + VERTEX.z * 5.0);
    ALBEDO = tint * 1.25;
    ALPHA = halo * 0.48 * rays;
}
""";

    private const string BlackHoleDiskCode = """
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;
uniform float clock = 0.0;

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    if (r < 0.28 || r > 1.0) discard;
    float ang = atan(p.y, p.x);
    float innerEdge = smoothstep(0.28, 0.36, r);
    float outerEdge = 1.0 - smoothstep(0.55, 1.0, r);
    float swirl = 0.55 + 0.45 * sin(ang * 4.0 - clock * 4.2 + r * 16.0);
    float hot = 1.0 - smoothstep(0.30, 0.72, r);
    vec3 col = mix(vec3(0.62, 0.18, 1.0), vec3(1.0, 0.52, 0.14), hot);
    col = mix(col, vec3(1.0, 0.95, 0.78), hot * hot * (0.6 + 0.4 * swirl));
    ALBEDO = col * 1.55;
    ALPHA = innerEdge * outerEdge * (0.55 + 0.45 * swirl);
}
""";

    private const string PlanetSurfaceCode = """
shader_type spatial;
render_mode cull_back;
uniform vec3 base_col = vec3(0.45, 0.55, 0.62);
uniform vec3 alt_col = vec3(0.28, 0.35, 0.42);
uniform vec3 colony_col = vec3(1.0, 0.82, 0.35);
uniform float is_gas = 0.0;
uniform float colony_glow = 0.0;
uniform float seed_val = 1.0;

void fragment() {
    vec3 p = normalize(VERTEX);
    float n;
    if (is_gas > 0.5) {
        n = 0.5 + 0.35 * sin(p.y * 14.0 + seed_val + sin(p.x * 5.0 + p.z * 5.0) * 0.6)
                + 0.15 * cos(p.y * 29.0 - seed_val * 2.0);
    } else {
        n = 0.5 + 0.28 * sin(p.x * 6.0 + seed_val) * cos(p.z * 6.0 - seed_val)
                + 0.18 * sin(p.y * 11.0 + p.x * 8.0)
                + 0.09 * cos(p.z * 19.0 - p.y * 15.0);
    }
    vec3 col = mix(alt_col, base_col, clamp(n, 0.0, 1.0));
    ALBEDO = col;
    ROUGHNESS = is_gas > 0.5 ? 0.65 : 0.78;
    METALLIC = 0.08;
    if (colony_glow > 0.01) {
        float city = smoothstep(0.68, 0.88, sin(p.x * 26.0 + seed_val) * cos(p.z * 26.0) * sin(p.y * 22.0));
        EMISSION = colony_col * city * colony_glow * 1.8;
    }
}
""";

    private const string AtmoRimCode = """
shader_type spatial;
render_mode unshaded, cull_back, blend_add, depth_draw_never;
uniform vec3 tint = vec3(0.35, 0.78, 1.0);
uniform float strength = 0.58;

void fragment() {
    float fres = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 2.8);
    ALBEDO = tint * 1.25;
    ALPHA = fres * strength;
}
""";

    public override void _Ready()
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;

        _vp = new SubViewport
        {
            Name = "SpaceViewport",
            OwnWorld3D = true,
            TransparentBg = false,
            Msaa3D = Viewport.Msaa.Msaa2X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        AddChild(_vp);

        _root3D = new Node3D { Name = "SpaceRoot" };
        _vp.AddChild(_root3D);

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("050814"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("2e3f66"),
            AmbientLightEnergy = 0.42f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        _root3D.AddChild(new WorldEnvironment { Environment = env });

        _fillLight = new DirectionalLight3D
        {
            LightColor = new Color("a8c8ff"),
            LightEnergy = 0.35f,
            RotationDegrees = new Vector3(-38, 42, 0)
        };
        _root3D.AddChild(_fillLight);

        _cam = new Camera3D
        {
            Current = true,
            Fov = 48f,
            Near = 0.25f,
            Far = 1400f
        };
        _root3D.AddChild(_cam);

        // Shared procedural geometries & shaders
        _sphereHi = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 40, Rings = 20 };
        _sphereLo = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 20, Rings = 12 };
        _dysonMesh = new TorusMesh { InnerRadius = 1.42f, OuterRadius = 1.56f, Rings = 48, RingSegments = 10 };
        _shockRingMesh = new TorusMesh { InnerRadius = 0.82f, OuterRadius = 1.0f, Rings = 32, RingSegments = 8 };
        _beamCylMesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 1 };
        _fallbackCraftMesh = new BoxMesh { Size = new Vector3(0.7f, 0.35f, 1.3f) };

        _starShader = new Shader { Code = StarSurfaceCode };
        _coronaShader = new Shader { Code = CoronaGlowCode };
        _blackHoleDiskShader = new Shader { Code = BlackHoleDiskCode };
        _planetSurfaceShader = new Shader { Code = PlanetSurfaceCode };
        _atmoShader = new Shader { Code = AtmoRimCode };

        // Procedural Milky Way Sky Dome following camera
        _skyMat = new ShaderMaterial { Shader = new Shader { Code = SkyDomeShader } };
        _skyDome = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 550f, Height = 1100f, RadialSegments = 32, Rings = 16 },
            MaterialOverride = _skyMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _root3D.AddChild(_skyDome);

        // Dynamic 3D line batch (orbit guide rings, laser beams, orbital strike pillars)
        _linesMesh = new ImmediateMesh();
        _linesNode = new MeshInstance3D
        {
            Mesh = _linesMesh,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                NoDepthTest = false
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _root3D.AddChild(_linesNode);

        // Instanced MultiMesh for up to 120 3D space asteroids
        _asteroidMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new SphereMesh { Radius = 1f, Height = 1.65f, RadialSegments = 8, Rings = 5 },
            InstanceCount = SpaceSystem.AsteroidCap
        };
        _asteroidNode = new MultiMeshInstance3D
        {
            Multimesh = _asteroidMm,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Roughness = 0.85f,
                Metallic = 0.15f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _root3D.AddChild(_asteroidNode);

        VisibilityChanged += () =>
        {
            if (_vp != null)
                _vp.RenderTargetUpdateMode = Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        };
    }

    public void Bind(SpaceSystem space, SandboxTerrain terrain)
    {
        _space = space;
        _terrain = terrain;
        ClearVisuals();
        ResetCamera();
    }

    public void ResetCamera()
    {
        FollowBodyId = 0;
        CamYaw = 0.58f;
        CamPitch = 0.62f;
        CamFocus = TargetFocus = Vector3.Zero;
        CamDistance = TargetDistance = 128f;
    }

    public void FocusBody(int bodyId, float dist = 28f)
    {
        if (_space?.GetBody(bodyId) is not { Alive: true } b) return;
        FollowBodyId = bodyId;
        TargetFocus = new Vector3(b.X, b.Y, b.Z);
        TargetDistance = Math.Clamp(dist, 12f, 220f);
    }

    public void AddShake(float amount) => ShakeIntensity = Math.Min(12f, ShakeIntensity + amount);

    public bool TryWorldToScreen(Vector3 worldPos, out Vector2 screenPos)
    {
        screenPos = Vector2.Zero;
        if (_cam == null || _cam.IsPositionBehind(worldPos)) return false;
        screenPos = _cam.UnprojectPosition(worldPos);
        return true;
    }

    public bool TryScreenToPlane(Vector2 screenPos, out Vector3 planePos)
    {
        planePos = Vector3.Zero;
        if (_cam == null) return false;
        var origin = _cam.ProjectRayOrigin(screenPos);
        var dir = _cam.ProjectRayNormal(screenPos);
        if (MathF.Abs(dir.Y) < 0.001f) return false;
        float t = -origin.Y / dir.Y;
        if (t < 0.5f || t > 900f) return false;
        planePos = origin + dir * t;
        planePos.Y = 0f;
        return true;
    }

    public CelestialBody? RayPickBody(Vector2 screenPos)
    {
        if (_space == null || _cam == null) return null;
        var origin = _cam.ProjectRayOrigin(screenPos);
        var dir = _cam.ProjectRayNormal(screenPos);
        CelestialBody? best = null;
        float bestDist = float.MaxValue;
        foreach (var b in _space.Bodies)
        {
            if (!b.Alive) continue;
            var center = new Vector3(b.X, b.Y, b.Z);
            var oc = center - origin;
            float proj = oc.Dot(dir);
            if (proj < 0f) continue;
            float perpSq = oc.LengthSquared() - proj * proj;
            float pickR = Math.Max(b.Radius * 1.45f, 3.6f);
            if (perpSq <= pickR * pickR && proj < bestDist)
            {
                bestDist = proj;
                best = b;
            }
        }
        return best;
    }

    public SpaceCraft? RayPickCraft(Vector2 screenPos)
    {
        if (_space == null || _cam == null) return null;
        var origin = _cam.ProjectRayOrigin(screenPos);
        var dir = _cam.ProjectRayNormal(screenPos);
        SpaceCraft? best = null;
        float bestDist = float.MaxValue;
        foreach (var c in _space.Crafts)
        {
            if (!c.Alive) continue;
            var center = new Vector3(c.X, c.Y, c.Z);
            var oc = center - origin;
            float proj = oc.Dot(dir);
            if (proj < 0f) continue;
            float perpSq = oc.LengthSquared() - proj * proj;
            if (perpSq <= 3.8f * 3.8f && proj < bestDist)
            {
                bestDist = proj;
                best = c;
            }
        }
        return best;
    }

    public void ConsumeEvents(List<SpaceEvent> events, SandboxAudio audio)
    {
        foreach (var ev in events)
        {
            var pos = new Vector3(ev.X, ev.Y, ev.Z);
            var col = SandboxWorldView.FromRgba(ev.ColorRgba);
            switch (ev.Kind)
            {
                case SpaceEventKind.BodySpawned:
                    SpawnExplosion(pos, col, Math.Max(4f, ev.Magnitude * 2.2f), 0.65f);
                    audio.Play(SandboxSfx.WarpLaunch, 0.08f, 0.16);
                    break;
                case SpaceEventKind.PlanetImpact:
                    SpawnExplosion(pos, new Color("ff7c29"), Math.Max(6f, ev.Magnitude * 3.0f), 0.9f);
                    AddShake(5.5f);
                    audio.Play(SandboxSfx.SpaceImpact, 0.08f, 0.16);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(pos + Vector3.Up * 3.2f, ev.Label, new Color("ffb55c"), 2.4f);
                    break;
                case SpaceEventKind.BodyDevoured:
                    SpawnExplosion(pos, new Color("c266ff"), 14f, 1.15f);
                    AddShake(7f);
                    audio.Play(SandboxSfx.SupernovaBoom, 0.08f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(pos + Vector3.Up * 4f, ev.Label, new Color("e09eff"), 3.0f);
                        OnGlobalAnnouncement?.Invoke("🕳 " + ev.Label, new Color("cf78ff"));
                    }
                    break;
                case SpaceEventKind.SupernovaBlast:
                    SpawnExplosion(pos, new Color("7ceeff"), 42f, 1.8f);
                    SpawnExplosion(pos, new Color("ff9e38"), 28f, 1.3f);
                    AddShake(11f);
                    audio.Play(SandboxSfx.SupernovaBoom, 0.04f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("💥 " + ev.Label, new Color("66ecff"));
                    break;
                case SpaceEventKind.SolarFlareBurst:
                    SpawnExplosion(pos, new Color("ffae33"), 24f, 1.1f);
                    AddShake(5f);
                    audio.Play(SandboxSfx.OrbitalLaser, 0.06f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("☀ " + ev.Label, new Color("ffba42"));
                    break;
                case SpaceEventKind.OrbitalBeamFired:
                    SpawnExplosion(pos, new Color("5ceeff"), 8.5f, 0.7f);
                    AddShake(4.5f);
                    audio.Play(SandboxSfx.OrbitalLaser, 0.08f, 0.14);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(pos + Vector3.Up * 3.5f, ev.Label, new Color("8cf4ff"), 2.6f);
                        OnGlobalAnnouncement?.Invoke("⚡ " + ev.Label, new Color("5ceeff"));
                    }
                    break;
                case SpaceEventKind.RocketLaunched:
                    SpawnExplosion(pos, new Color("ffe885"), 4.2f, 0.55f);
                    audio.Play(SandboxSfx.WarpLaunch, 0.10f, 0.22);
                    break;
                case SpaceEventKind.StationBuilt:
                    SpawnExplosion(pos, col, 6.5f, 0.75f);
                    audio.Play(SandboxSfx.DysonChime, 0.08f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(pos + Vector3.Up * 3f, ev.Label, col.Lightened(0.25f), 2.5f);
                    break;
                case SpaceEventKind.PlanetColonized:
                    SpawnExplosion(pos, col, 9.5f, 1.0f);
                    audio.Play(SandboxSfx.AscensionFanfare, 0.06f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(pos + Vector3.Up * 4f, "🚩 " + ev.Label, col.Lightened(0.25f), 3.0f);
                        OnGlobalAnnouncement?.Invoke("🚀 " + ev.Label, col);
                    }
                    break;
                case SpaceEventKind.SpaceBattle:
                    SpawnExplosion(pos, new Color("ff6e42"), 3.6f, 0.4f);
                    audio.Play(SandboxSfx.OrbitalLaser, 0.16f, 0.24);
                    break;
                case SpaceEventKind.CraftDestroyed:
                    SpawnExplosion(pos, new Color("ff9338"), 5.5f, 0.65f);
                    audio.Play(SandboxSfx.SpaceImpact, 0.12f, 0.2);
                    break;
                case SpaceEventKind.DysonCompleted:
                    SpawnExplosion(pos, new Color("ffe15c"), 26f, 1.3f);
                    audio.Play(SandboxSfx.DysonChime, 0.04f, 0.3);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("✦ " + ev.Label, new Color("ffe15c"));
                    break;
                case SpaceEventKind.SupplyDropped:
                    SpawnExplosion(pos, new Color("7eff96"), 9f, 0.85f);
                    audio.Play(SandboxSfx.Bless, 0.06f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("✨ " + ev.Label, new Color("86f7a8"));
                    break;
                case SpaceEventKind.ClimateShift:
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("🌡 " + ev.Label, col);
                    break;
            }
        }
    }

    public void Sync(float dt)
    {
        if (_space == null) return;
        _clock += dt;
        ShakeIntensity = Math.Max(0f, ShakeIntensity - dt * 18f);
        _skyMat.SetShaderParameter("clock", _clock);

        if (FollowBodyId > 0 && _space.GetBody(FollowBodyId) is { Alive: true } fb)
            TargetFocus = new Vector3(fb.X, fb.Y, fb.Z);

        CamFocus = CamFocus.Lerp(TargetFocus, Math.Min(1f, dt * 8f));
        CamDistance = Mathf.Lerp(CamDistance, TargetDistance, Math.Min(1f, dt * 10f));
        CamPitch = Math.Clamp(CamPitch, 0.16f, 1.44f);

        float cosP = MathF.Cos(CamPitch);
        var offset = new Vector3(
            MathF.Sin(CamYaw) * cosP * CamDistance,
            MathF.Sin(CamPitch) * CamDistance,
            MathF.Cos(CamYaw) * cosP * CamDistance);
        Vector3 shake = ShakeIntensity > 0.05f
            ? new Vector3((float)(GD.Randf() * 2 - 1), (float)(GD.Randf() * 2 - 1), (float)(GD.Randf() * 2 - 1)) * ShakeIntensity * 0.22f
            : Vector3.Zero;

        _cam.GlobalPosition = CamFocus + offset + shake;
        _cam.LookAt(CamFocus, Vector3.Up);
        _skyDome.GlobalPosition = _cam.GlobalPosition;

        SyncBodies();
        SyncAsteroids();
        SyncCrafts();
        SyncLinesAndBeams();
        TickExplosionsAndPops(dt);
    }

    private void SyncBodies()
    {
        var seen = new HashSet<int>();
        foreach (var b in _space!.Bodies)
        {
            if (!b.Alive) continue;
            seen.Add(b.Id);
            if (!_bodyVisuals.TryGetValue(b.Id, out var vis) || vis.Kind != b.Kind)
            {
                if (vis != null) vis.Root.QueueFree();
                vis = CreateBodyVisual(b);
                _bodyVisuals[b.Id] = vis;
            }

            vis.Root.Position = new Vector3(b.X, b.Y, b.Z);
            vis.MainMesh.Scale = Vector3.One * b.Radius;
            vis.MainMesh.Rotation = new Vector3(0f, b.SpinAngle, b.Kind == CelestialKind.GasGiant ? 0.22f : 0.08f);

            if (vis.ShaderMat != null && b.Kind is CelestialKind.Star or CelestialKind.NebulaRemnant)
                vis.ShaderMat.SetShaderParameter("clock", _clock);
            if (vis.ExtraA?.MaterialOverride is ShaderMaterial exMat)
                exMat.SetShaderParameter("clock", _clock);

            if (b.Kind == CelestialKind.HomePlanet && vis.Mat != null && _terrain?.TerrainTexture != null)
            {
                if (!ReferenceEquals(vis.Mat.AlbedoTexture, _terrain.TerrainTexture))
                    vis.Mat.AlbedoTexture = _terrain.TerrainTexture;
            }

            // Dynamic planetary ring scale
            if (b.HasRings && vis.ExtraA != null && b.Kind == CelestialKind.GasGiant)
            {
                vis.ExtraA.Scale = new Vector3(b.Radius, 1f, b.Radius);
                vis.ExtraA.Rotation = new Vector3(0.28f, b.SpinAngle * 0.2f, 0.16f);
            }
            else if (b.Kind == CelestialKind.Star && vis.ExtraA != null)
            {
                vis.ExtraA.Scale = Vector3.One * (b.Radius * 1.48f);
            }
            else if (b.Kind == CelestialKind.BlackHole && vis.ExtraA != null)
            {
                vis.ExtraA.Scale = new Vector3(b.Radius * 3.8f, 1f, b.Radius * 3.8f);
                vis.ExtraA.Rotation = new Vector3(0.36f, _clock * 0.55f, -0.22f);
                if (vis.ExtraB != null)
                {
                    vis.ExtraB.Scale = Vector3.One * (b.Radius * 1.12f);
                    if (_cam.GlobalPosition.DistanceSquaredTo(vis.Root.GlobalPosition) > 0.1f)
                    {
                        vis.ExtraB.LookAt(_cam.GlobalPosition, Vector3.Up);
                        vis.ExtraB.RotateObjectLocal(Vector3.Right, MathF.PI * 0.5f);
                    }
                }
            }
            else if (b.Kind == CelestialKind.HomePlanet && vis.ExtraA != null)
            {
                vis.ExtraA.Scale = Vector3.One * (b.Radius * 1.14f);
            }

            // Dyson Ring megastructure toggle (twin gleaming gold-cyan interlocking rings!)
            if (b.HasDysonRing && !vis.HasDyson)
            {
                vis.HasDyson = true;
                var dysonMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color("ffd154"),
                    Metallic = 0.88f,
                    Roughness = 0.22f,
                    EmissionEnabled = true,
                    Emission = new Color("4ad6ff"),
                    EmissionEnergyMultiplier = 0.85f
                };
                vis.ExtraB = new MeshInstance3D
                {
                    Mesh = _dysonMesh,
                    MaterialOverride = dysonMat,
                    Scale = Vector3.One * b.Radius,
                    Rotation = new Vector3(0.35f, 0f, 0.2f)
                };
                var secondRing = new MeshInstance3D
                {
                    Mesh = _dysonMesh,
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = new Color("ffe178"),
                        Metallic = 0.9f,
                        Roughness = 0.2f,
                        EmissionEnabled = true,
                        Emission = new Color("ffae33"),
                        EmissionEnergyMultiplier = 0.7f
                    },
                    Scale = Vector3.One * 1.12f,
                    Rotation = new Vector3(-0.72f, 0.4f, 0.55f)
                };
                vis.ExtraB.AddChild(secondRing);
                vis.Root.AddChild(vis.ExtraB);
            }
            if (vis.HasDyson && vis.ExtraB != null)
            {
                vis.ExtraB.Scale = Vector3.One * b.Radius;
                vis.ExtraB.Rotation = new Vector3(0.35f, _clock * 0.45f, 0.2f);
            }

            // Colony visual upgrade on non-home planets
            if (b.Kind is CelestialKind.RockyPlanet or CelestialKind.IceWorld or CelestialKind.Moon)
            {
                if (vis.ShaderMat != null && (vis.LastColonyLevel != b.ColonyLevel || vis.LastOwnerCol != b.OwnerColorRgba))
                {
                    vis.LastColonyLevel = b.ColonyLevel;
                    vis.LastOwnerCol = b.OwnerColorRgba;
                    var oc = SandboxWorldView.FromRgba(b.OwnerColorRgba);
                    vis.ShaderMat.SetShaderParameter("colony_col", new Vector3(oc.R, oc.G, oc.B));
                    vis.ShaderMat.SetShaderParameter("colony_glow", Math.Clamp(b.ColonyLevel * 0.35f, 0f, 1.5f));
                }
                if (b.ColonyLevel > 0 && vis.ExtraB == null)
                {
                    var halo = new TorusMesh { InnerRadius = 1.24f, OuterRadius = 1.32f, Rings = 32, RingSegments = 6 };
                    vis.ExtraB = new MeshInstance3D
                    {
                        Mesh = halo,
                        MaterialOverride = new StandardMaterial3D
                        {
                            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                            AlbedoColor = SandboxWorldView.FromRgba(b.OwnerColorRgba),
                            EmissionEnabled = true,
                            Emission = SandboxWorldView.FromRgba(b.OwnerColorRgba)
                        }
                    };
                    vis.Root.AddChild(vis.ExtraB);
                }
                if (vis.ExtraB != null)
                {
                    vis.ExtraB.Visible = b.ColonyLevel > 0;
                    vis.ExtraB.Scale = Vector3.One * b.Radius;
                    vis.ExtraB.Rotation = new Vector3(0.22f, _clock * 0.7f, 0f);
                    if (vis.ExtraB.MaterialOverride is StandardMaterial3D hm)
                    {
                        var oc = SandboxWorldView.FromRgba(b.OwnerColorRgba);
                        hm.AlbedoColor = oc;
                        hm.Emission = oc;
                    }
                }
            }
        }

        _staleIds.Clear();
        foreach (int id in _bodyVisuals.Keys)
            if (!seen.Contains(id)) _staleIds.Add(id);
        foreach (int id in _staleIds)
        {
            _bodyVisuals[id].Root.QueueFree();
            _bodyVisuals.Remove(id);
        }
    }

    private BodyVisual CreateBodyVisual(CelestialBody b)
    {
        var root = new Node3D { Name = $"Body_{b.Id}" };
        _root3D.AddChild(root);

        var col = SandboxWorldView.FromRgba(b.ColorRgba);
        var sec = SandboxWorldView.FromRgba(b.SecondaryColorRgba);
        var vis = new BodyVisual { Root = root, Kind = b.Kind, HasRings = b.HasRings };

        var meshNode = new MeshInstance3D { Mesh = _sphereHi, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(meshNode);
        vis.MainMesh = meshNode;

        switch (b.Kind)
        {
            case CelestialKind.Star:
            {
                var sm = new ShaderMaterial { Shader = _starShader };
                sm.SetShaderParameter("tint", new Vector3(col.R, col.G, col.B));
                meshNode.MaterialOverride = sm;
                vis.ShaderMat = sm;

                var cm = new ShaderMaterial { Shader = _coronaShader };
                cm.SetShaderParameter("tint", new Vector3(sec.R, sec.G, sec.B));
                vis.ExtraA = new MeshInstance3D { Mesh = _sphereHi, MaterialOverride = cm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ExtraA);

                vis.StarLight = new OmniLight3D
                {
                    LightColor = col.Lerp(Colors.White, 0.35f),
                    LightEnergy = 4.6f,
                    OmniRange = 280f,
                    OmniAttenuation = 0.65f
                };
                root.AddChild(vis.StarLight);
                break;
            }
            case CelestialKind.HomePlanet:
            {
                // LIVE 2D SandboxTerrain planet texture mapped straight onto the 3D spinning globe!
                var mat = new StandardMaterial3D
                {
                    AlbedoTexture = _terrain?.TerrainTexture,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    Roughness = 0.72f,
                    Metallic = 0.05f,
                    EmissionEnabled = true,
                    Emission = new Color("162638"),
                    EmissionEnergyMultiplier = 0.25f
                };
                meshNode.MaterialOverride = mat;
                vis.Mat = mat;

                var atmo = new ShaderMaterial { Shader = _atmoShader };
                atmo.SetShaderParameter("tint", new Vector3(0.32f, 0.78f, 1.0f));
                atmo.SetShaderParameter("strength", 0.68f);
                vis.ExtraA = new MeshInstance3D { Mesh = _sphereHi, MaterialOverride = atmo, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ExtraA);
                break;
            }
            case CelestialKind.BlackHole:
            {
                meshNode.MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = Colors.Black
                };
                var diskMat = new ShaderMaterial { Shader = _blackHoleDiskShader };
                var diskMesh = new PlaneMesh { Size = new Vector2(2f, 2f) };
                vis.ExtraA = new MeshInstance3D { Mesh = diskMesh, MaterialOverride = diskMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ExtraA);
                // Bright fiery photon-ring halo framing the black event horizon!
                var photonMat = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = new Color("ffae42"),
                    EmissionEnabled = true,
                    Emission = new Color("ff7c29") * 1.8f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add
                };
                vis.ExtraB = new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.96f, OuterRadius = 1.14f, Rings = 36, RingSegments = 8 },
                    MaterialOverride = photonMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                vis.ExtraB.RotationDegrees = new Vector3(90, 0, 0);
                root.AddChild(vis.ExtraB);
                break;
            }
            case CelestialKind.NebulaRemnant:
            {
                var sm = new ShaderMaterial { Shader = _coronaShader };
                sm.SetShaderParameter("tint", new Vector3(0.45f, 0.92f, 1.0f));
                meshNode.MaterialOverride = sm;
                vis.ShaderMat = sm;
                break;
            }
            default:
            {
                var sm = new ShaderMaterial { Shader = _planetSurfaceShader };
                sm.SetShaderParameter("base_col", new Vector3(col.R, col.G, col.B));
                sm.SetShaderParameter("alt_col", new Vector3(sec.R, sec.G, sec.B));
                sm.SetShaderParameter("is_gas", b.Kind == CelestialKind.GasGiant ? 1.0f : 0.0f);
                sm.SetShaderParameter("seed_val", b.Id * 3.17f);
                meshNode.MaterialOverride = sm;
                vis.ShaderMat = sm;

                if (b.HasRings)
                {
                    var ringMat = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        AlbedoColor = new Color(sec.R, sec.G, sec.B, 0.48f),
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        CullMode = BaseMaterial3D.CullModeEnum.Disabled
                    };
                    var ringTorus = new TorusMesh { InnerRadius = 1.38f, OuterRadius = 2.15f, Rings = 48, RingSegments = 4 };
                    vis.ExtraA = new MeshInstance3D
                    {
                        Mesh = ringTorus,
                        MaterialOverride = ringMat,
                        Scale = new Vector3(1f, 0.05f, 1f),
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                    };
                    root.AddChild(vis.ExtraA);
                }
                break;
            }
        }
        return vis;
    }

    private void SyncAsteroids()
    {
        int n = Math.Min(_space!.Asteroids.Count, SpaceSystem.AsteroidCap);
        for (int i = 0; i < SpaceSystem.AsteroidCap; i++)
        {
            if (i < n && _space.Asteroids[i].Alive)
            {
                var a = _space.Asteroids[i];
                var basis = new Basis(Vector3.Up, _clock * 0.9f + a.Id) * new Basis(Vector3.Right, a.Id * 0.7f);
                float r = Math.Max(0.24f, a.Radius);
                _asteroidMm.SetInstanceTransform(i, new Transform3D(basis.Scaled(new Vector3(r, r * 0.8f, r * 1.15f)), new Vector3(a.X, a.Y, a.Z)));
                _asteroidMm.SetInstanceColor(i, a.Rogue ? new Color("ff7c24") : new Color("9aa3b2"));
            }
            else
            {
                _asteroidMm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.Zero), new Vector3(0, -9999, 0)));
            }
        }
    }

    private ArrayMesh? LoadSpaMesh(string key)
    {
        if (_spaCache.TryGetValue(key, out var cached)) return cached;
        ArrayMesh? loaded = null;
        try { loaded = SpaceArt.Get(key, 1); }
        catch { loaded = null; }
        _spaCache[key] = loaded;
        return loaded;
    }

    private void SyncCrafts()
    {
        var seen = new HashSet<int>();
        foreach (var c in _space!.Crafts)
        {
            if (!c.Alive) continue;
            seen.Add(c.Id);
            if (!_craftVisuals.TryGetValue(c.Id, out var vis) || vis.Kind != c.Kind)
            {
                if (vis != null) vis.Root.QueueFree();
                vis = CreateCraftVisual(c);
                _craftVisuals[c.Id] = vis;
            }

            vis.Root.Position = new Vector3(c.X, c.Y, c.Z);
            if (c.Kind == SpaceCraftKind.Station)
                vis.Root.Rotation = new Vector3(0.18f, _clock * 0.55f + c.Id, 0f);
            else
                vis.Root.Rotation = new Vector3(0f, c.Yaw, 0f);
        }

        _staleIds.Clear();
        foreach (int id in _craftVisuals.Keys)
            if (!seen.Contains(id)) _staleIds.Add(id);
        foreach (int id in _staleIds)
        {
            _craftVisuals[id].Root.QueueFree();
            _craftVisuals.Remove(id);
        }
    }

    private CraftVisual CreateCraftVisual(SpaceCraft c)
    {
        var root = new Node3D { Name = $"Craft_{c.Id}" };
        _root3D.AddChild(root);

        // Reuse authentic Blender `.spa` 3D meshes already bundled in the project!
        string spaKey = c.Kind switch
        {
            SpaceCraftKind.Station => (c.Id & 1) == 0 ? "DWheel_1" : "DYard",
            SpaceCraftKind.Warship => $"FCarrier_{c.Id % 3}",
            SpaceCraftKind.ColonyArk => "FLiner_0",
            _ => "FShuttle_0"
        };
        Mesh mesh = (Mesh?)LoadSpaMesh(spaKey) ?? _fallbackCraftMesh;
        var aabb = mesh.GetAabb();
        float maxDim = Math.Max(0.01f, Math.Max(aabb.Size.X, Math.Max(aabb.Size.Y, aabb.Size.Z)));
        float targetSize = c.Kind switch
        {
            SpaceCraftKind.Station => 2.8f,
            SpaceCraftKind.Warship => 2.5f,
            SpaceCraftKind.ColonyArk => 2.3f,
            _ => 1.55f
        };
        float scale = targetSize / maxDim;

        var col = SandboxWorldView.FromRgba(c.ColorRgba);
        var pathGlow = SandboxWorldView.PathGlow(c.Path);
        var hull = new MeshInstance3D
        {
            Mesh = mesh,
            Scale = Vector3.One * scale,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                AlbedoColor = Colors.White.Lerp(col, 0.25f),
                Metallic = 0.48f,
                Roughness = 0.34f,
                EmissionEnabled = true,
                Emission = col * 0.22f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(hull);

        var glow = new MeshInstance3D
        {
            Mesh = _sphereLo,
            Scale = Vector3.One * (c.Kind == SpaceCraftKind.Station ? 0.55f : 0.42f),
            Position = c.Kind == SpaceCraftKind.Station ? new Vector3(0, 0.9f, 0) : new Vector3(0, 0, -targetSize * 0.45f),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = pathGlow,
                EmissionEnabled = true,
                Emission = pathGlow * 1.6f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(glow);

        return new CraftVisual { Root = root, Hull = hull, Glow = glow, Kind = c.Kind };
    }

    private void SyncLinesAndBeams()
    {
        _linesMesh.ClearSurfaces();
        bool started = false;
        void EnsureSurface()
        {
            if (!started)
            {
                _linesMesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
                started = true;
            }
        }

        // Faint orbital reference circles around main star / origin for every orbiting planet
        Vector3 starPos = Vector3.Zero;
        foreach (var b in _space!.Bodies)
        {
            if (b.Alive && b.Kind is CelestialKind.Star or CelestialKind.BlackHole)
            {
                starPos = new Vector3(b.X, b.Y, b.Z);
                break;
            }
        }

        foreach (var b in _space.Bodies)
        {
            if (!b.Alive || b.Kind is CelestialKind.Star or CelestialKind.BlackHole or CelestialKind.Moon) continue;
            float r = MathF.Sqrt((b.X - starPos.X) * (b.X - starPos.X) + (b.Z - starPos.Z) * (b.Z - starPos.Z));
            if (r < 4f || r > 200f) continue;
            EnsureSurface();
            Color lineCol = b.Kind == CelestialKind.HomePlanet
                ? new Color(0.42f, 0.88f, 1.0f, 0.38f)
                : b.ColonyLevel > 0
                    ? SandboxWorldView.FromRgba(b.OwnerColorRgba) * new Color(1, 1, 1, 0.34f)
                    : new Color(0.55f, 0.68f, 0.85f, 0.16f);
            const int segs = 48;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * MathF.Tau / segs;
                float a1 = (i + 1) * MathF.Tau / segs;
                _linesMesh.SurfaceSetColor(lineCol);
                _linesMesh.SurfaceAddVertex(new Vector3(starPos.X + MathF.Cos(a0) * r, 0f, starPos.Z + MathF.Sin(a0) * r));
                _linesMesh.SurfaceSetColor(lineCol);
                _linesMesh.SurfaceAddVertex(new Vector3(starPos.X + MathF.Cos(a1) * r, 0f, starPos.Z + MathF.Sin(a1) * r));
            }
        }

        if (started) _linesMesh.SurfaceEnd();

        // Render active SpaceBeams as blazing volumetric 3D Cylinder laser pillars!
        int bi = 0;
        foreach (var bm in _space.Beams)
        {
            if (bm.Life <= 0f || bi >= 32) continue;
            var p0 = new Vector3(bm.FromX, bm.FromY, bm.FromZ);
            var p1 = new Vector3(bm.ToX, bm.ToY, bm.ToZ);
            var diff = p1 - p0;
            float len = diff.Length();
            if (len < 0.05f) continue;

            while (_beamPool.Count <= bi)
            {
                var inst = new MeshInstance3D
                {
                    Mesh = _beamCylMesh,
                    MaterialOverride = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        BlendMode = BaseMaterial3D.BlendModeEnum.Add
                    },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                _root3D.AddChild(inst);
                _beamPool.Add(inst);
            }

            var node = _beamPool[bi++];
            node.Visible = true;
            var dir = diff / len;
            var up = MathF.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up;
            var xAxis = up.Cross(dir).Normalized();
            var zAxis = dir.Cross(xAxis).Normalized();
            float rad = bm.IsOrbitalStrike ? 0.85f : Math.Clamp(bm.Width * 0.45f, 0.18f, 0.55f);
            node.GlobalTransform = new Transform3D(new Basis(xAxis * rad, dir * len, zAxis * rad), (p0 + p1) * 0.5f);

            float alpha = Math.Clamp(bm.Life / Math.Max(0.05f, bm.MaxLife), 0f, 1f);
            var col = SandboxWorldView.FromRgba(bm.ColorRgba);
            if (node.MaterialOverride is StandardMaterial3D bmat)
                bmat.AlbedoColor = new Color(col.R, col.G, col.B, alpha * (bm.IsOrbitalStrike ? 0.92f : 0.78f));
        }
        for (int i = bi; i < _beamPool.Count; i++)
            _beamPool[i].Visible = false;
    }

    private void SpawnExplosion(Vector3 pos, Color col, float maxScale, float duration)
    {
        if (_explosions.Count > 24)
        {
            _explosions[0].Mesh.QueueFree();
            _explosions.RemoveAt(0);
        }
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = col,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            NoDepthTest = false
        };
        var m = new MeshInstance3D
        {
            Mesh = _shockRingMesh,
            Position = pos,
            Scale = Vector3.One * 0.4f,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _root3D.AddChild(m);
        _explosions.Add(new ExplosionVfx { Mesh = m, Mat = mat, Life = duration, MaxLife = duration, MaxScale = maxScale });
    }

    private void AddPop(Vector3 pos, string text, Color col, float life)
    {
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            if (_pops[i].Pos.DistanceTo(pos) < 12f)
            {
                if (_pops[i].Text == text)
                {
                    var p = _pops[i];
                    p.Life = life;
                    _pops[i] = p;
                    return;
                }
                pos.Y = Math.Max(pos.Y, _pops[i].Pos.Y + 3.6f);
            }
        }
        if (_pops.Count > 10) _pops.RemoveAt(0);
        _pops.Add(new SpaceFloatPop { Pos = pos, Text = text, Col = col, Life = life, MaxLife = life });
    }

    private void TickExplosionsAndPops(float dt)
    {
        for (int i = _explosions.Count - 1; i >= 0; i--)
        {
            var e = _explosions[i];
            e.Life -= dt;
            if (e.Life <= 0f)
            {
                e.Mesh.QueueFree();
                _explosions.RemoveAt(i);
                continue;
            }
            float p = 1f - e.Life / e.MaxLife;
            e.Mesh.Scale = Vector3.One * (0.4f + p * e.MaxScale);
            var c = e.Mat.AlbedoColor;
            c.A = (1f - p) * 0.72f;
            e.Mat.AlbedoColor = c;
        }

        _popViews.Clear();
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            var p = _pops[i];
            p.Life -= dt;
            if (p.Life <= 0f) { _pops.RemoveAt(i); continue; }
            p.Pos.Y += dt * 1.8f;
            _pops[i] = p;
            _popViews.Add(new SpacePopView(p.Pos, p.Text, p.Col, Math.Clamp(p.Life / 0.6f, 0f, 1f)));
        }
    }

    private void ClearVisuals()
    {
        foreach (var v in _bodyVisuals.Values) v.Root.QueueFree();
        _bodyVisuals.Clear();
        foreach (var v in _craftVisuals.Values) v.Root.QueueFree();
        _craftVisuals.Clear();
        foreach (var e in _explosions) e.Mesh.QueueFree();
        _explosions.Clear();
        _pops.Clear();
        _popViews.Clear();
    }
}
