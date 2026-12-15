using System;
using Godot;
using Cosmos.Core;

public partial class VistaSpace
{
    // Mesh coordinates use Y up. The material's spherical reference system uses Y south.
    private static Vector3 South(Vector3 p) => new(p.X,-p.Y,p.Z);
    private static readonly string OrbitalBase = """
shader_type spatial;
render_mode unshaded, cull_back;
uniform sampler2D volume_map : repeat_enable, filter_linear;
uniform int planet_id;
uniform vec3 star_direction;
uniform vec3 eye;
uniform vec3 occluder;
uniform float occluder_size;
uniform float sun_angle;
uniform float clock_time;
uniform float towns;
uniform int city_count;
uniform vec4 city_sites[12];
uniform float glaciation;
uniform float screen_radius;
uniform float stellar_flux;
varying vec3 local_point;
float eclipse(vec3 p) {
    if (occluder_size<=0.) return 1.;
    vec3 to_body=occluder-p;
    float axial=dot(to_body,star_direction);
    if(axial<=0.)return 1.;
    // A finite stellar disk softens transits in the compressed orbital scene.
    if(sun_angle>.0121) {
        float penumbra=axial*sun_angle;
        float overlap=length(to_body-axial*star_direction);
        float amount=1.-smoothstep(abs(occluder_size-penumbra),occluder_size+penumbra,overlap);
        float fraction=min(1.,occluder_size/max(.001,penumbra));
        return 1.-.78*amount*fraction*fraction;
    }
    float width = axial*.012;
    return mix(.08,1.,smoothstep(occluder_size-width, occluder_size+width,length(to_body-axial*star_direction)));
}

""" + ShaderBase[ShaderBase.IndexOf("vec2 spin", StringComparison.Ordinal)..] + "\n";

    private const string ShellVertex = "\nvoid vertex() { local_point = VERTEX * vec3(1.,-1.,1.); }\n";
    private readonly Node3D[] _globes = new Node3D[5];
    private readonly ShaderMaterial[][] _coats = new ShaderMaterial[5][];
    private readonly Vector3[] _centers = new Vector3[5];
    private readonly float[] _worldRadii = new float[5];
    private readonly Basis[] _localFrames = new Basis[5];
    private SubViewport _scene = null!;
    private Camera3D _observer = null!;
    private TextureRect _projection = null!;
    private float _focal;
    private Vector2 _principal;
    private Basis _cameraFrame;
    private Vector3 _cameraOrigin;

    internal Vector2I GlobePixels=>_scene.Size;
    private void MakeGlobes(ImageTexture noise)
    {
        _scene = new SubViewport {
            TransparentBg = true, OwnWorld3D = true, Size = new Vector2I(1280,720),
            Msaa3D = Viewport.Msaa.Msaa2X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(_scene);
        _observer = new Camera3D { Current = true, KeepAspect = Camera3D.KeepAspectEnum.Height };
        _scene.AddChild(_observer);
        VisibilityChanged += () => _scene.RenderTargetUpdateMode = IsVisibleInTree()
            ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        _projection = new TextureRect {
            Texture = _scene.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha }
        };
        AddChild(_projection);
        Shader[] shaders = [
            new() {Code=OrbitalBase+CloudCommon+"\n"+SurfaceShader},
            new() {Code=OrbitalBase+CloudCommon+"\n"+WeatherShader+ShellVertex},
            new() {Code=OrbitalBase+AirShader+ShellVertex}
        ];
        float[] shell = [1,1.016f,1.064f];
        var meshes = new SphereMesh[3];
        for (int j=0; j<3; j++)
            meshes[j] = new SphereMesh { Radius=shell[j], Height=2*shell[j], RadialSegments=192, Rings=95 };
        for (int id=1;id<=4;id++)
        {
            var globe = new Node3D();
            _scene.AddChild(globe);
            _globes[id]=globe;
            _coats[id] = new ShaderMaterial[id==4?1:3];
            for(int j=0;j<_coats[id].Length;j++)
            {
                var material = new ShaderMaterial { Shader=shaders[j],RenderPriority=j };
                material.SetShaderParameter("planet_id",id);
                material.SetShaderParameter("volume_map",noise);
                globe.AddChild(new MeshInstance3D {
                    Mesh=meshes[j], MaterialOverride=material, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
                });
                _coats[id][j]=material;
            }
        }
    }

    private void PlaceCamera(Vector2 opticalAxis, Basis frame, Vector3 position)
    {
        _principal=opticalAxis;
        _cameraFrame=frame;
        _cameraOrigin=position;
        _projection.Size = Size;
        Vector2I pixels = GetWindow().Size;
        // Keep the optical axis in logical units. The 3D framebuffer must
        // match the native window, independent of UI scaling and DPI.
        var desired=new Vector2I(Math.Max(4,pixels.X),Math.Max(4,pixels.Y));
        if (_scene.Size!=desired) _scene.Size=desired;
        _observer.Transform=new Transform3D(frame,_cameraOrigin);
        const float near=.035f;
        _observer.SetFrustum(Size.Y*near/_focal,South2(Size/2-opticalAxis)*near/_focal,near,180);
    }

