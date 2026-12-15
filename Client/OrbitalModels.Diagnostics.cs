using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class OrbitalModels
{
    // Inspection shaders are only used on request. Keep depth testing and the
    // active LOD so the image checks use the same visible triangles as picking.
    private int _inspection;
    private readonly Dictionary<ArrayMesh, ArrayMesh> _wireframes = new();
    private ShaderMaterial? _depth, _wire;

    internal void Diagnostics(int mode)
    {
        if (mode is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(mode));
        if (mode == _inspection) return;
        if (mode == 1)
            _depth ??= new ShaderMaterial { Shader = new Shader { Code = """
                shader_type spatial;
                render_mode unshaded, cull_back;
                void fragment() {
                    float t = clamp((-VERTEX.z - 4.0) / 12.0, 0.0, 1.0);
                    ALBEDO = vec3(1.0 - 0.94 * t);
                }
                """ } };
        if (mode == 2)
            _wire ??= new ShaderMaterial { Shader = new Shader { Code = """
                shader_type spatial;
                render_mode unshaded, cull_back;
                void fragment() {
                    vec3 width = max(fwidth(COLOR.rgb), vec3(0.000001));
                    vec3 inside = smoothstep(vec3(0.0), 0.84 * width, COLOR.rgb);
                    float line = 1.0 - min(inside.x, min(inside.y, inside.z));
                    ALBEDO = mix(vec3(0.028,0.066,0.105), vec3(0.49,0.94,1.0), line);
                }
                """ } };
        _inspection = mode;
        foreach (var unit in _assemblies.Values) ApplyMeshes(unit);
    }

    private void ApplyMeshes(Assembly unit)
    {
        foreach (var (part, meshes) in unit.Parts)
        {
            var source = meshes[unit.Level];
            if (part.Name == "Exhaust")
            {
                // Leave the simulated burn flag intact during inspection.
                part.Mesh = _inspection == 0 ? source : null;
                continue;
            }
            part.Mesh = _inspection == 2 ? Wireframe(source) : source;
            part.MaterialOverride = _inspection switch { 1 => _depth, 2 => _wire, _ => _finish };
        }
    }

    // A distinct barycentric coordinate per triangle corner works on the
    // compatibility renderer without changing the global debug draw mode.
    private ArrayMesh Wireframe(ArrayMesh source)
    {
        if (_wireframes.TryGetValue(source, out var wire)) return wire;
        var vertices = Faces.GetValue(source, static m => m.GetFaces());
        var barycentric = new Color[vertices.Length];
        for (int i = 0; i < vertices.Length; i += 3)
        {
            barycentric[i] = new Color(1, 0, 0);
            barycentric[i+1] = new Color(0, 1, 0);
            barycentric[i+2] = new Color(0, 0, 1);
        }
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = vertices;
        data[(int)Mesh.ArrayType.Color] = barycentric;
        wire = new ArrayMesh();
        wire.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        _wireframes.Add(source, wire);
        return wire;
    }
}
