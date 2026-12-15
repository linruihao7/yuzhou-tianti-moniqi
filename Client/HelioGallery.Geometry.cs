using System;
using System.Collections.Generic;
using Godot;

internal partial class HelioGallery
{
    // The positions and missing addresses belong to this self-contained
    // exhibit. Each orbit moves a single parent, never all its panels.
    private sealed class Orbit(Node3D node, Basis plane, float speed)
    {
        internal readonly Node3D Node = node;
        internal readonly Basis Plane = plane;
        internal readonly float Speed = speed;
        internal Transform3D Frame;
    }

    private sealed class Sector(Orbit orbit, string key, MultiMesh batch, Vector3 center, float diameter)
    {
        internal readonly Orbit Orbit = orbit;
        internal readonly string Key = key;
        internal readonly MultiMesh Batch = batch;
        internal readonly Vector3 Center = center;
        internal readonly float Diameter = diameter;
        internal int Detail = -1;
    }

    private readonly List<Orbit> _orbits = new();
    private readonly List<Sector> _sectors = new();
    private readonly int[] _counts = new int[3];
    private Orbit _lead = null!;
    private Transform3D _mount;
    private Sector _subject = null!;
    private float _extent;
    private int _vacancies;
    private readonly Node3D _assembly = new() { Name = "Heliostats" };

    private Orbit AddOrbit(Basis plane, float speed)
    {
        var orbit = new Orbit(new Node3D(), plane, speed);
        _assembly.AddChild(orbit.Node);
        _orbits.Add(orbit);
        return orbit;
    }

