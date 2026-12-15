using System;
using Godot;

public partial class VistaSpace
{
    private Node3D _systemSun = null!;
    private ShaderMaterial _photosphere = null!, _corona = null!;

    // These two materials share the stellar frame. The opaque photosphere participates
    // in the exact same depth test as the planets, even when transiting the disc.
    private static readonly string SunFunctions = """
uniform sampler2D volume_map : repeat_enable, filter_linear;
uniform float clock_time;
uniform float stellar_flux;
uniform float screen_radius;
uniform vec3 eye;
uniform vec3 stellar_tint=vec3(1.);
varying vec3 stellar_position;
void vertex() {
    stellar_position = VERTEX;
}

""" + ShaderBase[ShaderBase.IndexOf("vec2 spin", StringComparison.Ordinal)..] + "\n";

    private const string PhotosphereCode = """
void fragment() {
    vec3 n = normalize(stellar_position);
    float mu = clamp(dot(n,normalize(eye-stellar_position)),0.,1.);
    float t = clock_time*.034;
    // Advection of convective cells, with the fastest flow near the equator.
    vec3 p = n;
    p.xz = spin(p.xz,.14*n.y*n.y*sin(t*.64));
    vec3 drift = vec3(noise3d(p*4.1+vec3(13.,4.,t)),
                      noise3d(p*4.1+vec3(t,34.,1.)),
                      noise3d(p*4.1+vec3(4.,t,19.)))-.5;
    float convection = surface(p*3.6+drift*.56+vec3(7.,t*.44,42.));
    float filaments = surface(p*12.4+drift*1.92+vec3(21.,t*.71,3.));
    float cells = surface(p*35.+drift*1.43+vec3(24.,11.,t*1.22));
    float network = smoothstep(.18,.78,filaments*.78+convection*.22);
    float granules = smoothstep(.19,.82,cells);
    float cool = (1.-smoothstep(.224,.335,convection+.18*(cells-.5)))*
                 (1.-smoothstep(.29,.61,filaments));
    float heat = clamp(.17+.48*mu+.39*(network-.5)+.54*(granules-.47)+
                       .33*(convection-.48),.0,1.);
    vec3 color = mix(vec3(1.,.434,.108),vec3(1.,.99,.826),sqrt(heat));
    color += vec3(.0,.019,.045)*mu;
    color *= mix(vec3(1.),vec3(.58,.32,.16),cool);
    color *= (.8+.2*pow(mu,.36))*clamp(.82+.18*sqrt(stellar_flux),.75,1.12);
    ALBEDO = color*stellar_tint;
}
""";

    private const string CoronaCode = """
void fragment() {
    // Closest approach of this particular view ray in stellar radii. As the eye orbits,
    // a different set of active regions comes into silhouette along the limb.
    vec3 ray = normalize(stellar_position-eye);
    vec3 closest = stellar_position - dot(stellar_position,ray)*ray;
    float r = length(closest);
    vec3 radial = closest/max(.0001,r);
    float h = max(.0,r-1.);
    float px = 1./max(4.,screen_radius);
    float t = clock_time*.043;
    vec3 region = radial*3.24+vec3(12.,t*.42,32.);
    float activity = surface(region);
    // Plasma follows curved, diverging field lines. Anchor the base to the same
    // coordinates as the photosphere and let the thin structures flow outwards.
    vec3 flow = cross(radial,vec3(.18,.96,-.21));
    vec3 arc = radial+(flow*(.55-activity)*1.47+vec3(.0,.12,.06))*h;
    float wind = surface(arc*6.42+vec3(7.,t*.73,6.)+radial*(1.9*h));
    float rays = surface(arc*19.3+vec3(43.,7.,3.)+radial*(3.6*h-1.72*t));
    float strand = smoothstep(.33,.72,wind*.41+rays*.59);
    float plume = smoothstep(.26,.74,activity*.73+wind*.27);
    float arch = max(.0,wind-.485)*(.28+.64*plume);
    float prominence = exp(-abs(h-arch)/(.008+.65*px))*
                       smoothstep(.013,.089,arch)*(.39+.61*strand);
    float spicule = exp(-max(.0,h-.039*strand)*30.)*(.31+.58*strand);
    float inner = exp(-h*7.1)*(.22+.61*plume*strand);
    float outer = exp(-h*(4.36-2.25*plume))*(.09+.23*plume)*(.35+.65*strand);
    vec3 radiance = vec3(1.,.33,.065)*(spicule+.86*prominence) +
                    vec3(1.,.53,.16)*inner + vec3(1.,.78,.49)*outer;
    float fade = smoothstep(1.-1.5*px,1.+.21*px,r)*(1.-smoothstep(1.03,1.64,h));
    float strength = clamp(radiance.r*fade*sqrt(stellar_flux),0.,1.);
    ALBEDO = stellar_tint*radiance/max(.0001,radiance.r);
    ALPHA = strength;
}
""";

    private void MakeSystemSun(ImageTexture noise)
    {
        _systemSun = new Node3D { Name = "SystemSun", Visible = false };
        _scene.AddChild(_systemSun);
        ShaderMaterial Layer3D(string mode, string source, float radius)
        {
            var shader = new Shader { Code = "shader_type spatial;\nrender_mode unshaded, cull_back, " +
                mode + ";\n" + SunFunctions + source };
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("volume_map", noise);
            _systemSun.AddChild(new MeshInstance3D {
                Mesh = new SphereMesh { Radius = radius, Height = 2*radius, RadialSegments = 128, Rings = 63 },
                MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            return material;
        }
        _photosphere = Layer3D("depth_draw_opaque", PhotosphereCode, 1);
        _corona = Layer3D("depth_draw_never, blend_add", CoronaCode, 2.68f);
    }

    private void SetSystemSun(bool active, float time, float flux)
    {
        float radius = _worldRadii[0];
        _systemSun.Visible = active && radius > .0001f && _centers[0].Z < -.035f;
        if (!_systemSun.Visible) return;
        Vector3 center = _cameraOrigin + _cameraFrame * _centers[0];
        var spin = new Basis(Vector3.Back, .27f) * new Basis(Vector3.Up, time*.032f);
        _systemSun.Transform = new Transform3D(spin.Scaled(Vector3.One*radius),center);
        Vector3 eye = spin.Transposed()*(_cameraOrigin-center)/radius;
        void Update(ShaderMaterial layer)
        {
            layer.SetShaderParameter("eye",eye);
            layer.SetShaderParameter("clock_time",time);
            layer.SetShaderParameter("screen_radius",_radii[0]);
            layer.SetShaderParameter("stellar_flux",Math.Max(.02f,flux));
        }
        Update(_photosphere);
        Update(_corona);
    }
}
