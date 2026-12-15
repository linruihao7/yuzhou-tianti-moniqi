using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

internal static class SandboxSpaceFinish
{
    private const string Hardware = """
        shader_type spatial;
        render_mode cull_back;
        """ + SpaceFinish.Surface + """

        uniform vec3 hull_tint = vec3(1.0);
        uniform float hull_mix = 0.0;
        uniform vec3 accent_col = vec3(0.36, 0.90, 1.0);
        uniform float rim_boost = 0.0;

        varying vec3 point;
        varying float distant;

        void vertex() {
            point = VERTEX;
            coat_point = VERTEX;
            coat_axis = NORMAL;

            float depth = max(0.01, -MODELVIEW_MATRIX[3].z);
            float unit_scale = length(MODELVIEW_MATRIX[0].xyz);
            float projected = abs(PROJECTION_MATRIX[1][1])
                * VIEWPORT_SIZE.y * unit_scale * 0.5;

            if (PROJECTION_MATRIX[3][3] == 0.0)
                projected /= depth;

            distant = 1.0 - smoothstep(4.0, 19.0, projected);
        }

        void fragment() {
            bool lamp = COLOR.a < 0.30;
            bool glass = !lamp && COLOR.a < 0.61;
            bool metal = COLOR.a > 0.61 && COLOR.a < 0.89;
            bool cells = UV2.x > 1.5;

            vec3 tint = COLOR.rgb;

            if (!OUTPUT_IS_SRGB)
                tint = pow(max(tint, vec3(0.0)), vec3(2.2));

            float edge = pow(
                1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.5);

            float fine = 1.0 - smoothstep(
                0.003, 0.019, fwidth(point.y));

            float brushed = 0.5 + 0.5 * sin(point.y * 621.0);

            if (!lamp && !glass && !cells) {
                float weight = metal ? hull_mix : hull_mix * 0.55;
                tint = mix(tint, tint * hull_tint, weight);
            }

            ALBEDO = tint * (0.98 + 0.03 * fine * brushed);
            METALLIC = metal ? 0.46 : (glass ? 0.21 : 0.07);

            ROUGHNESS = glass ? 0.224 :
                (metal ? 0.36 + 0.07 * brushed * fine : 0.51);

            coat(
                UV, UV2, COLOR.a,
                mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX),
                ALBEDO, NORMAL, ROUGHNESS);

            EMISSION = vec3(0.0);

            if (lamp) {
                float intensity = clamp(
                    max(tint.r, max(tint.g, tint.b)), 0.20, 1.0);

                ALBEDO = accent_col * 0.32;
                EMISSION = accent_col * intensity * 1.18;
            } else if (glass || metal) {
                vec3 sheen = mix(
                    vec3(0.055, 0.105, 0.145), accent_col, 0.16);

                EMISSION = sheen * edge * 0.52;
                EMISSION += accent_col * edge * distant * rim_boost;
            }
        }
        """;

    private static readonly Shader SharedShader = new() { Code = Hardware };

    private static ShaderMaterial Alloy(
        Vector3 tint, float mix, Vector3 accent, float rim)
    {
        var material = new ShaderMaterial { Shader = SharedShader };
        material.SetShaderParameter("hull_tint", tint);
        material.SetShaderParameter("hull_mix", mix);
        material.SetShaderParameter("accent_col", accent);
        material.SetShaderParameter("rim_boost", rim);
        return SpaceFinish.Bind(material);
    }

    private static readonly ShaderMaterial[] Paths =
    [
        Alloy(new(1.07f, 1.06f, 1.04f), .36f,
            new(.36f, .78f, 1f), .085f),

        Alloy(new(.72f, .76f, .80f), .58f,
            new(1f, .49f, .16f), .075f),

        Alloy(new(.87f, .81f, 1.06f), .46f,
            new(.71f, .48f, 1f), .095f),

        Alloy(new(1.08f, .97f, .88f), .39f,
            new(1f, .51f, .39f), .070f),

        Alloy(new(.63f, .72f, .84f), .54f,
            new(.24f, .88f, 1f), .095f),

        Alloy(new(.93f, 1.04f, .91f), .38f,
            new(.35f, .91f, .65f), .070f)
    ];

    internal static readonly ShaderMaterial DysonMaterial =
        Alloy(new(1.09f, 1.035f, .92f), .25f,
            new(.42f, .84f, .97f), .065f);

