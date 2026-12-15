using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

// One local metre is 0.1 model unit. +Z faces the original visiting berth.
// Only the owner moves Root or advances the clock. No path here mutates the ledger.
internal sealed partial class StationKit
{
    internal enum Form
    {
        Keel, Hatch, Hull, Rails, Wing, Instrument, Repair, Breach, Latches,
        Ship, Crates, Robot, Boom, Elbow, Hand, Suit, Sleeve, Bearing, Rotor, Yard, District
    }

    internal Node3D Root { get; }
    internal float Span { get; private set; } = 5.2f;
    internal int Style { get; }
    internal int Lod => _lod;
    internal int VisibleParts => _count;
    internal static int ShipId(int tripId) => 1000 + tripId;
    internal static int WorkerId(int personId) => -1 - personId;
    internal static long Seed(long world, long civ, long station, long year)
    {
        static ulong Mix(ulong h, long n)
        {
            ulong a = (h ^ (ulong)n) * 0x9e3779b97f4a7c15UL;
            a = (a ^ (a >> 29)) * 0xbf58476d1ce4e5b9UL;
            return a ^ (a >> 32);
        }
        return (long)Mix(Mix(Mix(Mix(17,world),civ),station),year);
    }

    private static readonly Basis ToPort = new(Vector3.Right, Mathf.Pi/2);
    private static readonly Basis ToRight = new(Vector3.Back, -Mathf.Pi/2);
    private static readonly Basis Reverse = new(Vector3.Up, Mathf.Pi);
    private static readonly Vector3[] Docks = [new(0,0,1.58f),new(0,0,-3.72f)];
    // The mounting datum is the contact face, not the centre of a pressure vessel.
    private static readonly Transform3D[] Seats =
    [
        new(ToPort, new(0,0,-1.92f)),
        new(ToRight.Transposed(), new(-.73f,0,0)),
        new(ToRight, new(.73f,0,0)),
        new(Basis.Identity, new(0,.73f,0)),
        new(new Basis(Vector3.Right,Mathf.Pi), new(0,-.73f,0)),
        new(ToPort.Transposed(), new(0,0,-1.92f)),
        new(ToRight,new(.73f,0,-1.4f))
    ];
    private readonly Dictionary<int,Vector3> _anchors = new();
    private readonly Dictionary<(Form Form,int Variant,int Detail),ArrayMesh> _shapes = new();
    private readonly Dictionary<ArrayMesh,ArrayMesh> _wires = new();
    private readonly List<Piece> _pieces = new();
    private readonly int _marks;
    private int _count, _lod = 2, _mode;
    private sealed class Piece(MeshInstance3D node)
    {
        internal readonly MeshInstance3D Node = node;
        internal int Id, Variant;
        internal Form Form;
        internal bool Powered;
        internal Transform3D Pose;
        internal ArrayMesh? Mesh;
    }

    // The opacity channel is a finish code. Only powered windows and signal lights
    // emit. Opaque, depth-writing optics keep hulls and trusses mutually occluding.
    private readonly ShaderMaterial[] _materials = new ShaderMaterial[2];
    private const string Surface = """
        shader_type spatial;
        render_mode cull_back;
        uniform bool powered;
        uniform int inspection = 0;
        """ + SpaceFinish.Surface + """
        void vertex() { coat_point=VERTEX;coat_axis=NORMAL; }
        void fragment() {
            vec3 paint = COLOR.rgb;
            if (!OUTPUT_IS_SRGB) paint = pow(paint, vec3(2.2));
            bool metal = COLOR.a > 0.60 && COLOR.a < 0.90;
            bool lamp = COLOR.a < 0.3;
            if (lamp && !powered) paint = vec3(0.035,0.062,0.085);
            ALBEDO = inspection == 3 ? vec3(0.63) : paint;
            METALLIC = inspection == 3 ? 0.0 : (metal ? 0.47 : 0.06);
            ROUGHNESS = inspection == 3 ? 0.74 : (metal ? 0.36 : (COLOR.a < 0.6 ? 0.19 : 0.61));
            if (inspection == 0) coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
            if (inspection == 0 && lamp && powered) EMISSION = paint * 0.86;
            if (inspection == 1 || inspection == 2) {
                ALBEDO = vec3(0.0);
                METALLIC = 0.0;
                SPECULAR = 0.0;
                if (inspection == 1) {
                    float z = max(0.0, -VERTEX.z);
                    EMISSION = vec3(1.0/(1.0+z*0.12));
                } else {
                    vec3 e = smoothstep(vec3(0.0), max(fwidth(COLOR.rgb), vec3(0.000001)) * 0.91, COLOR.rgb);
                    EMISSION = mix(vec3(0.66,0.91,0.98),vec3(0.014,0.035,0.07), min(e.x,min(e.y,e.z)));
                }
            }
        }
        """;

