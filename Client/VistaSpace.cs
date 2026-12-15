using System;
using Godot;
using Cosmos.Core;

// A cinematic camera and an orbital diagram share the same positions for drawing and picking.
// Distances, inclinations and body sizes are presentation only. World sets chart phases. The close-up moon has its own scenic clock.
public partial class VistaSpace : Control
{
    private World? _view;
    private readonly Vector2[] _points = new Vector2[5];
    private readonly float[] _radii = new float[5];
    private ColorRect _star=null!;
    private ShaderMaterial _starMat=null!;
    private float _scale, _diagram;
    private ColorRect _sky = null!, _lens = null!;
    private ShaderMaterial _skyMat = null!, _lensMat = null!;
    private int _selected, _leaving;
    private float _focusAt = -1, _lastZoom, _lastTime = -1;
    private float _focusDistance;

    public Vector2 Center(int id) => _points[id];
    public float Radius(int id) => _radii[id];

    // Two neighboring z planes stored together for smooth, tileable 3D volume lookups.
    // This generator never touches a simulation seed or a celestial orbit.
    private ImageTexture CreateVolume()
    {
        var data = new byte[256 * 256 * 4];
        new Random(218716).NextBytes(data);
        for (var y = 0; y < 256; y++)
            for (var x = 0; x < 256; x++)
            {
                int i = (y * 256 + x) * 4;
                int next = (((y + 17) & 255) * 256 + ((x + 37) & 255)) * 4;
                data[i + 1] = data[next];
            }
        FindHarbours(data);
        using var image = Image.CreateFromData(256, 256, false, Image.Format.Rgba8, data);
        return ImageTexture.CreateFromImage(image);
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        var noise = CreateVolume();
        _sky = Layer(new Shader { Code = ShaderBase + DeepSkyShader }, out _skyMat);
        _sky.ShowBehindParent = true;
        _skyMat.SetShaderParameter("volume_map", noise);
        MakeFirmament(noise);
        _star = Layer(new Shader { Code = ShaderBase + SolarShader }, out _starMat);
        _starMat.SetShaderParameter("volume_map", noise);
        MakeGlobes(noise);
        MakeSystemSun(noise);
        MakeOrbits();
        MakeDebris();
        _lens = Layer(new Shader { Code = LensShader }, out _lensMat);
    }

    private ColorRect Layer(Shader shader, out ShaderMaterial material)
    {
        material = new ShaderMaterial { Shader = shader };
        var node = new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(node);
        return node;
    }

    private static Vector3 ScenicMoon(float time)
    {
        float phase=1.19f-time*.045f;
        return new Vector3(.897f,.442f,0)*Mathf.Sin(phase)*2.11f +
            new Vector3(.064f,-.13f,-.9894f)*Mathf.Cos(phase)*2.11f;
    }

    private static Vector2 Space(World w, int id)
    {
        var p = w.Position(id);
        return new((float)p.X, (float)p.Y);
    }