    internal static ShaderMaterial For(AscensionPath path)
    {
        int index = (int)path;
        return Paths[(uint)index < (uint)Paths.Length ? index : 0];
    }
}

internal static class SandboxSpaceLod
{
    internal readonly struct View
    {
        private readonly Vector3 eye;
        private readonly float focal;
        private readonly bool orthographic;

        internal View(Camera3D camera, float viewportHeight)
        {
            eye = camera.GlobalPosition;
            orthographic =
                camera.Projection == Camera3D.ProjectionType.Orthogonal;

            // The camera projection already includes its aspect policy.
            var projection = camera.GetCameraProjection();
            focal = MathF.Abs(projection.Y.Y)
                * MathF.Max(1f, viewportHeight) * .5f;
        }

        internal float Pixels(Vector3 center, float diameter)
        {
            float depth = orthographic
                ? 1f
                : MathF.Max(.01f, eye.DistanceTo(center));

            return diameter * focal / depth;
        }
    }

    internal static int Select(float pixels, int current)
    {
        if (pixels >= (current == 2 ? 150f : 182f))
            return 2;

        return pixels >= (current >= 1 ? 29f : 36f) ? 1 : 0;
    }

    internal static float ScaleOf(Basis basis) =>
        MathF.Max(basis.X.Length(),
            MathF.Max(basis.Y.Length(), basis.Z.Length()));
}

internal sealed partial class SandboxCraftRig : Node3D
{
    private sealed class Part(MeshInstance3D node, ArrayMesh[] meshes)
    {
        internal readonly MeshInstance3D Node = node;
        internal readonly ArrayMesh[] Meshes = meshes;
    }

    private sealed class Rotor(Node3D node, float rate)
    {
        internal readonly Node3D Node = node;
        internal readonly float Rate = rate;
        internal float Angle;
    }

    private static readonly Basis Across =
        new(Vector3.Back, Mathf.Pi * .5f);

    private static readonly Basis Upright =
        new(Vector3.Right, -Mathf.Pi * .5f);

    private static readonly Basis Flat =
        new(Vector3.Right, Mathf.Pi * .5f);

    private static readonly ArrayMesh Exhaust = BuildExhaust();

    private readonly Node3D assembly = new();
    private readonly List<Part> parts = new(16);
    private readonly List<Rotor> rotors = new(2);

    private ShaderMaterial material = null!;
    private float extent;
    private float diameter;
    private int detail = -1;

    internal SpaceCraftKind Kind { get; private set; }
    internal AscensionPath Path { get; private set; }
    internal Node3D? SpinNode { get; private set; }
    internal int Detail => detail;
    internal float Diameter => diameter;

    internal static SandboxCraftRig Create(
        SpaceCraftKind kind, AscensionPath path, float targetSize = 0f)
    {
        var rig = new SandboxCraftRig
        {
            Kind = kind,
            Path = path,
            Name = $"Rig_{kind}_{path}",
            material = SandboxSpaceFinish.For(path)
        };

        rig.AddChild(rig.assembly);

        switch (kind)
        {
            case SpaceCraftKind.Station:
                rig.Station();
                break;
            case SpaceCraftKind.ColonyArk:
                rig.Ark();
                break;
            case SpaceCraftKind.Harvester:
                rig.Harvester();
                break;
            default:
                rig.Warship();
                break;
        }

        rig.diameter = targetSize > 0f ? targetSize : kind switch
        {
            SpaceCraftKind.Station => 2.8f,
            SpaceCraftKind.Warship => 2.5f,
            SpaceCraftKind.ColonyArk => 2.3f,
            _ => 1.55f
        };

        float scale = rig.diameter / MathF.Max(.01f, 2f * rig.extent);

        // Flotilla hulls face +X. Simulation yaw zero points along +Z.
        Basis heading = kind == SpaceCraftKind.Station
            ? Basis.Identity
            : new Basis(Vector3.Up, -Mathf.Pi * .5f);

        rig.assembly.Basis = heading.Scaled(Vector3.One * scale);
        rig.SetDetail(0);
        return rig;
    }

    private static ArrayMesh BuildExhaust()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        const int sides = 16;

