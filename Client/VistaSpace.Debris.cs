using System;
using Godot;

public partial class VistaSpace
{
    // Visual debris only. Each family has its own orbital period and slightly tilted plane.
    // Keep its phase in double precision even after fast-forwarding geological epochs.
    private readonly (Node3D Pivot, Basis Plane, double Period)[] _swarms =
        new (Node3D, Basis, double)[12];
    private Node3D _debris = null!;
    private ShaderMaterial _rockMaterial = null!, _dustMaterial = null!;

    private const string FragmentShader = """
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never;
uniform float opacity;
varying vec3 stone;
void vertex() {
    vec3 light = normalize(-MODEL_MATRIX[3].xyz);
    vec3 normal = normalize(MODEL_NORMAL_MATRIX*NORMAL);
    float diffuse = max(0.,dot(normal,light));
    vec3 hue = mix(vec3(.46,.53,.61),vec3(.73,.57,.41),INSTANCE_CUSTOM.r);
    stone = vec3(.055,.065,.082) + hue*(.49+.44*INSTANCE_CUSTOM.b)*diffuse;
    stone *= mix(.74,1.,INSTANCE_CUSTOM.a);
}
void fragment() {
    ALBEDO = stone;
    ALPHA = opacity;
}
""";

    // Each unresolved grain has a point-spread footprint around its 3D position.
    // Widen the footprint at subpixel sizes and scale its energy by coverage.
    private const string DustShader = """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, skip_vertex_transform;
uniform float opacity;
uniform float height_pixels;
varying vec4 grain;
void vertex() {
    vec3 center = MODELVIEW_MATRIX[3].xyz;
    float pixels = .5*height_pixels*PROJECTION_MATRIX[1][1]/max(.01,-center.z);
    float radius = (.006+.019*INSTANCE_CUSTOM.g*INSTANCE_CUSTOM.g)*pixels;
    float footprint = sqrt(.63+radius*radius);
    VERTEX = center + vec3(VERTEX.xy*(3.8*footprint/pixels),0.);
    vec3 world_center = MODEL_MATRIX[3].xyz;
    float phase = dot(normalize(-world_center),normalize(CAMERA_POSITION_WORLD-world_center));
    vec3 tint = mix(vec3(.47,.57,.70),vec3(.89,.73,.56),INSTANCE_CUSTOM.r);
    float intensity = (.52+.39*phase)*(.31+.66*INSTANCE_CUSTOM.b);
    float coverage = min(1.,radius/footprint);
    grain = vec4(tint,intensity*coverage*INSTANCE_CUSTOM.a);
}
void fragment() {
    vec2 uv = UV*2.-1.;
    ALBEDO = grain.rgb;
    ALPHA = opacity*grain.a*max(0.,exp(-3.75*dot(uv,uv))-.0235);
}
""";

    private static ArrayMesh Shard()
    {
        // Unequal ridges, with face normals pointing outward and clockwise front faces.
        using var builder = new SurfaceTool();
        builder.Begin(Mesh.PrimitiveType.Triangles);
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = (b-a).Cross(c-a).Normalized();
            if (normal.Dot(a+b+c)<0) normal = -normal;
            else (b,c) = (c,b);
            builder.SetNormal(normal);
            builder.AddVertex(a);
            builder.AddVertex(b);
            builder.AddVertex(c);
        }
        Vector3[] top = [new(.91f,.31f,.21f),new(.18f,.59f,.78f),new(-.65f,.55f,.48f),
            new(-.88f,.34f,-.39f),new(-.18f,.46f,-.91f),new(.59f,.49f,-.66f)];
        Vector3[] bottom = [new(.73f,-.52f,.52f),new(-.12f,-.26f,.96f),new(-.98f,-.18f,.07f),
            new(-.62f,-.41f,-.61f),new(.29f,-.56f,-.72f),new(.96f,-.22f,-.27f)];
        for (int i=0; i<6; i++)
        {
            int j = (i+1)%6;
            Face(new(-.18f,.83f,.03f),top[i],top[j]);
            Face(top[i],bottom[i],top[j]);
            Face(top[j],bottom[i],bottom[j]);
            Face(new(.05f,-.79f,-.05f),bottom[i],bottom[j]);
        }
        return builder.Commit();
    }

    private void MakeDebris()
    {
        _debris = new Node3D { Visible = false };
        _scene.AddChild(_debris);
        var random = new Random(114861);
        float U() => random.NextSingle();
        float Scatter() => U()+U()+U()-1.5f;
        var rock = Shard();
        var point = new QuadMesh {Size=Vector2.One};
        _rockMaterial = new ShaderMaterial {Shader=new Shader {Code=FragmentShader}, RenderPriority=-5};
        _dustMaterial = new ShaderMaterial {Shader=new Shader {Code=DustShader}, RenderPriority=-6};
        for (int band=0; band<_swarms.Length; band++)
        {
            bool outer = band<9;
            float distance = outer ? 17.15f+band*.216f : 7.77f+(band-9)*.21f;
            var plane = new Basis(Vector3.Up,U()*Mathf.Tau)*new Basis(Vector3.Right,Scatter()*.028f);
            var pivot = new Node3D();
            _debris.AddChild(pivot);
            _swarms[band] = (pivot,plane,Math.Pow(distance*.1,1.5));
            float group1=U()*Mathf.Tau, group2=U()*Mathf.Tau;
            void Populate(bool solid, int count)
            {
                var particles = new MultiMesh {
                    TransformFormat=MultiMesh.TransformFormatEnum.Transform3D, UseCustomData=true,
                    Mesh=solid ? rock : point, InstanceCount=count
                };
                for (int i=0; i<count; i++)
                {
                    float angle=U()<.72f ? U()*Mathf.Tau : (U()<.5f?group1:group2)+.56f*Scatter();
                    float r=distance+Scatter()*(outer?.69f:.38f);
                    float h=Scatter()*(outer?.46f:.22f);
                    Vector3 center = new(Mathf.Cos(angle)*r,h,Mathf.Sin(angle)*r);
                    var shape = Basis.Identity;
                    if (solid)
                    {
                        float scale=(.028f+.1f*Mathf.Pow(U(),4))*(outer?1:.68f);
                        var axes = new Vector3(1.23f,.68f+.45f*U(),.64f+.41f*U());
                        var turns = new Vector3(U(),U(),U())*Mathf.Tau;
                        shape=Basis.FromEuler(turns)*Basis.FromScale(axes*scale);
                    }
                    particles.SetInstanceTransform(i,new Transform3D(shape,center));
                    particles.SetInstanceCustomData(i,new Color(U(),U(),U(),outer?1f:.61f));
                }
                pivot.AddChild(new MultiMeshInstance3D {
                    Multimesh=particles, MaterialOverride=solid?_rockMaterial:_dustMaterial,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
                });
            }
            Populate(true,outer?57:17);
            Populate(false,outer?985:410);
        }
    }

    private void SetDebris(float visibility, double years)
    {
        _debris.Visible = visibility>.001f;
        if (!_debris.Visible) return;
        _dustMaterial.SetShaderParameter("height_pixels",(float)_scene.Size.Y);
        _dustMaterial.SetShaderParameter("opacity",visibility);
        _rockMaterial.SetShaderParameter("opacity",visibility);
        foreach (var (pivot,plane,period) in _swarms)
        {
            float phase=(float)(Math.Tau*((years%period)/period));
            pivot.Basis=plane*new Basis(Vector3.Up,-phase);
        }
    }
}
