using Godot;
using System.Collections.Generic;

internal sealed partial class OrbitalModels
{
    // All closed primitives are emitted with outward normals and clockwise faces.
    // A winding profile can also describe apertures, dishes and hollow bells.
    private sealed partial class Geometry(int level)
    {
        private static readonly Color Enamel = new("e1e7e3"), Ivory = new("fff4da"),
            Slate = new("344455"), Dark = new("152032"), Black = new("0c1721"),
            Alloy = new("9faeb9", .75f), Rib = new("607388", .75f),
            Copper = new("c46c31", .75f), Foil = new("f2b54a", .75f),
            Teal = new("16838b"), Orange = new("e96632"), Yellow = new("ffbd52"),
            Glass = new("135374", .5f), Lens = new("2998bc", .5f),
            Solar = new("1b3e81", .5f), SolarB = new("28559a", .5f),
            Grid = new("7cb0d2", .75f), Amber = new("ff9b47", .22f),
            Ice = new("a6faff", .22f), Red = new("ff4922", .22f);

        private bool Fine => level == 2;
        private bool Mid => level != 0;
        private int Sides => Fine ? 40 : Mid ? 20 : 10;
        private int Small => Fine ? 20 : Mid ? 12 : 8;
        private static readonly Basis AlongX = new(Vector3.Back, -Mathf.Pi / 2),
            AlongZ = new(Vector3.Right, Mathf.Pi / 2);

        private readonly List<Vector3> _positions = new(), _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _indices = new();
        internal ArrayMesh Finish()
        {
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = _positions.ToArray();
            data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            data[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            return mesh;
        }

        private void Put(Vector3 p, Vector3 normal, Color tint)
        {
            _positions.Add(p);
            _normals.Add(normal);
            _colors.Add(tint);
        }
        private void Triangle(int a, int b, int c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }
        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color tint)
        {
            int i = _positions.Count;
            Put(a, normal, tint);
            Put(b, normal, tint);
            Put(c, normal, tint);
            Put(d, normal, tint);
            if ((b - a).Cross(c - a).Dot(normal) > 0)
            {
                Triangle(i, i + 2, i + 1);
                Triangle(i, i + 3, i + 2);
            }
            else
            {
                Triangle(i, i + 1, i + 2);
                Triangle(i, i + 2, i + 3);
            }
        }

        private void Box(Vector3 centre, Vector3 size, Color tint, Basis? frame = null)
        {
            var basis = frame ?? Basis.Identity;
            var x = basis.X * (.5f * size.X);
            var y = basis.Y * (.5f * size.Y);
            var z = basis.Z * (.5f * size.Z);
            void Side(Vector3 n, Vector3 a, Vector3 b)
            {
                var p = centre + n;
                Face(p-a-b, p+a-b, p+a+b, p-a+b, n.Normalized(), tint);
            }
            Side(x,y,z); Side(-x,y,z);
            Side(y,x,z); Side(-y,x,z);
            Side(z,x,y); Side(-z,x,y);
        }

        private void Beam(Vector3 a, Vector3 b, float breadth, Color tint)
        {
            var unit = (b - a).Normalized();
            var axis = Mathf.Abs(unit.Y) < .91f ? Vector3.Up : Vector3.Back;
            var other = axis.Cross(unit).Normalized();
            Box(.5f * (a + b), new(a.DistanceTo(b), breadth, breadth), tint,
                new Basis(unit, other, unit.Cross(other)));
        }

        private static Vector3 Polar(float angle) => new(Mathf.Sin(angle), 0, Mathf.Cos(angle));

        // Sweep a meridian segment about local Y. Travel upwards on the outside,
        // downwards on the inside. Caps use a zero radius and a single triangle.
        private void Sweep(float y0, float r0, float y1, float r1, Color tint, int count,
            Vector3 origin = default, Basis? frame = null, int half = 0)
        {
            var axes = frame ?? Basis.Identity;
            float angle = half == 0 ? Mathf.Tau : Mathf.Pi;
            float start = half < 0 ? Mathf.Pi : 0;
            var a = origin + axes.Y * y0;
            var b = origin + axes.Y * y1;
            int first = _positions.Count;
            for (int k = 0; k <= count; ++k)
            {
                var radial = axes * Polar(start + angle * k / count);
                var normal = (radial * (y1 - y0) + axes.Y * (r0 - r1)).Normalized();
                Put(a + radial * r0, normal, tint);
                Put(b + radial * r1, normal, tint);
                if (k == count) break;
                int i = first + 2*k;
                if (r0 > 0) Triangle(i, i+1, i+2);
                if (r1 > 0) Triangle(i+1, i+3, i+2);
            }
        }

        private void Drum(float y0, float y1, float r0, float r1, Color tint,
            Vector3 origin = default, Basis? frame = null, int count = 0)
        {
            if (count == 0) count = Small;
            Sweep(y0, r0, y1, r1, tint, count, origin, frame);
            Sweep(y0, 0, y0, r0, tint, count, origin, frame);
            Sweep(y1, r1, y1, 0, tint, count, origin, frame);
        }

        private void Ring(float y0, float y1, float inner, float outer, Color tint,
            Vector3 origin = default, Basis? frame = null, int count = 0)
        {
            if (count == 0) count = Small;
            Sweep(y0, outer, y1, outer, tint, count, origin, frame);
            Sweep(y1, inner, y0, inner, tint, count, origin, frame);
            Sweep(y0, inner, y0, outer, tint, count, origin, frame);
            Sweep(y1, outer, y1, inner, tint, count, origin, frame);
        }
    }
}