        for (int i = 0; i < sides; i++)
        {
            float a = Mathf.Tau * i / sides;
            float b = Mathf.Tau * (i + 1) / sides;

            Vector3 left = new(0f, MathF.Cos(a), MathF.Sin(a));
            Vector3 right = new(0f, MathF.Cos(b), MathF.Sin(b));
            Vector3 tip = new(-1f, 0f, 0f);

            Vector3 normal = new Vector3(
                -1f, MathF.Cos((a + b) * .5f),
                MathF.Sin((a + b) * .5f)).Normalized();

            surface.SetNormal(normal);
            surface.SetUV(Vector2.Zero);
            surface.SetUV2(Vector2.Zero);

            surface.SetColor(new Color(.70f, .80f, .86f, .15f));
            surface.AddVertex(left);
            surface.AddVertex(right);

            surface.SetColor(new Color(.20f, .25f, .30f, .15f));
            surface.AddVertex(tip);
        }

        return surface.Commit();
    }

    private void Jets(float stern, float offset, float radius, float length)
    {
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var jet = new MeshInstance3D
            {
                Mesh = Exhaust,
                MaterialOverride = material,
                Position = new(stern, 0f, sign * offset),
                Scale = new(length, radius, radius),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };

            assembly.AddChild(jet);

            extent = MathF.Max(extent,
                new Vector3(stern - length, radius, offset + radius).Length());
        }
    }

    private Node3D Spin(Vector3 center, Basis plane, float speed)
    {
        var mount = new Node3D
        {
            Transform = new Transform3D(plane, center)
        };

        var rotor = new Node3D();

        assembly.AddChild(mount);
        mount.AddChild(rotor);
        rotors.Add(new Rotor(rotor, speed));

        SpinNode ??= rotor;
        return rotor;
    }

    private void Add(
        string key, Vector3 position, Vector3 size,
        Basis? orientation = null, Node3D? parent = null)
    {
        ArrayMesh[] meshes =
        [
            SpaceArt.Get(key, 0),
            SpaceArt.Get(key, 1),
            SpaceArt.Get(key, 2)
        ];

        Aabb bounds = meshes[0].GetAabb()
            .Merge(meshes[1].GetAabb())
            .Merge(meshes[2].GetAabb());

        Vector3 original = bounds.Size;

        Vector3 fit = new(
            size.X / MathF.Max(.0001f, original.X),
            size.Y / MathF.Max(.0001f, original.Y),
            size.Z / MathF.Max(.0001f, original.Z));

        Basis basis = (orientation ?? Basis.Identity)
            * Basis.FromScale(fit);

        var node = new MeshInstance3D
        {
            Mesh = meshes[0],
            MaterialOverride = material,
            Transform = new Transform3D(
                basis, position - basis * bounds.GetCenter()),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        (parent ?? assembly).AddChild(node);
        parts.Add(new Part(node, meshes));

        // Conservative rotational envelope, independent of current phase.
        float radius = position.Length() + size.Length() * .5f;

        if (parent != null && parent.GetParent() is Node3D mount)
            radius += mount.Position.Length();

        extent = MathF.Max(extent, radius);
    }

    private void Warship()
    {
        switch (Path)
        {
            case AscensionPath.Mechanical:
                Add("FCarrier_1", new(0, 0, 0), new(10, 2.4f, 4.4f));
                Add("DSlip_0", new(0.15f, -0.35f, 0),
                    new(5.4f, 1.32f, 2.75f));

                Add("DGantry", new(1.35f, 0.16f, 0),
                    new(.92f, 2.25f, 3.15f));

                Add("DHotRing", new(-4.88f, 0, 0),
                    new(2.25f, .92f, 2.25f), Across);

                Jets(-5.82f, .63f, .15f, .67f);
                break;

            case AscensionPath.Psionic:
            {
                Add("FLiner_2", Vector3.Zero, new(10.6f, 1.3f, 2.4f));

                var halo = Spin(new(-1.2f, 1.65f, 0),
                    new Basis(Vector3.Right, .22f), .29f);

                Add("DWheel_4", Vector3.Zero,
                    new(4.75f, .24f, 4.75f), null, halo);

                Add("HRelay", new(5.93f, 0, 0),
                    new(1.12f, .83f, .54f));

                Jets(-5.34f, .37f, .10f, .82f);
                break;
            }

            case AscensionPath.Genetic:
                Add("FLiner_4", Vector3.Zero, new(9.7f, 1.9f, 3.0f));

                for (int s = -1; s <= 1; s += 2)
                {
                    Add("FHabitat_0", new(.20f, 0, s * 1.58f),
                        new(4.5f, 1.08f, 1.15f));

                    Add("FShip_1", new(-2.85f, .06f, s * 1.38f),
                        new(.54f, 1.75f, .54f),
                        new Basis(Vector3.Back, -.42f));
                }

                Jets(-4.89f, .53f, .13f, .66f);
                break;

            case AscensionPath.Digital:
                Add("FCarrier_2", Vector3.Zero, new(10.2f, 1.84f, 3.6f));

                Add("DRails_0", new(.85f, .05f, 0),
                    new(.26f, 2.95f, .26f), Flat);

                for (int s = -1; s <= 1; s += 2)
                    Add("DDish", new(.85f, .05f, s * 1.48f),
                        new(1.58f, .96f, 1.58f),
                        new Basis(Vector3.Right, s * Mathf.Pi * .5f));

                Add("FRelay_0", new(-1.35f, .92f, 0),
                    new(.58f, 1.36f, .58f));

                Add("FCommunication_0", new(2.25f, .86f, 0),
                    new(.84f, .96f, .75f));

                Jets(-5.14f, .63f, .11f, .74f);
                break;

            case AscensionPath.Ecological:
                Add("FLiner_0", Vector3.Zero, new(9.7f, 1.82f, 2.84f));

                for (int s = -1; s <= 1; s += 2)
                {
                    Add("CGreenhouse_2_0", new(.58f, 0, s * 2.07f),
                        new(3.35f, 1.44f, 1.17f));

                    Add("HCollector", new(-1.1f, 0, s * 3.68f),
                        new(3.5f, 1.86f, .34f), Flat);
                }

                Jets(-4.89f, .4f, .11f, .58f);
                break;

            default:
                Add("FCarrier_0", Vector3.Zero, new(10.4f, 2.1f, 4.0f));

                for (int s = -1; s <= 1; s += 2)
                    Add("DWing_0", new(-.85f, 0, s * 1.96f),
                        new(2.65f, .26f, 2.15f),
                        new Basis(Vector3.Up, -s * Mathf.Pi * .5f));

                Add("FBridge_0", new(-.35f, .86f, 0),
                    new(3.35f, .91f, 1.31f));

                Jets(-5.24f, .82f, .14f, .74f);
                break;
        }
    }

    private void Ark()
    {
        Add("FLiner_1", new(1.9f, 0, 0), new(8.2f, 1.37f, 1.86f));

        for (int drum = 0; drum < 2; drum++)
        {
            float x = -2.85f - drum * 1.34f;
            var rotor = Spin(new(x, 0, 0), Across,
                drum == 0 ? .22f : -.18f);

            Add("CFrame_2_0", Vector3.Zero,
                new(4.45f, .65f, 4.45f), null, rotor);

            for (int i = 0; i < 8; i++)
            {
                Basis turn = new(Vector3.Up, i * Mathf.Tau / 8f);

                Add("CSector_2_0", turn.Z * 2.58f,
                    new(1.49f, .98f, .59f), turn, rotor);
            }
        }

        Add("FDrives_0", new(-5.32f, 0, 0),
            new(1.1f, 1.38f, 2.65f));

        Jets(-5.91f, .71f, .15f, .68f);
    }

    private void Harvester()
    {
        Add("FFreighter_0", Vector3.Zero, new(6.7f, 2.05f, 3.14f));

        Add("FScanner_0", new(1.45f, 1.57f, 0),
            new(1.95f, 1.0f, 1.23f));

        Jets(-3.39f, .55f, .13f, .54f);
    }

    private void Station()
    {
        switch (Path)
        {
            case AscensionPath.Mechanical:
            {
                Add("DYard", new(0, -.32f, 0), new(7.9f, .95f, 7.1f));
                Add("DSlip_0", new(0, .18f, 0), new(7.1f, 1.58f, 4.5f));

                Add("DGantry", new(-3.45f, .42f, 0),
                    new(.76f, 2.10f, 6.2f));

                var forge = Spin(new(0, 1.24f, 0), Basis.Identity, .28f);

                Add("DHotRing", Vector3.Zero,
                    new(3.9f, 1.23f, 3.9f), null, forge);
                break;
            }

            case AscensionPath.Psionic:
                Add("CSignature_2", Vector3.Zero,
                    new(2.15f, 1.72f, 5.1f), Upright);

                for (int s = -1; s <= 1; s += 2)
                {
                    var halo = Spin(new(0, s * 2.83f, 0),
                        Basis.Identity, s * .27f);

                    Add("DWheel_4", Vector3.Zero,
                        new(6.1f, .31f, 6.1f), null, halo);

                    Add("HRelay", new(0, s * 3.61f, 0),
                        new(1.45f, .84f, .56f), null, halo);
                }

                break;

            case AscensionPath.Genetic:
            {
                Add("FHabitat_0", Vector3.Zero,
                    new(1.5f, 3.12f, 3.12f), Across);

                Add("CGreenhouse_3_0", new(0, 1.42f, 0),
                    new(3.65f, 1.21f, 2.4f));

                Add("DPump_0", new(0, -1.38f, 0),
                    new(1.66f, 1.12f, 1.66f));

                var wheel = Spin(new(0, 2.29f, 0), Basis.Identity, .20f);

                Add("DWheel_5", Vector3.Zero,
                    new(7.25f, .36f, 7.25f), null, wheel);
                break;
            }

            case AscensionPath.Digital:
            {
                Add("DTerminal", Vector3.Zero, new(5.25f, 1.58f, 4.1f));

                Add("DRails_0", new(0, .98f, 0),
                    new(.29f, 7.2f, .29f), Across);

                Add("DRails_0", new(0, 1.34f, 0),
                    new(.29f, 7.2f, .29f), Flat);

                var array = Spin(new(0, 1.58f, 0), Basis.Identity, .31f);

                Add("DDish", new(0, .62f, 0),
                    new(2.7f, 1.15f, 2.7f), null, array);

                Add("FMapping_0", new(0, -1.54f, 0),
                    new(1.3f, 1.38f, 1.9f));
                break;
            }

            case AscensionPath.Ecological:
            {
                Add("DHub", Vector3.Zero, new(3.75f, 1.38f, 3.75f));

                var garden = Spin(Vector3.Zero, Basis.Identity, .13f);

                for (int i = 0; i < 8; i++)
                {
                    Basis turn = new(Vector3.Up, i * Mathf.Tau / 8f);

                    Add("CGreenhouse_2_2", turn.Z * 2.12f,
                        new(1.56f, 1.04f, .92f), turn, garden);

                    Add("HCollector", turn.Z * 3.30f,
                        new(1.78f, 1.44f, .25f), turn * Flat, garden);
                }

                break;
            }

            default:
            {
                Add("DHub", Vector3.Zero, new(3.4f, 1.48f, 3.4f));

                var wheel = Spin(new(0, .98f, 0), Basis.Identity, .18f);

                Add("DWheel_6", Vector3.Zero,
                    new(6.75f, .35f, 6.75f), null, wheel);

                for (int i = 0; i < 4; i++)
                {
                    Basis turn = new(Vector3.Up, i * Mathf.Pi * .5f);

                    Add("DWing_4", turn.X * 4.71f,
                        new(2.53f, .22f, 1.34f), turn, wheel);
                }

                break;
            }
        }
    }

    private void SetDetail(int level)
    {
        if (level == detail)
            return;

        for (int i = 0; i < parts.Count; i++)
        {
            Part part = parts[i];
            part.Node.Mesh = part.Meshes[level];
        }

        detail = level;
    }

    internal void UpdateLod(Camera3D cam, float viewportHeight)
    {
        var view = new SandboxSpaceLod.View(cam, viewportHeight);
        float scale = SandboxSpaceLod.ScaleOf(GlobalBasis);
        float pixels = view.Pixels(GlobalPosition, diameter * scale);

        SetDetail(SandboxSpaceLod.Select(pixels, detail));
    }

    internal void Update(float dt, Camera3D cam, float viewportHeight)
    {
        for (int i = 0; i < rotors.Count; i++)
        {
            Rotor rotor = rotors[i];

            rotor.Angle = (rotor.Angle + rotor.Rate * dt) % Mathf.Tau;
            rotor.Node.Basis = new Basis(Vector3.Up, rotor.Angle);
        }

        UpdateLod(cam, viewportHeight);
    }
}

