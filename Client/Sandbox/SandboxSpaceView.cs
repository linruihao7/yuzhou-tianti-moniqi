using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Combined A+B High-Craft 3D Star-System Sandbox Renderer:
/// - Astronomical Multi-Shell Optical Celestials (VistaSpace/HelioGallery convection Star + volumetric Corona,
///   Optical Gravitational-Lensing Black Hole, 3-Shell Cloud/Atmosphere Live-2D Home Planet,
///   Silky Cassini-Gap Ringed Gas Giants with planet shadow, Europa Cryo-Rift Ice Worlds, Night-Lit Rocky Colonies)
/// - Restored `SpaceFinish` 4096^2 Cavity AO + Triplanar Plating PBR Shader on Multi-Part Composite Assemblies
///   (`SandboxCraftRig`) across all 6 Ascension Paths with Hysteretic 3-Tier LOD
/// - Authentic 5-Stage `HelioGallery` MultiMesh Dyson Megastructure (`SandboxDysonRig`)
/// </summary>
public sealed partial class SandboxSpaceView : SubViewportContainer
{
    public readonly record struct SpacePopView(Vector3 WorldPos, string Text, Color Col, float Alpha);

    private sealed class BodyVisual
    {
        public Node3D Root = null!;
        public MeshInstance3D MainMesh = null!;
        public MeshInstance3D? ShellA; // Corona / Clouds / Ring / BlackHole Lens Billboard
        public MeshInstance3D? ShellB; // Rayleigh Atmosphere Rim
        public MeshInstance3D? ColonyRing;
        public SandboxDysonRig? DysonRig;
        public OmniLight3D? StarLight;
        public ShaderMaterial? MainShader;
        public ShaderMaterial? ShellAShader;
        public ShaderMaterial? ShellBShader;
        public CelestialKind Kind;
        public bool HasRings;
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
    private Node3D _stageRoot = null!; // Optional isolated gallery stage for 1080p review renders
    private Camera3D _cam = null!;
    private MeshInstance3D _skyDome = null!;
    private ShaderMaterial _skyMat = null!;
    private ImmediateMesh _linesMesh = null!;
    private MeshInstance3D _linesNode = null!;
    private MultiMesh _asteroidMm = null!;
    private MultiMeshInstance3D _asteroidNode = null!;

    private readonly Dictionary<int, BodyVisual> _bodyVisuals = new();
    private readonly Dictionary<int, SandboxCraftRig> _craftRigs = new();
    private readonly List<ExplosionVfx> _explosions = new(24);
    private readonly List<MeshInstance3D> _beamPool = new(32);
    private readonly List<SpaceFloatPop> _pops = new(20);
    private readonly List<SpacePopView> _popViews = new(20);
    private readonly List<int> _staleIds = new(32);

    private SphereMesh _sphereHi = null!;
    private SphereMesh _sphereMid = null!;
    private QuadMesh _quadMesh = null!;
    private PlaneMesh _planeMesh = null!;
    private TorusMesh _shockRingMesh = null!;
    private CylinderMesh _beamCylMesh = null!;

    private Shader _starPhotoShader = null!;
    private Shader _starCoronaShader = null!;
    private Shader _blackHoleLensShader = null!;
    private Shader _homeSurfaceShader = null!;
    private Shader _cloudShellShader = null!;
    private Shader _atmoRimShader = null!;
    private Shader _opticalPlanetShader = null!;
    private Shader _planetaryRingShader = null!;

    private SpaceSystem? _space;
    private SandboxTerrain? _terrain;
    private float _clock;