    private void Submit(Orbit orbit, string key, List<Transform3D> poses, bool lead)
    {
        if (poses.Count == 0) return;
        var batch = new MultiMesh {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            InstanceCount = poses.Count
        };
        Vector3 center = Vector3.Zero;
        for (int i = 0; i < poses.Count; i++)
        {
            batch.SetInstanceTransform(i, poses[i]);
            center += poses[i].Origin;
        }
        var item = new MultiMeshInstance3D {
            Multimesh = batch, MaterialOverride = _alloy,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        orbit.Node.AddChild(item);
        var group = new Sector(orbit, key, batch, center / poses.Count, Stage == 5 ? 3.14f : 2);
        _sectors.Add(group);
        if (lead)
        {
            _lead = orbit;
            _mount = poses[0];
            _subject = group;
        }
        Instances += poses.Count;
    }

    private void Arrange()
    {
        foreach (var orbit in _orbits)
        {
            _assembly.RemoveChild(orbit.Node);
            orbit.Node.QueueFree();
        }
        _orbits.Clear();
        _sectors.Clear();
        Instances = _vacancies = 0;
        if (Stage == 5)
        {
            Shell();
            return;
        }
        // Radially separated orbital families. The outer service orbit has
        // room for a camera between its wings and the next inner belt.
        int families = Stage switch { 3 => 3, 4 => 7, _ => 1 };
        ReadOnlySpan<int> rows = Stage switch {
            0 => [1], 1 => [1], 2 => [3], 3 => [1, 3, 1], _ => [1, 3, 5, 3, 5, 3, 3]
        };
        ReadOnlySpan<float> pitch = [.43f, .93f, .69f, 1.16f, -.67f, 1.01f, .37f];
        ReadOnlySpan<float> roll = [-.24f, .29f, -.58f, .08f, -.11f, -.86f, .47f];
        for (int n = 0; n < families; n++)
        {
            float radius = families == 1 ? 17.2f : 14.2f + n * 2.12f + (n == families - 1 ? 2.38f : 0);
            float tilt = Stage == 0 ? .05f : pitch[n];
            var plane = new Basis(Vector3.Back, Stage == 0 ? 0 : roll[n]) * new Basis(Vector3.Right, tilt);
            if (Stage == 1) plane *= new Basis(Vector3.Up, 1.12f);
            var orbit = AddOrbit(plane, .044f * MathF.Pow(17.2f / radius, 1.5f));
            _extent = radius;
            int count = (int)(Mathf.Tau * radius / 2.12f);
            int first = Stage switch { 0 => 0, 1 => -7, _ => -count / 2 };
            int last = Stage switch { 0 => 1, 1 => 8, _ => first + count };
            for (int start = first; start < last; start += 9)
            {
                List<Transform3D> plates = new(), beacons = new();
                bool lead = false;
                for (int i = start; i < Math.Min(start + 9, last); i++)
                {
                    int slot = (i + count) % count;
                    var bearing = new Basis(Vector3.Up, i * Mathf.Tau / count);
                    for (int j = -rows[n] / 2; j <= rows[n] / 2; j++)
                    {
                        int offset = (slot + 7*n + count) % count;
                        // Leave a through-cut every third sector, plus a few
                        // unfilled staggered berths on either side of the cut.
                        bool gap = offset % 23 is 8 or 9 || (offset + 3*j + n + 7) % 31 == 0;
                        if (Stage == 3) gap |= offset % 13 is 2 or 3 or 4 or 5;
                        if (Stage > 1 && gap && i != 0) { _vacancies++; continue; }
                        Basis local = bearing * new Basis(Vector3.Right, -j * 1.36f / radius);
                        var pose = new Transform3D(local, local.Z * radius);
                        if (i == 0 && j == 0 && n == families - 1)
                        {
                            lead = true;
                            beacons.Insert(0, pose);
                        }
                        else if (j == 0 && slot % 7 == 0) beacons.Add(pose);
                        else plates.Add(pose);
                    }
                }
                Submit(orbit, "HCollector", plates, false);
                Submit(orbit, "HRelay", beacons, lead);
            }
        }
    }

    private void Shell()
    {
        // Curved sectors share their true spherical edge coordinates. Leave
        // both polar ports and an irregular view into the inner lining open.
        _extent = 18;
        var orbit = AddOrbit(new Basis(Vector3.Back, -.29f) * new Basis(Vector3.Right, .12f), .016f);
        for (int b = 0; b < 8; b++)
        for (int sign = -1; sign <= 1; sign += 2)
        for (int start = -18; start < 18; start += 6)
        {
            var tiles = new List<Transform3D>();
            bool lead = false;
            for (int i = start; i < start + 6; i++)
            {
                int aperture = b switch { 0 => 3, 1 => 2, 2 => 2, 3 => 1, _ => -1 };
                bool gap = Math.Abs(i + (sign < 0 ? 1 : 0)) <= aperture
                    || (i is -13 or -12 && b < 5) || (i is 9 or 10 && b is 3 or 4 or 5)
                    || (b == 6 && (i + 18) % 8 == 0);
                if (gap) { _vacancies++; continue; }
                var local = new Basis(Vector3.Up, i * Mathf.Tau / 36)
                    * new Basis(Vector3.Right, -sign * (b + .5f) * Mathf.Pi / 18);
                if (sign < 0) local *= new Basis(Vector3.Back, Mathf.Pi);
                var pose = new Transform3D(local, local.Z * _extent);
                if (i == 4 && b == 0 && sign == 1)
                {
                    lead = true;
                    tiles.Insert(0, pose);
                }
                else tiles.Add(pose);
            }
            Submit(orbit, "HShell" + b, tiles, lead);
        }
    }

    // Native pixels, with hysteresis. A sector uploads its transform buffer
    // once. Changes of detail only swap its shared three-dimensional mesh.
    private void Detail(Vector3 eye)
    {
        float focal = _view.Size.Y / (2 * Mathf.Tan(Mathf.DegToRad(_camera.Fov) * .5f));
        Array.Clear(_counts);
        foreach (var group in _sectors)
        {
            Vector3 p = group == _subject ? _lead.Frame * _mount.Origin : group.Orbit.Frame * group.Center;
            float pixels = group.Diameter * focal / Math.Max(.01f, eye.DistanceTo(p));
            int level = pixels >= (group.Detail == 2 ? 150 : 182) ? 2
                : pixels >= (group.Detail >= 1 ? 29 : 36) ? 1 : 0;
            if (level != group.Detail)
            {
                group.Batch.Mesh = SpaceArt.Get(group.Key, level);
                group.Detail = level;
            }
            _counts[level]++;
        }
    }
}