internal sealed partial class SandboxDysonRig : Node3D
{
    private const float ReferenceRadius = 8.7f;

    private sealed class Orbit(Node3D node, Basis plane, float speed)
    {
        internal readonly Node3D Node = node;
        internal readonly Basis Plane = plane;
        internal readonly float Speed = speed;
        internal float Angle;
        internal Transform3D Frame;
    }

    private sealed class Sector(
        Orbit orbit, MultiMesh batch, ArrayMesh[] meshes,
        Vector3 center, float diameter)
    {
        internal readonly Orbit Orbit = orbit;
        internal readonly MultiMesh Batch = batch;
        internal readonly ArrayMesh[] Meshes = meshes;
        internal readonly Vector3 Center = center;
        internal readonly float Diameter = diameter;
        internal int Detail;
    }

    private readonly Node3D assembly = new();
    private readonly List<Orbit> orbits = new(4);
    private readonly List<Sector> sectors = new(100);

    internal int Stage { get; private set; }
    internal float StarRadius { get; private set; }
    internal int Instances { get; private set; }
    internal int SectorCount => sectors.Count;

    internal static SandboxDysonRig Create(float starRadius, int dysonStage)
    {
        var rig = new SandboxDysonRig { Name = "DysonAssembly" };
        rig.AddChild(rig.assembly);
        rig.Configure(starRadius, dysonStage);
        return rig;
    }