    private static Vector2 South2(Vector2 v) => new(v.X,-v.Y);
    private Vector2 ToScreen(Vector3 onCamera)
        => _principal + new Vector2(onCamera.X,-onCamera.Y)*(_focal/Math.Max(.01f,-onCamera.Z));

    // All picking uses the very same perspective rays as the visible hemisphere.
    private Vector3 Ray(Vector2 pixel)
    {
        Vector2 v=South2(pixel-_principal);
        return new Vector3(v.X,v.Y,-_focal).Normalized();
    }

    public int Pick(Vector2 pixel)
    {
        int result=-1;
        float closest=float.MaxValue;
        Vector3 ray=Ray(pixel);
        for(int i=_inSystem?0:1;i<=4;i++)
        {
            if (i==0 ? !_systemSun.Visible : !_globes[i].Visible) continue;
            float along=_centers[i].Dot(ray);
            float radius=Math.Max(_worldRadii[i],Mathf.Min(15,Math.Max(6,_radii[i]*1.5f))*along/_focal);
            float d2=radius*radius-(_centers[i]-ray*along).LengthSquared();
            if (along<=0 || d2<0) continue;
            float distance=along-Mathf.Sqrt(d2);
            if (distance<closest) { closest=distance; result=i; }
        }
        if (result<0 && _star.Visible && pixel.DistanceTo(_points[0])<Math.Max(_radii[0],13)) return 0;
        return result;
    }

    internal bool SunAboveHorizon => _star.Visible && _lens.Visible && Pick(_points[0])==0;
    internal float EyeAltitude => _cameraOrigin.Length()-1;
    internal bool MoonExposed => _globes[4].Visible && Pick(_points[4])==4;
    private static readonly Vector3 BayNormal = MakeBay();
    private static Vector3 MakeBay()
    {
        Vector2 plane = new Vector2(-.296f,.33f).Rotated(.22f);
        Vector2 side = new Vector2(plane.X,Mathf.Sqrt(1-plane.LengthSquared())).Rotated(.875f);
        return new Vector3(side.X,-plane.Y,side.Y);
    }
    private Vector3 BayOnCamera => _cameraFrame.Transposed()*(_localFrames[2]*BayNormal);
    public Vector2 BayAnchor() => ToScreen(_centers[2]+BayOnCamera*_worldRadii[2]);
    public bool BayVisible()
    {
        if (!_globes[2].Visible || -_centers[2].Dot(BayOnCamera)<_worldRadii[2]+.06f) return false;
        var screen=BayAnchor();
        return screen.X>Size.X*.345f && screen.X<Size.X-130 && screen.Y>164 && screen.Y<Size.Y-66 && Pick(screen)==2;
    }

    private void Orient(int id,float time,float prime)
    {
        float tilt=id==3?-.42f:.22f;
        float speed=id switch {1=>.009f, 2=>-.016f, 3=>.023f, _=>-.006f};
        _localFrames[id] = new Basis(Vector3.Back,tilt) * new Basis(Vector3.Up,.4f*id+prime+time*speed);
    }

    private void PaintGlobe(World world,int id,Vector3 sunlight,float time,bool coupled)
    {
        var root=_globes[id];
        float radius = _worldRadii[id];
        root.Visible=radius>.0001f && (_centers[id].Z<-.035f || _weatherRoot is {Visible:true} && _centers[id].Z<radius)
            && _centers[id].Length()>radius;
        if (!root.Visible) return;
        Vector3 center=_cameraOrigin + _cameraFrame*_centers[id];
        var frame=_localFrames[id];
        root.Transform = new Transform3D(frame.Scaled(Vector3.One*radius), center);
        var inverse=frame.Transposed();
        var eye=South(inverse*(_cameraOrigin-center)/radius);
        var light=South(inverse*sunlight);
        int other= !coupled ? 0 : id==2 ? 4 : id==4 ? 2 : 0;
        var obstacle=other==0 ? Vector3.Zero : South(inverse*(_cameraFrame*(_centers[other]-_centers[id]))/radius);
        SettledLights(world,id);
        int population=0;
        foreach(var place in world.Settlements)
            if(place.PlanetId==id) population+=place.Population;
        float ice=id==4?0:Math.Clamp((9f-(float)world.Climate(id,0).Temperature)/30f,0,1);
        foreach(var mat in _coats[id])
        {
            mat.SetShaderParameter("star_direction",light);
            mat.SetShaderParameter("eye",eye);
            mat.SetShaderParameter("occluder",obstacle);
            mat.SetShaderParameter("occluder_size",other==0 ? 0f : _worldRadii[other]/radius);
            float size=_inSystem ? _worldRadii[0]/Mathf.Max(.1f,_positions[id].Length()) : .012f;
            mat.SetShaderParameter("sun_angle",Mathf.Max(.012f,size));
            mat.SetShaderParameter("clock_time",time);
            mat.SetShaderParameter("towns",Math.Clamp(population/1800f,0,1));
            mat.SetShaderParameter("screen_radius",_radii[id]);
            mat.SetShaderParameter("glaciation",ice);
            mat.SetShaderParameter("stellar_flux",(float)world.EffectiveLuminosity);
        }
    }
}