    public float CamYaw { get; set; } = 0.55f;
    public float CamPitch { get; set; } = 0.58f;
    public float CamDistance { get; set; } = 122f;
    public float TargetDistance { get; set; } = 122f;
    public Vector3 CamFocus { get; set; } = Vector3.Zero;
    public Vector3 TargetFocus { get; set; } = Vector3.Zero;
    public int FollowBodyId { get; set; }
    public int SelectedBodyId { get; set; }
    public int SelectedCraftId { get; set; }
    public bool ShowOrbitLines { get; set; } = true;
    public float ShakeIntensity { get; private set; }
    public Action<string, Color>? OnGlobalAnnouncement { get; set; }
    public IReadOnlyList<SpacePopView> ActivePops => _popViews;
    internal Camera3D Camera => _cam;
    internal Node3D StageRoot => _stageRoot;
    internal float ViewportHeight => MathF.Max(1f, _vp.Size.Y > 0 ? _vp.Size.Y : Size.Y);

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

        _stageRoot = new Node3D { Name = "GalleryStage", Visible = false };
        _vp.AddChild(_stageRoot);

        // Cohesive cinematic space lighting modeled on HelioGallery.Sky.cs so SpaceFinish 4K AO & metallic alloy gleam!
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("040919"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("b5cdf0"),
            AmbientLightSkyContribution = 0f,
            AmbientLightEnergy = 0.50f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        _vp.AddChild(new WorldEnvironment { Environment = env });

        var keyLight = new DirectionalLight3D { LightColor = new Color("dceeff"), LightEnergy = 1.08f };
        var rimLight = new DirectionalLight3D { LightColor = new Color("ffbd78"), LightEnergy = 0.78f };
        _vp.AddChild(keyLight);
        _vp.AddChild(rimLight);
        keyLight.LookAt(new Vector3(0.56f, -0.72f, -0.49f), Vector3.Up);
        rimLight.LookAt(new Vector3(-0.82f, 0.17f, 0.61f), Vector3.Up);

        _cam = new Camera3D
        {
            Current = true,
            Fov = 42f,
            Near = 0.15f,
            Far = 2200f
        };
        _vp.AddChild(_cam);

        // Smooth high-segment optical geometries (ZERO bumpy vertex deformation!)
        _sphereHi = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 64, Rings = 32 };
        _sphereMid = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 36, Rings = 18 };
        _quadMesh = new QuadMesh { Size = new Vector2(2f, 2f) };
        _planeMesh = new PlaneMesh { Size = new Vector2(2f, 2f) };
        _shockRingMesh = new TorusMesh { InnerRadius = 0.84f, OuterRadius = 1.0f, Rings = 32, RingSegments = 8 };
        _beamCylMesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 1 };

        // Compile optical astronomy shaders once
        _starPhotoShader = new Shader { Code = SandboxSpaceShaders.StarPhotosphereCode };
        _starCoronaShader = new Shader { Code = SandboxSpaceShaders.StarCoronaCode };
        _blackHoleLensShader = new Shader { Code = SandboxSpaceShaders.BlackHoleLensBillboardCode };
        _homeSurfaceShader = new Shader { Code = SandboxSpaceShaders.HomePlanetSurfaceCode };
        _cloudShellShader = new Shader { Code = SandboxSpaceShaders.PlanetCloudShellCode };
        _atmoRimShader = new Shader { Code = SandboxSpaceShaders.PlanetAtmoRimCode };
        _opticalPlanetShader = new Shader { Code = SandboxSpaceShaders.OpticalPlanetCode };
        _planetaryRingShader = new Shader { Code = SandboxSpaceShaders.PlanetaryRingCode };

        // Deep Milky Way starfield sky dome (Opaque pass @ R=1100 so transparent rings/coronas/orbits ALWAYS render cleanly in front!)
        _skyMat = new ShaderMaterial { Shader = new Shader { Code = SandboxSpaceShaders.SkyDomeCode } };
        _skyDome = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1100f, Height = 2200f, RadialSegments = 32, Rings = 16 },
            MaterialOverride = _skyMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _vp.AddChild(_skyDome);

        // Crisp subtle orbital lines
        _linesMesh = new ImmediateMesh();
        _linesNode = new MeshInstance3D
        {
            Mesh = _linesMesh,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _root3D.AddChild(_linesNode);

        // Instanced MultiMesh for up to 120 3D space asteroids
        _asteroidMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new SphereMesh { Radius = 1f, Height = 1.6f, RadialSegments = 8, Rings = 5 },
            InstanceCount = SpaceSystem.AsteroidCap
        };
        _asteroidNode = new MultiMeshInstance3D
        {
            Multimesh = _asteroidMm,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Roughness = 0.85f,
                Metallic = 0.14f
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

    internal void ClearTransientEffects()
    {
        _pops.Clear();
        _popViews.Clear();
        foreach (var ex in _explosions) ex.Mesh.QueueFree();
        _explosions.Clear();
    }

    internal void SetGalleryStageMode(bool galleryActive)
    {
        _root3D.Visible = !galleryActive;
        _stageRoot.Visible = galleryActive;
        if (galleryActive)
        {
            foreach (var c in _stageRoot.GetChildren()) c.QueueFree();
        }
    }

    internal void SetStageCamera(Vector3 eye, Vector3 target, float fov = 38f)
    {
        _cam.Fov = fov;
        _cam.GlobalPosition = eye;
        _cam.LookAt(target, Vector3.Up);
        _skyDome.GlobalPosition = eye;
        _skyMat.SetShaderParameter("clock", _clock);
    }

    public void ResetCamera()
    {
        _cam.Fov = 42f;
        FollowBodyId = 0;
        CamYaw = 0.58f;
        CamPitch = 0.56f;
        CamFocus = TargetFocus = Vector3.Zero;
        CamDistance = TargetDistance = 122f;
    }

    public void FocusBody(int bodyId, float dist = 24f)
    {
        if (_space?.GetBody(bodyId) is not { Alive: true } b) return;
        FollowBodyId = bodyId;
        TargetFocus = new Vector3(b.X, b.Y, b.Z);
        TargetDistance = Math.Clamp(dist, 10f, 220f);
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
                    SpawnExplosion(pos, col, Math.Max(4f, ev.Magnitude * 2.0f), 0.65f);
                    audio.Play(SandboxSfx.WarpLaunch, 0.08f, 0.16);
                    break;
                case SpaceEventKind.PlanetImpact:
                    SpawnExplosion(pos, new Color("ff7c29"), Math.Max(5.5f, ev.Magnitude * 2.6f), 0.85f);
                    AddShake(5f);
                    audio.Play(SandboxSfx.SpaceImpact, 0.08f, 0.16);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(pos + Vector3.Up * 3.2f, ev.Label, new Color("ffb55c"), 2.4f);
                    break;
                case SpaceEventKind.BodyDevoured:
                    SpawnExplosion(pos, new Color("c266ff"), 12f, 1.0f);
                    AddShake(6.5f);
                    audio.Play(SandboxSfx.SupernovaBoom, 0.08f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(pos + Vector3.Up * 4f, ev.Label, new Color("e09eff"), 2.8f);
                        OnGlobalAnnouncement?.Invoke("🕳 " + ev.Label, new Color("cf78ff"));
                    }
                    break;
                case SpaceEventKind.SupernovaBlast:
                    SpawnExplosion(pos, new Color("7ceeff"), 40f, 1.7f);
                    SpawnExplosion(pos, new Color("ff9e38"), 26f, 1.2f);
                    AddShake(11f);
                    audio.Play(SandboxSfx.SupernovaBoom, 0.04f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("💥 " + ev.Label, new Color("66ecff"));
                    break;
                case SpaceEventKind.SolarFlareBurst:
                    SpawnExplosion(pos, new Color("ffae33"), 22f, 1.0f);
                    AddShake(5f);
                    audio.Play(SandboxSfx.OrbitalLaser, 0.06f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("☀ " + ev.Label, new Color("ffba42"));
                    break;
                case SpaceEventKind.OrbitalBeamFired:
                    SpawnExplosion(pos, new Color("5ceeff"), 7.5f, 0.65f);
                    AddShake(4.2f);
                    audio.Play(SandboxSfx.OrbitalLaser, 0.08f, 0.14);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(pos + Vector3.Up * 3.5f, ev.Label, new Color("8cf4ff"), 2.5f);
                        OnGlobalAnnouncement?.Invoke("⚡ " + ev.Label, new Color("5ceeff"));
                    }
                    break;
                case SpaceEventKind.RocketLaunched:
                    SpawnExplosion(pos, new Color("ffe885"), 3.8f, 0.5f);
                    audio.Play(SandboxSfx.WarpLaunch, 0.10f, 0.22);
                    break;
                case SpaceEventKind.StationBuilt:
                    SpawnExplosion(pos, col, 6.0f, 0.7f);
                    audio.Play(SandboxSfx.DysonChime, 0.08f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(pos + Vector3.Up * 3f, ev.Label, col.Lightened(0.25f), 2.4f);
                    break;
                case SpaceEventKind.PlanetColonized:
                    SpawnExplosion(pos, col, 8.5f, 0.9f);
                    audio.Play(SandboxSfx.AscensionFanfare, 0.06f, 0.25);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(pos + Vector3.Up * 4f, "🚩 " + ev.Label, col.Lightened(0.25f), 2.8f);
                        OnGlobalAnnouncement?.Invoke("🚀 " + ev.Label, col);
                    }
                    break;
                case SpaceEventKind.SpaceBattle:
                    SpawnExplosion(pos, new Color("ff6e42"), 3.4f, 0.4f);
                    audio.Play(SandboxSfx.OrbitalLaser, 0.16f, 0.24);
                    break;
                case SpaceEventKind.CraftDestroyed:
                    SpawnExplosion(pos, new Color("ff9338"), 5.0f, 0.6f);
                    audio.Play(SandboxSfx.SpaceImpact, 0.12f, 0.2);
                    break;
                case SpaceEventKind.DysonCompleted:
                    SpawnExplosion(pos, new Color("ffe15c"), 24f, 1.2f);
                    audio.Play(SandboxSfx.DysonChime, 0.04f, 0.3);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("✦ " + ev.Label, new Color("ffe15c"));
                    break;
                case SpaceEventKind.SupplyDropped:
                    SpawnExplosion(pos, new Color("7eff96"), 8f, 0.8f);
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

        if (_stageRoot.Visible) return;

        if (FollowBodyId > 0 && _space.GetBody(FollowBodyId) is { Alive: true } fb)
            TargetFocus = new Vector3(fb.X, fb.Y, fb.Z);

        CamFocus = CamFocus.Lerp(TargetFocus, Math.Min(1f, dt * 8f));
        CamDistance = Mathf.Lerp(CamDistance, TargetDistance, Math.Min(1f, dt * 10f));
        CamPitch = Math.Clamp(CamPitch, 0.14f, 1.44f);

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

        Vector3 primaryStar = FindPrimaryStarPos();
        SyncBodies(dt, primaryStar);
        SyncAsteroids();
        SyncCrafts(dt);
        SyncLinesAndBeams(primaryStar);
        TickExplosionsAndPops(dt);
    }

    private Vector3 FindPrimaryStarPos()
    {
        foreach (var b in _space!.Bodies)
            if (b.Alive && b.Kind == CelestialKind.Star)
                return new Vector3(b.X, b.Y, b.Z);
        return new Vector3(60f, 35f, 40f);
    }

    // Reusable helper so our 1080p Studio Review Gallery renders IDENTICAL optical celestials!
    internal Node3D BuildOpticalCelestialNode(CelestialBody b, Vector3 starWorldPos, out Action<float, Vector3, Vector3> updater)
    {
        var vis = CreateBodyVisual(b, _stageRoot);
        var root = vis.Root;
        updater = (dt, eyePos, sPos) => UpdateBodyVisual(vis, b, dt, eyePos, sPos);
        UpdateBodyVisual(vis, b, 0.016f, _cam.GlobalPosition, starWorldPos);
        return root;
    }

    private void SyncBodies(float dt, Vector3 starWorldPos)
    {
        var seen = new HashSet<int>();
        foreach (var b in _space!.Bodies)
        {
            if (!b.Alive) continue;
            seen.Add(b.Id);
            if (!_bodyVisuals.TryGetValue(b.Id, out var vis) || vis.Kind != b.Kind)
            {
                if (vis != null) vis.Root.QueueFree();
                vis = CreateBodyVisual(b, _root3D);
                _bodyVisuals[b.Id] = vis;
            }
            UpdateBodyVisual(vis, b, dt, _cam.GlobalPosition, starWorldPos);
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

    private void UpdateBodyVisual(BodyVisual vis, CelestialBody b, float dt, Vector3 eyeWorld, Vector3 starWorld)
    {
        var pos = new Vector3(b.X, b.Y, b.Z);
        vis.Root.Position = pos;
        Vector3 starDir = (starWorld - pos).LengthSquared() > 0.01f
            ? (starWorld - pos).Normalized()
            : new Vector3(0.6f, 0.35f, 0.7f).Normalized();

        if (b.Kind == CelestialKind.BlackHole)
        {
            // Pitch-black shadow core nestled behind the Optical Gravitational-Lensing Quad!
            vis.MainMesh.Scale = Vector3.One * (b.Radius * 0.74f);
            if (vis.ShellA != null)
            {
                Vector3 toEye = eyeWorld - pos;
                float distSq = toEye.LengthSquared();
                if (distSq > 0.05f)
                {
                    Vector3 dirEye = toEye / MathF.Sqrt(distSq);
                    // Offset billboard just ahead of the shadow core so the front equatorial accretion stream crosses cleanly!
                    vis.ShellA.Position = dirEye * (b.Radius * 0.78f);
                    vis.ShellA.LookAt(eyeWorld, Vector3.Up);
                }
                // Apply Scale AFTER LookAt (LookAt resets Basis scale to 1!)
                vis.ShellA.Scale = Vector3.One * (b.Radius * 2.55f);
                vis.ShellAShader?.SetShaderParameter("clock", _clock);
            }
            return;
        }

        vis.MainMesh.Scale = Vector3.One * b.Radius;
        vis.MainMesh.Rotation = new Vector3(0f, b.SpinAngle, b.Kind == CelestialKind.GasGiant ? 0.24f : 0.08f);

        if (b.Kind == CelestialKind.Star)
        {
            vis.MainShader?.SetShaderParameter("clock", _clock);
            if (vis.ShellA != null && vis.ShellAShader != null)
            {
                vis.ShellA.Scale = Vector3.One * (b.Radius * 1.56f);
                vis.ShellAShader.SetShaderParameter("clock", _clock);
                vis.ShellAShader.SetShaderParameter("eye_local", (eyeWorld - pos) / MathF.Max(0.1f, b.Radius));
            }
            // Authentic 5-Stage HelioGallery Dyson Megastructure!
            if (b.DysonStage > 0)
            {
                if (vis.DysonRig == null)
                {
                    vis.DysonRig = SandboxDysonRig.Create(b.Radius, b.DysonStage);
                    vis.Root.AddChild(vis.DysonRig);
                }
                else
                {
                    vis.DysonRig.Configure(b.Radius, b.DysonStage);
                }
                vis.DysonRig.Visible = true;
                vis.DysonRig.Update(dt, _cam, ViewportHeight);
            }
            else if (vis.DysonRig != null)
            {
                vis.DysonRig.Visible = false;
            }
            return;
        }

        if (b.Kind == CelestialKind.HomePlanet)
        {
            if (vis.MainShader != null)
            {
                if (_terrain?.TerrainTexture != null)
                    vis.MainShader.SetShaderParameter("terrain_tex", _terrain.TerrainTexture);
                vis.MainShader.SetShaderParameter("star_dir_world", starDir);
            }
            if (vis.ShellA != null && vis.ShellAShader != null)
            {
                vis.ShellA.Scale = Vector3.One * (b.Radius * 1.024f);
                vis.ShellAShader.SetShaderParameter("clock", _clock);
                vis.ShellAShader.SetShaderParameter("star_dir_world", starDir);
            }
            if (vis.ShellB != null && vis.ShellBShader != null)
            {
                vis.ShellB.Scale = Vector3.One * (b.Radius * 1.072f);
                vis.ShellBShader.SetShaderParameter("star_dir_world", starDir);
            }
            return;
        }

        if (b.Kind == CelestialKind.NebulaRemnant)
        {
            vis.MainShader?.SetShaderParameter("clock", _clock);
            vis.MainShader?.SetShaderParameter("eye_local", (eyeWorld - pos) / MathF.Max(0.1f, b.Radius));
            return;
        }

        // RockyPlanet, GasGiant, IceWorld, Moon
        if (vis.MainShader != null)
        {
            vis.MainShader.SetShaderParameter("star_dir_world", starDir);
            vis.MainShader.SetShaderParameter("clock", _clock);
            vis.MainShader.SetShaderParameter("colony_level", (float)b.ColonyLevel);
            var oc = SandboxWorldView.FromRgba(b.OwnerColorRgba != 0 ? b.OwnerColorRgba : 0xffd478ffu);
            vis.MainShader.SetShaderParameter("colony_col", new Vector3(oc.R, oc.G, oc.B));
        }

        if (b.Kind == CelestialKind.GasGiant && b.HasRings && vis.ShellA != null && vis.ShellAShader != null)
        {
            vis.ShellA.Scale = new Vector3(b.Radius * 2.45f, 1f, b.Radius * 2.45f);
            vis.ShellA.Rotation = new Vector3(0.42f, 0f, 0.24f);
            vis.ShellAShader.SetShaderParameter("star_dir_world", starDir);
            vis.ShellAShader.SetShaderParameter("planet_center_world", vis.Root.GlobalPosition);
            vis.ShellAShader.SetShaderParameter("planet_radius", b.Radius);
        }

        if (vis.ShellB != null && vis.ShellBShader != null)
        {
            vis.ShellB.Scale = Vector3.One * (b.Radius * 1.06f);
            vis.ShellBShader.SetShaderParameter("star_dir_world", starDir);
        }

        // Delicate thin orbital territory beacon ring for colonized non-home planets
        if (b.ColonyLevel > 0 && vis.ColonyRing == null)
        {
            vis.ColonyRing = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 1.24f, OuterRadius = 1.275f, Rings = 40, RingSegments = 6 },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoColor = SandboxWorldView.FromRgba(b.OwnerColorRgba) * new Color(1, 1, 1, 0.65f)
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            vis.Root.AddChild(vis.ColonyRing);
        }
        if (vis.ColonyRing != null)
        {
            vis.ColonyRing.Visible = b.ColonyLevel > 0;
            vis.ColonyRing.Scale = Vector3.One * b.Radius;
            vis.ColonyRing.Rotation = new Vector3(0.24f, _clock * 0.35f, 0f);
            if (vis.ColonyRing.MaterialOverride is StandardMaterial3D cm)
                cm.AlbedoColor = SandboxWorldView.FromRgba(b.OwnerColorRgba) * new Color(1, 1, 1, 0.68f);
        }
    }

    private BodyVisual CreateBodyVisual(CelestialBody b, Node3D parent)
    {
        var root = new Node3D { Name = $"Body_{b.Id}_{b.Kind}" };
        parent.AddChild(root);

        var col = SandboxWorldView.FromRgba(b.ColorRgba);
        var sec = SandboxWorldView.FromRgba(b.SecondaryColorRgba);
        var vis = new BodyVisual { Root = root, Kind = b.Kind, HasRings = b.HasRings };

        var meshNode = new MeshInstance3D
        {
            Mesh = b.Kind == CelestialKind.Moon ? _sphereMid : _sphereHi,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(meshNode);
        vis.MainMesh = meshNode;

        switch (b.Kind)
        {
            case CelestialKind.Star:
            {
                var pm = new ShaderMaterial { Shader = _starPhotoShader };
                pm.SetShaderParameter("star_tint", new Vector3(col.R, col.G, col.B));
                meshNode.MaterialOverride = pm;
                vis.MainShader = pm;

                var cm = new ShaderMaterial { Shader = _starCoronaShader };
                cm.SetShaderParameter("corona_tint", new Vector3(sec.R, sec.G, sec.B));
                vis.ShellA = new MeshInstance3D { Mesh = _sphereHi, MaterialOverride = cm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ShellA);
                vis.ShellAShader = cm;

                vis.StarLight = new OmniLight3D
                {
                    LightColor = col.Lerp(Colors.White, 0.3f),
                    LightEnergy = 3.2f,
                    OmniRange = 280f,
                    OmniAttenuation = 0.55f
                };
                root.AddChild(vis.StarLight);
                break;
            }
            case CelestialKind.BlackHole:
            {
                meshNode.MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    AlbedoColor = Colors.Black
                };
                var lm = new ShaderMaterial { Shader = _blackHoleLensShader };
                vis.ShellA = new MeshInstance3D { Mesh = _quadMesh, MaterialOverride = lm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ShellA);
                vis.ShellAShader = lm;
                break;
            }
            case CelestialKind.HomePlanet:
            {
                var hm = new ShaderMaterial { Shader = _homeSurfaceShader };
                if (_terrain?.TerrainTexture != null) hm.SetShaderParameter("terrain_tex", _terrain.TerrainTexture);
                meshNode.MaterialOverride = hm;
                vis.MainShader = hm;

                var cloudM = new ShaderMaterial { Shader = _cloudShellShader };
                cloudM.SetShaderParameter("coverage", 0.44f);
                vis.ShellA = new MeshInstance3D { Mesh = _sphereHi, MaterialOverride = cloudM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ShellA);
                vis.ShellAShader = cloudM;

                var atmoM = new ShaderMaterial { Shader = _atmoRimShader };
                atmoM.SetShaderParameter("atmo_tint", new Vector3(0.28f, 0.72f, 1.0f));
                atmoM.SetShaderParameter("strength", 0.82f);
                vis.ShellB = new MeshInstance3D { Mesh = _sphereHi, MaterialOverride = atmoM, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                root.AddChild(vis.ShellB);
                vis.ShellBShader = atmoM;
                break;
            }
            case CelestialKind.NebulaRemnant:
            {
                var nm = new ShaderMaterial { Shader = _starCoronaShader };
                nm.SetShaderParameter("corona_tint", new Vector3(0.45f, 0.88f, 1.0f));
                meshNode.MaterialOverride = nm;
                vis.MainShader = nm;
                break;
            }
            default:
            {
                var pm = new ShaderMaterial { Shader = _opticalPlanetShader };
                int kindId = b.Kind switch
                {
                    CelestialKind.GasGiant => 1,
                    CelestialKind.IceWorld => 2,
                    CelestialKind.Moon => 3,
                    _ => 0
                };
                pm.SetShaderParameter("planet_kind", kindId);
                pm.SetShaderParameter("primary_col", new Vector3(col.R, col.G, col.B));
                pm.SetShaderParameter("secondary_col", new Vector3(sec.R, sec.G, sec.B));
                pm.SetShaderParameter("seed_val", b.Id * 3.17f);
                meshNode.MaterialOverride = pm;
                vis.MainShader = pm;

                if (b.Kind == CelestialKind.GasGiant && b.HasRings)
                {
                    var rm = new ShaderMaterial { Shader = _planetaryRingShader };
                    rm.SetShaderParameter("ring_col_a", new Vector3(0.90f, 0.80f, 0.64f));
                    rm.SetShaderParameter("ring_col_b", new Vector3(0.58f, 0.56f, 0.54f));
                    vis.ShellA = new MeshInstance3D { Mesh = _planeMesh, MaterialOverride = rm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    root.AddChild(vis.ShellA);
                    vis.ShellAShader = rm;
                }

                if (b.Kind is CelestialKind.GasGiant or CelestialKind.IceWorld or CelestialKind.RockyPlanet)
                {
                    var am = new ShaderMaterial { Shader = _atmoRimShader };
                    var atmoCol = b.Kind == CelestialKind.IceWorld ? new Vector3(0.52f, 0.86f, 1.0f)
                        : b.Kind == CelestialKind.GasGiant ? new Vector3(0.88f, 0.72f, 0.48f)
                        : new Vector3(0.72f, 0.56f, 0.44f);
                    am.SetShaderParameter("atmo_tint", atmoCol);
                    am.SetShaderParameter("strength", b.Kind == CelestialKind.RockyPlanet ? 0.34f : 0.55f);
                    vis.ShellB = new MeshInstance3D { Mesh = _sphereMid, MaterialOverride = am, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    root.AddChild(vis.ShellB);
                    vis.ShellBShader = am;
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
                float r = Math.Max(0.22f, a.Radius);
                _asteroidMm.SetInstanceTransform(i, new Transform3D(basis.Scaled(new Vector3(r, r * 0.8f, r * 1.15f)), new Vector3(a.X, a.Y, a.Z)));
                _asteroidMm.SetInstanceColor(i, a.Rogue ? new Color("ff7c24") : new Color("8c96a6"));
            }
            else
            {
                _asteroidMm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.Zero), new Vector3(0, -9999, 0)));
            }
        }
    }

    private void SyncCrafts(float dt)
    {
        float vpH = ViewportHeight;
        var seen = new HashSet<int>();
        foreach (var c in _space!.Crafts)
        {
            if (!c.Alive) continue;
            seen.Add(c.Id);
            if (!_craftRigs.TryGetValue(c.Id, out var rig) || rig.Kind != c.Kind || rig.Path != c.Path)
            {
                if (rig != null) rig.QueueFree();
                rig = SandboxCraftRig.Create(c.Kind, c.Path);
                _root3D.AddChild(rig);
                _craftRigs[c.Id] = rig;
            }

            rig.Position = new Vector3(c.X, c.Y, c.Z);
            if (c.Kind == SpaceCraftKind.Station)
                rig.Rotation = new Vector3(0.16f, 0f, 0f);
            else
                rig.Rotation = new Vector3(0f, c.Yaw, 0f);

            rig.Update(dt, _cam, vpH);
        }

        _staleIds.Clear();
        foreach (int id in _craftRigs.Keys)
            if (!seen.Contains(id)) _staleIds.Add(id);
        foreach (int id in _staleIds)
        {
            _craftRigs[id].QueueFree();
            _craftRigs.Remove(id);
        }
    }

    private void SyncLinesAndBeams(Vector3 starPos)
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

        if (ShowOrbitLines)
        {
            foreach (var b in _space!.Bodies)
            {
                if (!b.Alive || b.Kind is CelestialKind.Star or CelestialKind.BlackHole or CelestialKind.Moon) continue;
                float r = MathF.Sqrt((b.X - starPos.X) * (b.X - starPos.X) + (b.Z - starPos.Z) * (b.Z - starPos.Z));
                if (r < 4f || r > 200f) continue;
                EnsureSurface();
                Color lineCol = b.Kind == CelestialKind.HomePlanet
                    ? new Color(0.42f, 0.88f, 1.0f, 0.34f)
                    : b.ColonyLevel > 0
                        ? SandboxWorldView.FromRgba(b.OwnerColorRgba) * new Color(1, 1, 1, 0.28f)
                        : new Color(0.55f, 0.68f, 0.85f, 0.14f);
                const int segs = 64;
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
        }
        if (started) _linesMesh.SurfaceEnd();

        // Volumetric 3D Cylinder laser & orbital-strike beams
        int bi = 0;
        foreach (var bm in _space!.Beams)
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
            float rad = bm.IsOrbitalStrike ? 0.72f : Math.Clamp(bm.Width * 0.42f, 0.16f, 0.48f);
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
            BlendMode = BaseMaterial3D.BlendModeEnum.Add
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
        foreach (var r in _craftRigs.Values) r.QueueFree();
        _craftRigs.Clear();
        foreach (var e in _explosions) e.Mesh.QueueFree();
        _explosions.Clear();
        _pops.Clear();
        _popViews.Clear();
    }
}