    internal void Configure(float starRadius, int dysonStage)
    {
        if (!float.IsFinite(starRadius) || starRadius <= 0f)
            throw new ArgumentOutOfRangeException(nameof(starRadius));

        if (dysonStage is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(dysonStage));

        StarRadius = starRadius;
        assembly.Scale = Vector3.One * (starRadius / ReferenceRadius);

        if (Stage == dysonStage)
            return;

        Stage = dysonStage;

        for (int i = 0; i < orbits.Count; i++)
        {
            Node3D node = orbits[i].Node;
            assembly.RemoveChild(node);
            node.QueueFree();
        }

        orbits.Clear();
        sectors.Clear();
        Instances = 0;

        if (Stage == 5)
            Shell();
        else if (Stage > 0)
            Arrange();
    }

    private Orbit AddOrbit(Basis plane, float speed)
    {
        var node = new Node3D { Basis = plane };
        assembly.AddChild(node);

        var orbit = new Orbit(node, plane, speed);
        orbits.Add(orbit);
        return orbit;
    }

    private void Submit(
        Orbit orbit, string key, List<Transform3D> poses, float diameter)
    {
        if (poses.Count == 0)
            return;

        ArrayMesh[] meshes =
        [
            SpaceArt.Get(key, 0),
            SpaceArt.Get(key, 1),
            SpaceArt.Get(key, 2)
        ];

        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = meshes[0],
            InstanceCount = poses.Count
        };

