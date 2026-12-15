using Godot;

internal partial class HelioGallery
{
    private readonly ShaderMaterial _alloy = SpaceFinish.Bind(Paint(Hardware));
    private readonly ShaderMaterial _star = Paint(Star);
    private readonly ShaderMaterial _halo = Paint(Halo);
    private readonly MeshInstance3D _sky = new();
    private MeshInstance3D _plasma = null!;
    private static ShaderMaterial Paint(string code) => new() { Shader = new Shader { Code = code } };

    private void Lighting()
    {
        _camera.Environment = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new("040919"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new("b5cdf0"), AmbientLightSkyContribution = 0,
            AmbientLightEnergy = .56f
        };
        _view.AddChild(_camera);
        _view.AddChild(new OmniLight3D {
            LightColor = new("ffd096"), LightEnergy = 2.14f, OmniRange = 64,
            OmniAttenuation = .18f, ShadowEnabled = false
        });
        var key = new DirectionalLight3D { LightColor = new("d5ebff"), LightEnergy = 1.06f };
        var rim = new DirectionalLight3D { LightColor = new("ffbc79"), LightEnergy = .8f };
        _view.AddChild(key);
        _view.AddChild(rim);
        key.LookAt(new(.56f, -.72f, -.49f), Vector3.Up);
        rim.LookAt(new(-.82f, .17f, .61f), Vector3.Up);
        void Globe(MeshInstance3D body, float radius, int facets, ShaderMaterial paint)
        {
            body.Mesh = new SphereMesh { Radius = radius, Height = 2*radius,
                RadialSegments = facets, Rings = facets/2 - 1 };
            body.MaterialOverride = paint;
            body.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _view.AddChild(body);
        }
        Globe(_sky, 360, 32, Paint(Stars));
        Globe(new MeshInstance3D(), 8.7f, 192, _star);
        _plasma = new MeshInstance3D();
        Globe(_plasma, 13.5f, 128, _halo);
    }

    private const string Hardware = """
        shader_type spatial;
        render_mode cull_back;
        """ + SpaceFinish.Surface + """
        varying vec3 point;
        void vertex() { point = VERTEX; coat_point=VERTEX;coat_axis=NORMAL; }
        void fragment() {
            bool lamp = COLOR.a < .3;
            bool glass = !lamp && COLOR.a < .61;
            bool metal = COLOR.a > .61 && COLOR.a < .89;
            vec3 tint = COLOR.rgb;
            float edge = pow(1.0-clamp(dot(NORMAL,VIEW),0.,1.),3.);
            float fine = 1.-smoothstep(.003,.019,fwidth(point.y));
            float brushed = .5+.5*sin(point.y*621.);
            if (!OUTPUT_IS_SRGB) tint = pow(tint,vec3(2.2));
            ALBEDO = tint*(.98+.03*fine*brushed);
            METALLIC = metal ? .42 : (glass ? .21 : .07);
            ROUGHNESS = glass ? .224 : (metal ? .36+.07*brushed*fine : .51);
            coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
            if (lamp) EMISSION = tint*1.12;
            if (glass || metal) EMISSION += vec3(.058,.172,.285)*edge;
        }
        """;

    private const string Field = """
        varying vec3 point;
        void vertex() { point = VERTEX; }
        float hash3(vec3 q) {
            q = fract(q*vec3(.1031,.1030,.0973));
            q += dot(q,q.yxz+33.33);
            return fract((q.x+q.y)*q.z);
        }
        float noise_cell(vec3 q) {
            vec3 p = floor(q), f = fract(q);
            f = f*f*(3.-2.*f);
            vec3 x = vec3(1.,0.,0.), y = x.yxz, z = x.yzx;
            return mix(mix(mix(hash3(p),hash3(p+x),f.x),mix(hash3(p+y),hash3(p+x+y),f.x),f.y),
                mix(mix(hash3(p+z),hash3(p+x+z),f.x),mix(hash3(p+y+z),hash3(p+x+y+z),f.x),f.y),f.z);
        }

        """;
    private const string Stars = """
        shader_type spatial;
        render_mode unshaded,cull_front,depth_draw_never;

        """ + Field + """
        void fragment() {
            vec3 d = normalize(point);
            float gas = noise_cell(7.2*d)+.4*noise_cell(d*16.);
            float band = exp(-8.*abs(dot(d,normalize(vec3(.34,.82,.11)))+.27*(gas-.75)));
            vec3 c = vec3(.009,.022,.055) + gas*band*vec3(.043,.074,.122);
            for (int i = 0; i < 3; i++) {
                vec3 p = d*(i==0 ? 122. : (i==1 ? 324. : 607.));
                float pick = hash3(floor(p));
                float r = length(fract(p)-.5);
                float a = smoothstep(.955-band*.041,1.,pick)*(1.-smoothstep(.016,.185,r));
                c += a*mix(vec3(.48,.72,1.),vec3(1.,.81,.52),fract(pick*217.));
            }
            ALBEDO = c;
        }
        """;

    private const string Star = """
        shader_type spatial;
        render_mode unshaded,cull_back;
        uniform float age;

        """ + Field + """
        void fragment() {
            vec3 n = normalize(point);
            float limb = pow(clamp(dot(NORMAL,VIEW),0.,1.),.52);
            vec3 p = n*6.5+age*vec3(.007,.012,.016);
            float flow = noise_cell(p)+.54*noise_cell(p*2.42+8.);
            float cells = noise_cell(4.3*p+flow*5.);
            float footprint = max(length(dFdx(p)),length(dFdy(p)));
            float plasma = mix(noise_cell(17.*p+cells*1.3+age*.068),.5,smoothstep(.039,.12,footprint));
            float dust = mix(noise_cell(p*45.+cells),.5,smoothstep(.016,.046,footprint));
            float streak = .41*flow+.37*cells+.36*plasma+.21*dust;
            float hot = smoothstep(.27,1.28,streak);
            vec3 c = mix(vec3(1.,.241,.027),vec3(1.,.985,.776),hot);
            c *= mix(vec3(1.,.531,.25),vec3(1.),limb);
            c *= .8+.2*smoothstep(.28,.48,flow+cells*.11);
            ALBEDO = c;
        }
        """;

    private const string Halo = """
        shader_type spatial;
        render_mode unshaded,cull_back,depth_draw_never,blend_add;
        uniform float age;
        uniform vec3 eye;

        """ + Field + """
        void fragment() {
            vec3 ray = normalize(point-eye);
            vec3 proj = point-ray*dot(ray,point);
            float radius = length(proj)/8.7;
            float h = max(0.,radius-1.);
            vec3 n = proj/max(.001,length(proj));
            float turn = noise_cell(n*6.+age*.018);
            vec3 strand = n*29.+turn*5.+h*vec3(3.,-1.,-5.);
            float edge = noise_cell(strand+age*.044);
            float outer = noise_cell(2.7*strand+h*8.-age*.062);
            float loops = abs(h-.122*smoothstep(.38,.9,turn)*edge);
            float light = .61*exp(-28.*h)*(.84+outer)+.33*exp(-8.*h)*(.47+edge)+
                .68*exp(-141.*loops)*smoothstep(.28,.61,outer);
            ALBEDO = mix(vec3(1.,.472,.113),vec3(1.,.218,.042),edge);
            ALPHA = light*smoothstep(.998,1.004,radius)*(1.-smoothstep(.31,.54,h));
        }
        """;
}
