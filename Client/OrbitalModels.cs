using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// All transforms below are local mechanical joints. Only the caller moves the six
// entity roots or changes simulation time, visibility, lighting and camera.
internal sealed partial class OrbitalModels
{
    internal Node3D Pad { get; }
    internal Node3D Truck { get; }
    internal Node3D Booster { get; }
    internal Node3D Upper { get; }
    internal Node3D Fairing { get; }
    internal Node3D Satellite { get; }

    private readonly MeshInstance3D _load, _motor, _vacuum, _camera, _yokes;
    private readonly MeshInstance3D[] _shells = new MeshInstance3D[2];
    private readonly MeshInstance3D[,] _wings = new MeshInstance3D[2, 4];
    private readonly MeshInstance3D[] _wheels = new MeshInstance3D[3];

    // One opaque material shared across the complete set. Vertex alpha codes
    // paint, metal, optical glass or a small powered lamp. It never blends.
    private readonly ShaderMaterial _finish = SpaceFinish.Bind(new ShaderMaterial { Shader = new Shader { Code = """
        shader_type spatial;
        render_mode cull_back;
        """ + SpaceFinish.Surface + """
        void vertex() { coat_point=VERTEX;coat_axis=NORMAL; }
        void fragment() {
            vec3 paint = COLOR.rgb;
            if (!OUTPUT_IS_SRGB) paint = pow(paint, vec3(2.2));
            ALBEDO = paint;
            METALLIC = COLOR.a > 0.6 && COLOR.a < 0.9 ? 0.38 : 0.05;
            ROUGHNESS = COLOR.a < 0.6 ? 0.21 : (COLOR.a < 0.9 ? 0.38 : 0.63);
            coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
            if (COLOR.a < 0.3) EMISSION = paint * 0.85;
        }
        """ } });
    private readonly ShaderMaterial _exhaust = new() { Shader = new Shader { Code = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, cull_back;
        varying float axial;
        void vertex() { axial = max(0.0, -VERTEX.y); }
        void fragment() {
            float t = clamp(axial * 0.63, 0.0, 1.0);
            float face = abs(dot(normalize(NORMAL), normalize(VIEW)));
            ALBEDO = mix(vec3(0.94,0.98,1.0), vec3(0.14,0.48,1.0), sqrt(t));
            ALPHA = (1.0 - t) * (0.24 + 0.58 * face);
        }
        """ } };

    // Resolve a level on first use. A newly discovered object in the chart
    // need not allocate its two larger meshes just to draw the first frame.
    private sealed class LevelSet(Func<int,ArrayMesh> create)
    {
        private readonly ArrayMesh?[] _cache = new ArrayMesh?[3];
        internal ArrayMesh this[int level] => _cache[level] ??= create(level);
    }

    private sealed class Assembly
    {
        internal int Level = 2;
        internal readonly List<(MeshInstance3D Part, LevelSet Levels)> Parts = new();
    }
    private readonly Dictionary<Node3D, Assembly> _assemblies = new();
    private static readonly ConditionalWeakTable<Mesh, Vector3[]> Faces = new();

    internal OrbitalModels(Node3D root)
    {
        Node3D Mount(string name)
        {
            var unit = new Node3D { Name = name };
            root.AddChild(unit);
            _assemblies.Add(unit, new());
            return unit;
        }
        Pad = Mount("LaunchSite");
        Truck = Mount("Transport");
        Booster = Mount("FirstStage");
        Upper = Mount("UpperStage");
        Fairing = Mount("PayloadFairing");
        Satellite = Mount("WeatherSatellite");

        Part(Pad, "Gantry", m => m.LaunchSite());
        Part(Truck, "Chassis", m => m.Chassis());
        _load = Part(Truck, "Manifest", m => m.Container());
        var axle = Bake(m => m.Axle());
        for (int i = 0; i < 3; ++i)
        {
            _wheels[i] = Part(Truck, $"Axle{i}", axle);
            _wheels[i].Position = new(i == 2 ? .39f : -.44f + i * .253f, TyreRadius, 0);
        }

        Part(Booster, "Booster", m => m.StageOne());
        Part(Upper, "BusAndCradle", m => m.StageTwo());
        _motor = Part(Booster, "Exhaust", Bake(m => m.Plume(false)), true);
        _vacuum = Part(Upper, "Exhaust", Bake(m => m.Plume(true)), true);
        Part(Satellite, "BusAndDish", m => m.Spacecraft());
        _yokes = Part(Satellite, "ArrayDrives", m => m.Drives());
        _camera = Part(Satellite, "Imager", m => m.Imager());
        for (int side = 0; side < 2; ++side)
        {
            int sign = side * 2 - 1;
            _shells[side] = Part(Fairing, $"Shell{side}", m => m.HalfShell(sign));
            // Even and odd leaves have their hinge pins on opposite faces.
            var even = Bake(m => m.ArrayLeaf(sign, 1));
            var odd = Bake(m => m.ArrayLeaf(sign, -1));
            for (int k = 0; k < 4; ++k)
                _wings[side,k] = Part(Satellite, $"Array{side}Leaf{k}", (k & 1) == 0 ? even : odd);
        }
        Animate(0, 0, 0, false, false, false);
        UpperThrust(false, false);
    }

    private static LevelSet Bake(Action<Geometry> build) => new(level =>
    {
        var mesh = new Geometry(level);
        build(mesh);
        return mesh.Finish();
    });
    private MeshInstance3D Part(Node3D unit, string name, Action<Geometry> build) =>
        Part(unit, name, Bake(build));

    private MeshInstance3D Part(Node3D unit, string name, LevelSet levels, bool exhaust = false)
    {
        var part = new MeshInstance3D
        {
            Mesh = levels[_assemblies[unit].Level], Name = name, MaterialOverride = exhaust ? _exhaust : _finish,
            CastShadow = exhaust ? GeometryInstance3D.ShadowCastingSetting.Off :
                GeometryInstance3D.ShadowCastingSetting.On
        };
        unit.AddChild(part);
        _assemblies[unit].Parts.Add((part, levels));
        return part;
    }

    internal void Detail(Node3D root, float projectedDiameter)
    {
        var unit = _assemblies[root];
        int level = unit.Level;
        if (level == 2 && projectedDiameter < 160 * .85f) --level;
        if (level == 1 && projectedDiameter < 32 * .85f) --level;
        if (level == 0 && projectedDiameter > 32 * 1.15f) ++level;
        if (level == 1 && projectedDiameter > 160 * 1.15f) ++level;
        if (level == unit.Level) return;
        unit.Level = level;
        ApplyMeshes(unit);
    }

    private const float TyreRadius = .114f, WingRoot = .253f, LeafSpan = .4f, PinOffset = .016f;
    internal void Animate(float deployment, float solarAngle, float fairingGap, bool thrust, bool reduced, bool loaded)
    {
        _load.Visible = loaded;
        Exhaust(_motor, thrust, reduced);
        // Evaluate absolute poses even while paused or scrubbing backwards.
        foreach (var wheel in _wheels)
            wheel.Rotation = new(0, 0, -Truck.Position.X / TyreRadius);

        float opened = Mathf.Clamp(fairingGap, 0, 1);
        float spread = Mathf.SmoothStep(0, 1, Mathf.Clamp(deployment, 0, 1));
        float fold = (1 - spread) * Mathf.Pi * .5f;
        float pitch = LeafSpan * Mathf.Cos(fold) + 2 * PinOffset * Mathf.Sin(fold);
        float rise = LeafSpan * Mathf.Sin(fold) - 2 * PinOffset * Mathf.Cos(fold);
        var roll = new Basis(Vector3.Right, solarAngle * spread);
        _yokes.Basis = roll;
        _camera.Rotation = new(0, spread * .74f, 0);
        for (int side = 0; side < 2; ++side)
        {
            int sign = side * 2 - 1;
            _shells[side].Transform = new(new Basis(Vector3.Back, -sign * opened * .51f),
                new(sign * opened * 1.62f, -.56f * opened * opened, 0));
            for (int k = 0; k < 4; ++k)
            {
                int zig = (k & 1) == 0 ? 1 : -1;
                var centre = new Vector3(sign * (WingRoot + (k + .5f) * pitch), PinOffset + .5f * rise, 0);
                _wings[side,k].Transform = new(roll * new Basis(Vector3.Back, sign * zig * fold), roll * centre);
            }
        }
    }

    private static void Exhaust(Node3D nozzle, bool on, bool reduced)
    {
        nozzle.Visible = on;
        nozzle.Scale = reduced ? new(.86f, .36f, .86f) : Vector3.One;
    }
    internal void UpperThrust(bool on, bool reduced) => Exhaust(_vacuum, on, reduced);

    // Nearest visible world-space triangle, never the whole root's bounding box.
    // Keep the inverse-transformed ray unnormalised to preserve world distances
    // even if the caller scales an assembly to fit the observation view.
    internal static float Hit(Node3D root, Vector3 rayOrigin, Vector3 rayDirection)
    {
        float best = float.PositiveInfinity;
        if (!root.IsVisibleInTree() || rayDirection.IsZeroApprox()) return best;
        var direction = rayDirection.Normalized();
        foreach (var node in root.GetChildren())
        {
            if (node is not MeshInstance3D { Visible: true, Mesh: { } mesh } part ||
                part.Name == "Exhaust") continue;
            var inverse = part.GlobalTransform.AffineInverse();
            var origin = inverse * rayOrigin;
            var ray = inverse.Basis * direction;
            var box = mesh.GetAabb();
            var offset = box.GetCenter() - origin;
            float nearest = Mathf.Max(0, offset.Dot(ray) / ray.LengthSquared());
            if ((offset - nearest * ray).LengthSquared() > box.Size.LengthSquared() * .25f) continue;
            var vertices = Faces.GetValue(mesh, static m => m.GetFaces());
            for (int i = 0; i < vertices.Length; i += 3)
            {
                var a = vertices[i];
                var u = vertices[i + 1] - a;
                var v = vertices[i + 2] - a;
                var p = ray.Cross(v);
                float det = u.Dot(p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                var diff = origin - a;
                float x = diff.Dot(p) / det;
                if (x < 0 || x > 1) continue;
                var q = diff.Cross(u);
                float y = ray.Dot(q) / det;
                if (y < 0 || x + y > 1) continue;
                float t = v.Dot(q) / det;
                if (t >= 0 && t < best) best = t;
            }
        }
        return best;
    }
}