        Vector3 center = Vector3.Zero;

        for (int i = 0; i < poses.Count; i++)
        {
            batch.SetInstanceTransform(i, poses[i]);
            center += poses[i].Origin;
        }

        var item = new MultiMeshInstance3D
        {
            Multimesh = batch,
            MaterialOverride = SandboxSpaceFinish.DysonMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        orbit.Node.AddChild(item);

        sectors.Add(new Sector(
            orbit, batch, meshes, center / poses.Count, diameter));

        Instances += poses.Count;
    }

    private void Arrange()
    {
        ReadOnlySpan<float> pitch = [.43f, .93f, .69f, 1.16f];
        ReadOnlySpan<float> roll = [-.24f, .29f, -.58f, .08f];
        ReadOnlySpan<int> swarmRows = [1, 3, 3, 3];

        int families = Stage == 4 ? 4 : 1;

        for (int n = 0; n < families; n++)
        {
            float radius = Stage == 4 ? 14.2f + n * 2.65f : 17.2f;

            Basis plane = new Basis(Vector3.Back, roll[n])
                * new Basis(Vector3.Right, pitch[n]);

            if (Stage == 1)
                plane *= new Basis(Vector3.Up, 1.12f);

            float speed = .044f * MathF.Pow(17.2f / radius, 1.5f);
            Orbit orbit = AddOrbit(plane, speed);

            int rows = Stage switch
            {
                1 => 1,
                2 => 1,
                3 => 3,
                _ => swarmRows[n]
            };

            int count = (int)(Mathf.Tau * radius / 2.12f);

            int first = Stage switch
            {
                1 => -2,
                2 => -8,
                _ => -count / 2
            };

            int last = Stage switch
            {
                1 => 3,
                2 => 9,
                _ => first + count
            };

            for (int start = first; start < last; start += 8)
            {
                var plates = new List<Transform3D>(24);
                var beacons = new List<Transform3D>(4);

                for (int i = start; i < Math.Min(start + 8, last); i++)
                {
                    int slot = (i + count) % count;
                    Basis bearing = new(Vector3.Up, i * Mathf.Tau / count);

                    for (int j = -rows / 2; j <= rows / 2; j++)
                    {
                        int offset = (slot + 7 * n) % count;

                        bool gap = Stage switch
                        {
                            3 => offset % 17 == 8 ||
                                (j != 0 && (offset + 3 * j + 31) % 13 == 0),

                            4 => offset % 23 is 8 or 9 ||
                                (offset + 3 * j + n + 31) % 31 == 0,

                            _ => false
                        };

                        if (gap && i != 0)
                            continue;

                        Basis local = bearing *
                            new Basis(Vector3.Right, -j * 1.36f / radius);

                        var pose = new Transform3D(local, local.Z * radius);

                        bool relay = j == 0 &&
                            (i == 0 || (Stage >= 2 && slot % 7 == 0));

                        if (relay)
                            beacons.Add(pose);
                        else
                            plates.Add(pose);
                    }
                }

                Submit(orbit, "HCollector", plates, 2.0f);
                Submit(orbit, "HRelay", beacons, 2.0f);
            }
        }
    }