    public void Present(World world, int focusBody, float zoom, Vector2 pan, float seconds, bool reduceFlash, Vector2 orbit, float physicalTime, float landing, Vector2 chart)
    {
        if (_sky == null || Size.X <= 0 || Size.Y <= 0) return;
        LeavePassage();
        int target = Math.Clamp(focusBody, 0, 4);
        if (reduceFlash || _view != world || seconds - _lastTime > .45f || seconds < _lastTime)
            _focusAt = -1;
        else if (target != _selected && _lastZoom > .28f)
        {
            _focusAt = seconds;
            _focusDistance = Math.Min(1, _lastZoom);
            _leaving = _selected;
        }
        _view = world;
        _selected = target;
        _lastTime = seconds;
        int camera = target;
        // Travelling between two close-ups goes through the actual orbital view. Hit testing
        // still uses the same centers, even when another planet is picked during the move.
        if (_focusAt >= 0 && zoom <= 1)
        {
            float visit = (seconds - _focusAt) / .65f;
            if (visit < .43f)
            {
                camera = _leaving;
                zoom = _focusDistance * (1 - Mathf.SmoothStep(0f, .43f, visit));
            }
            else zoom *= Mathf.SmoothStep(.43f, 1f, visit);
            if (visit >= 1) _focusAt = -1;
        }
        else _focusAt = -1;
        _lastZoom = zoom;
        var s = Size;
        float unit = Mathf.Min(s.Y / 720f, s.X / 1280f);
        float blend = Mathf.SmoothStep(0f, 1f, zoom);
        float t = physicalTime;
        float prime = (world.Seed & 1023) * .00019f;
        _diagram = 1 - Mathf.SmoothStep(.08f, .35f, zoom);
        _scale = unit;
        float plunge = Math.Max(0,zoom-1);
        float push = Mathf.SmoothStep(0,.53f,plunge);
        float orbital = camera==0 ? 0 : Mathf.SmoothStep(.07f,.48f,plunge)*(1-landing);
        var portrait = s*new Vector2(.668f,.49f);
        var close = portrait.Lerp(s*.5f,push);
        _focal = s.Y*1.36f;
        for (int i=1;i<=4;i++) Orient(i,t,prime);
        // A small opening dolly eases into a fixed orbit. Optical zoom is constant:
        // the camera physically moves closer to the ground, altering the horizon.
        float reveal=reduceFlash ? 1 : Mathf.SmoothStep(0,8,t);
        float faceRadius = s.Y*(.393f+.052f*reveal)*(1+1.24f*plunge+6.15f*plunge*plunge);
        if (zoom<.9999f)
        {
            PresentSystem(world,camera,zoom,pan,chart,orbit,t,prime,faceRadius);
            return;
        }
        HideSystem();
        float radius=faceRadius;
        float distance=Mathf.Sqrt(1+Mathf.Pow(_focal/radius,2));
        Vector2 principal=close;
        Vector2 view=orbit;
        Basis frame = new Basis(Vector3.Up,view.X)*new Basis(Vector3.Right,view.Y);
        if(landing>0 && camera==2)
        {
            Vector3 coast = _localFrames[2]*BayNormal;
            var aimed=new Basis(Vector3.Up,Mathf.Atan2(coast.X,coast.Z))*new Basis(Vector3.Right,-Mathf.Asin(coast.Y));
            frame=frame.Slerp(aimed,landing).Orthonormalized();
        }
        // Aim up from nadir at low altitude. The camera remains on the same orbit,
        // while the horizon is framed by the tangent from the actual eye to the planet.
        float elevation = orbital*Math.Max(0,Mathf.Asin(1/distance)-Mathf.Atan(s.Y*.238f/_focal));
        Vector3 position=frame.Z*distance;
        frame *= new Basis(Vector3.Right,elevation);
        Vector3 anchor=frame.Transposed()*(-position);
        PlaceCamera(principal, frame, position);
        var sun = new Vector3(-.804f,.433f,.387f).Normalized();
        var toSun = frame.Transposed()*sun;
        // Keep the star far outside the orbit. It passes behind the limb at crescent phase.
        var stellarPoint = ToScreen(new Vector3(toSun.X,toSun.Y,Math.Min(-.27f,toSun.Z)));
        if (toSun.Z>-.27f) stellarPoint=principal+new Vector2(toSun.X,-toSun.Y).Normalized()*_focal*4;
        if (toSun.Z>0 && stellarPoint.DistanceTo(principal)<_focal) stellarPoint=principal+Vector2.Left*_focal*4;
        _points[0]=camera==0 ? close : stellarPoint;
        _radii[0]=camera==0 ? radius : 12*unit;
        Vector3 lunarWorld=ScenicMoon(t);
        for(int i=1;i<=4;i++)
        {
            _points[i]=Vector2.One*-10000;
            _centers[i]=Vector3.Zero;
            _radii[i]=_worldRadii[i]=0;
            if(i==camera)
            {
                _points[i]=orbital>0 ? ToScreen(anchor) : close;
                _radii[i]=radius;
                _centers[i]=anchor;
                _worldRadii[i]=1;
            }
            else if(i==4 && camera==2)
            {
                Vector3 moon=frame.Transposed()*lunarWorld + anchor;
                _points[i]=ToScreen(moon);
                _radii[i]=.147f*_focal/Math.Max(.1f,-moon.Z);
                _centers[i]=moon;
                _worldRadii[i]=.147f;
            }
        }
        for(int id=1;id<=4;id++) PaintGlobe(world,id,sun,t,camera==2);
        _sky.Size=_lens.Size=s;
        _skyMat.SetShaderParameter("canvas_size",s);
        _skyMat.SetShaderParameter("parallax",new Vector2(view.X,-view.Y-elevation));
        _skyMat.SetShaderParameter("clock_time",t);
        _skyMat.SetShaderParameter("still_sky",reduceFlash);
        _skyMat.SetShaderParameter("portrait",blend);
        float half=_radii[0]*1.64f+155*unit;
        _star.Position=_points[0]-Vector2.One*half;
        _star.Size=Vector2.One*2*half;
        _star.Visible=new Rect2(Vector2.Zero,s).Intersects(new Rect2(_star.Position,_star.Size));
        _starMat.SetShaderParameter("disc_scale",half/_radii[0]);
        _starMat.SetShaderParameter("screen_radius",_radii[0]);
        _starMat.SetShaderParameter("clock_time",t);
        _starMat.SetShaderParameter("spin_view",view);
        _starMat.SetShaderParameter("stellar_flux",(float)world.EffectiveLuminosity);
        _lensMat.SetShaderParameter("canvas_size", s);
        _lensMat.SetShaderParameter("source_pos", _points[0]);
        float visible=1;
        for (int i=1;i<=4;i++)
        {
            if (!_globes[i].Visible) continue;
            Vector3 solarRay=Ray(_points[0]);
            float along=solarRay.Dot(_centers[i]);
            if (along<=0) continue;
            float clearance=(_centers[i]-solarRay*along).Length()-_worldRadii[i];
            float penumbra=_radii[0]*along/_focal;
            visible *= Mathf.SmoothStep(-penumbra,penumbra,clearance);
        }
        _lens.Visible=_star.Visible && visible>0;
        _lensMat.SetShaderParameter("power", visible*(camera==0?.18f:.39f+blend*.55f));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_view == null || _voyage) return;
        if (_inSystem && (!ShowOrbits || _diagram<.15f)) return;
        // The relay is a single object in the same scene as the ships.
        if (_diagram < .04f) return;
        foreach (var signal in _view.Messages)
        {
            if (signal.Status != "InFlight") continue;
            var a = _points[signal.FromPlanetId];
            var b = _points[signal.ToPlanetId];
            float progress = (float)(_view.Seconds - signal.SentSeconds) / Math.Max(1L, signal.DelaySeconds);
            var color = new Color(.4f, .95f, .94f, .83f * _diagram);
            DrawDashedLine(a, b, new Color(color, .4f * _diagram), 1, 6 * _scale);
            DrawCircle(a.Lerp(b, progress), 4.5f * _scale, color, true, -1, true);
        }
    }
}