    internal StationKit(Node3D parent, int style, long seed)
    {
        Style = (int)((uint)style % 6);
        _marks = (int)((ulong)seed & 0x7fffffff);
        Root = new Node3D { Name = "OrbitalWorks" };
        parent.AddChild(Root);
        var shader = new Shader { Code = Surface };
        for (int i=0;i<2;i++)
        {
            _materials[i] = SpaceFinish.Bind(new ShaderMaterial { Shader = shader });
            _materials[i].SetShaderParameter("powered",i!=0);
        }
    }

    internal bool Has(int id) => _anchors.ContainsKey(id);
    internal Vector3 Anchor(int id) => Root.GlobalTransform * _anchors.GetValueOrDefault(id);
    internal Vector3 Berth(int index) => Root.GlobalTransform * Docks[index];
    internal Transform3D Interface(int slot) => Root.GlobalTransform * Seats[slot];

    internal void Detail(float projectedDiameter)
    {
        int d = _lod;
        if (d == 2 && projectedDiameter < 136) d--;
        if (d == 1 && projectedDiameter < 27.2f) d--;
        if (d == 0 && projectedDiameter > 36.8f) d++;
        if (d == 1 && projectedDiameter > 184) d++;
        if (_lod == d) return;
        _lod = d;
        for (int i=0;i<_count;i++) Refit(_pieces[i]);
    }

    internal void Diagnostics(int mode)
    {
        if (mode < 0 || mode > 3) throw new ArgumentOutOfRangeException(nameof(mode));
        if (_mode == mode) return;
        _mode = mode;
        foreach (var m in _materials) m.SetShaderParameter("inspection",mode);
        for (int i=0;i<_count;i++) Refit(_pieces[i]);
    }

    private void Refit(Piece piece)
    {
        var key = (piece.Form,piece.Variant,_lod);
        if (!_shapes.TryGetValue(key,out var shape))
            _shapes.Add(key,shape = OrbitalModels.StationMesh(piece.Form,Style,piece.Variant,_marks,_lod));
        piece.Mesh = shape;
        if (_mode == 2 && !_wires.TryGetValue(shape,out var wire))
            _wires.Add(shape,OrbitalModels.StationWire(shape));
        piece.Node.Mesh = _mode == 2 ? _wires[shape] : shape;
    }

    // Reuse slots even for different trip numbers, to bound node and geometry
    // counts by simultaneous traffic. Picks follow this frame's manifest IDs.
    private void Put(int id, Form form, Transform3D pose, bool on=false, int variant=0)
    {
        if (_pieces.Count == _count)
        {
            var node = new MeshInstance3D
            {
                Name = "Unit"+_count, CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            };
            Root.AddChild(node);
            _pieces.Add(new(node));
        }
        var p = _pieces[_count++];
        p.Id = id;
        if (p.Mesh == null || p.Powered != on)
        {
            p.Powered = on;
            p.Node.MaterialOverride = _materials[on ? 1 : 0];
        }
        if (p.Mesh == null || p.Form != form || p.Variant != variant)
        {
            p.Form = form;
            p.Variant = variant;
            Refit(p);
        }
        if (p.Pose != pose) p.Node.Transform = p.Pose = pose;
        if (!p.Node.Visible) p.Node.Visible = true;
    }

    private void Begin()
    {
        _anchors.Clear();
        _count = 0;
    }
    private void Finish()
    {
        for (int i=_count;i<_pieces.Count && _pieces[i].Node.Visible;i++) _pieces[i].Node.Visible = false;
    }

    internal float Pick(Vector3 origin, Vector3 direction, out int id)
    {
        float nearest = float.PositiveInfinity;
        id = int.MinValue;
        if (!Root.IsVisibleInTree() || direction.IsZeroApprox()) return nearest;
        Transform3D inv = Root.GlobalTransform.AffineInverse();
        Vector3 o = inv*origin, d = inv.Basis*direction.Normalized();
        for (int i=0;i<_count;i++)
        {
            var p = _pieces[i];
            var local = p.Pose.AffineInverse();
            float distance = OrbitalModels.StationHit(p.Mesh!,local*o,local.Basis*d);
            if (distance < nearest)
            {
                nearest = distance;
                id = p.Id;
            }
        }
        return nearest;
    }
}