    private void Shell()
    {
        const float radius = 18f;

        var orbit = AddOrbit(
            new Basis(Vector3.Back, -.29f) *
            new Basis(Vector3.Right, .12f), .016f);

        for (int band = 0; band < 8; band++)
        {
            string key = "HShell" + band;

            for (int sign = -1; sign <= 1; sign += 2)
            for (int start = -18; start < 18; start += 6)
            {
                var tiles = new List<Transform3D>(6);

                for (int i = start; i < start + 6; i++)
                {
                    int aperture = band switch
                    {
                        0 => 3,
                        1 => 2,
                        2 => 2,
                        3 => 1,
                        _ => -1
                    };

                    bool gap =
                        Math.Abs(i + (sign < 0 ? 1 : 0)) <= aperture ||
                        (i is -13 or -12 && band < 5) ||
                        (i is 9 or 10 && band is 3 or 4 or 5) ||
                        (band == 6 && (i + 18) % 8 == 0);

                    if (gap)
                        continue;

                    Basis local = new Basis(Vector3.Up, i * Mathf.Tau / 36f)
                        * new Basis(Vector3.Right,
                            -sign * (band + .5f) * Mathf.Pi / 18f);

                    if (sign < 0)
                        local *= new Basis(Vector3.Back, Mathf.Pi);

                    tiles.Add(new Transform3D(local, local.Z * radius));
                }

                Submit(orbit, key, tiles, 3.14f);
            }
        }
    }

    internal void Update(float dt, Camera3D cam, float viewportHeight)
    {
        if (Stage == 0)
            return;

        var view = new SandboxSpaceLod.View(cam, viewportHeight);
        Transform3D world = assembly.GlobalTransform;
        float scale = SandboxSpaceLod.ScaleOf(world.Basis);

        for (int i = 0; i < orbits.Count; i++)
        {
            Orbit orbit = orbits[i];

            orbit.Angle = (orbit.Angle + orbit.Speed * dt) % Mathf.Tau;

            Basis basis = orbit.Plane *
                new Basis(Vector3.Up, orbit.Angle);

            orbit.Node.Basis = basis;

            orbit.Frame = world *
                new Transform3D(basis, Vector3.Zero);
        }

        for (int i = 0; i < sectors.Count; i++)
        {
            Sector sector = sectors[i];
            Vector3 center = sector.Orbit.Frame * sector.Center;

            float pixels = view.Pixels(center, sector.Diameter * scale);
            int level = SandboxSpaceLod.Select(pixels, sector.Detail);

            if (level == sector.Detail)
                continue;

            sector.Batch.Mesh = sector.Meshes[level];
            sector.Detail = level;
        }
    }
}
