using Cosmos.Core;
using System;
using Godot;

internal enum WeatherView { Chase, Shore, Delivery, Booster, Horizon, Overview }

public partial class VistaSpace
{
    private Node3D? _weatherRoot;
    private OrbitalModels _vehicles=null!;
    private DirectionalLight3D _keyLight=null!;
    private ColorRect _blueAir=null!;
    private ShaderMaterial _airMaterial=null!;
    private const float BayRadius=112;
    private static readonly Vector3 BayOrigin=new(0,-BayRadius,0);
    private static readonly Vector3 MorningStar=new(-.48f,.8f,.36f);
    internal Vector2 WeatherFocus {get;private set;}
    internal void WeatherDiagnostic(int mode)=>_vehicles.Diagnostics(mode);
    internal Vector2 WeatherPoint(OrbitalPart part)=>ToScreen(_cameraFrame.Transposed()*(WeatherNode(part).GlobalPosition-_cameraOrigin));
    private Node3D WeatherNode(OrbitalPart part)=>part switch
    {
        OrbitalPart.Stand=>_vehicles.Pad,OrbitalPart.Truck=>_vehicles.Truck,
        OrbitalPart.Carrier=>_vehicles.Booster, OrbitalPart.Upper=>_vehicles.Upper,
        OrbitalPart.Fairing=>_vehicles.Fairing,_=>_vehicles.Satellite
    };
    private static readonly OrbitalPart[] WeatherParts=[OrbitalPart.Stand,OrbitalPart.Truck,OrbitalPart.Carrier,
        OrbitalPart.Upper,OrbitalPart.Fairing,OrbitalPart.Weather];
    internal OrbitalPart? WeatherPick(Vector2 pixel)
    {
        if(_weatherRoot is not {Visible:true})return null;
        var ray=_cameraFrame*Ray(pixel);
        var planet=BayOrigin-_cameraOrigin;
        float along=planet.Dot(ray),disc=BayRadius*BayRadius-(planet-ray*along).LengthSquared();
        float limit=disc>=0 && along>0?along-Mathf.Sqrt(disc):float.PositiveInfinity;
        OrbitalPart? best=null;
        foreach(var part in WeatherParts)
        {
            var root=WeatherNode(part);
            if(!root.Visible)continue;
            float d=OrbitalModels.Hit(root,_cameraOrigin,ray);
            if(d>=0 && d<limit)
            {
                limit=d;best=part;
                var hit=_cameraOrigin+ray*d-root.GlobalPosition;
                if(part==OrbitalPart.Stand && (hit.X is <-8.8f or >2.8f || hit.Z is <-2.5f or >2.5f))best=null;
            }
        }
        return best;
    }

    private void InitWeather()
    {
        if(_weatherRoot!=null)return;
        _weatherRoot=new Node3D{Name="BayWeather"};
        _scene.AddChild(_weatherRoot);
        _vehicles=new OrbitalModels(_weatherRoot);
        _keyLight=new DirectionalLight3D {LightColor=new("fff3dc"),LightEnergy=1.45f,ShadowEnabled=true,
            DirectionalShadowMaxDistance=44,ShadowBias=.035f,ShadowNormalBias=.65f};
        _weatherRoot.AddChild(_keyLight);
        _keyLight.LookAt(-MorningStar,Vector3.Up);
        var fill=new DirectionalLight3D{LightColor=new("84baff"),LightEnergy=.47f};
        _weatherRoot.AddChild(fill);fill.LookAt(new Vector3(-.62f,.41f,.71f),Vector3.Up);
        // Scatter daylight behind the opaque globe. Rays rotate with the camera.
        _blueAir=Layer(new Shader {Code="""
shader_type canvas_item;
uniform vec3 east;
uniform vec3 up;
uniform vec3 back;
uniform vec2 size_px;
uniform vec2 axis_px;
uniform float focal;
uniform float air;
void fragment() {
    vec2 off=UV*size_px-axis_px;
    vec3 r=normalize(east*off.x-up*off.y-back*focal);
    float h=clamp(r.y+.065,0.,1.);
    float sun=max(0.,dot(r,vec3(-.48,.80,.36)));
    vec3 blue=mix(vec3(.86,.89,.88),vec3(.18,.49,.73),smoothstep(0.,.31,h));
    blue=mix(blue,vec3(.045,.18,.44),sqrt(h));
    COLOR=vec4(blue+vec3(.45,.34,.22)*pow(sun,24.),air*(1.-.23*h));
}
"""},out _airMaterial);
        MoveChild(_blueAir,_projection.GetIndex());
    }
    internal void HideWeather()
    {
        if(_weatherRoot is not {Visible:true})return;
        _weatherRoot.Visible=_blueAir.Visible=false;
        _globes[2].GetChild<Node3D>(1).Visible=_globes[2].GetChild<Node3D>(2).Visible=true;
        LeavePassage();
    }
    private static Vector3 VectorOf(OrbitalVector p)=>new((float)p.X,(float)p.Y,(float)p.Z);
    private static float Portion(long now,long since,double days)=>since==0?0:Math.Clamp((float)((now-since)/(days*World.DaySeconds)),0,1);

    internal void WatchWeather(World world,WeatherView mode,Vector2 spin,float zoom,bool reduced)
    {
        if(world.WeatherSatellite is not {} mission)return;
        InitWeather();
        _weatherRoot!.Visible=true;
        long now=world.Seconds;
        var v=_vehicles;
        bool lift=mission.Launch>0,split=mission.Split>0,free=mission.Orbit>0;
        float drive=Portion(now,mission.Dispatched,4);
        float ignition=Portion(now,mission.Launch,3),ascent=Portion(now,mission.Split,3);
        float drift=Portion(now,mission.Orbit,1.7);
        float angle=free?(float)OrbitalMotion.Phase(now,mission.Orbit):0f;
        float fold=Mathf.SmoothStep(.02f,.93f,drift);
        var up=Vector3.Up;
        var lateral=VectorOf(OrbitalMotion.Radial(Math.PI/2));
        var origin=OrbitalFrame.At(world,2,default);
        var frame=new Basis(up.Cross(lateral).Normalized(),angle);
        var turn=free?frame:new Basis(Vector3.Back,-.16f*Mathf.Sin(ascent*Mathf.Pi));
        // Release points are shared. No extra copy is created for the pad camera.
        var foot=up*(12*ignition*ignition+.23f);
        var base2=foot+up*3.4f+up*((BayRadius*.31f-17.51f)*ascent)+lateral*(Mathf.Sin(ascent*Mathf.Pi)*1.8f);
        var orbital=origin with {Anchor=free?OrbitalMotion.Position(now,mission.Orbit):default};
        var satellite=free?BayOrigin+VectorOf(orbital.Relative(default,origin,default))*(float)(BayRadius/origin.Radius):base2+turn.Y*1.88f;
        float returnPath=Portion(now,mission.Split,3);
        var rest=foot+Vector3.Left*2.95f*returnPath-up*(12*returnPath*returnPath)+Vector3.Back*3.8f*returnPath;
        v.Pad.Position=up*.23f;
        v.Truck.Position=new Vector3(Mathf.Lerp(-8,-1.6f,Mathf.SmoothStep(0,1,drive)),.23f,1.6f);
        v.Truck.Visible=!lift && !mission.Cancelled;
        v.Booster.Visible=!mission.Cancelled && mission.ReturnedAt==0 && !mission.Lost;
        v.Booster.Transform=new(new Basis(Vector3.Back,.32f*Mathf.Sin(returnPath*Mathf.Pi)),rest);
        float upperFall=Portion(now,mission.Orbit,3.2);
        v.Upper.Visible=!mission.Cancelled && upperFall<1;
        v.Upper.Transform=new(free?new Basis(Vector3.Back,upperFall*3):turn,
            base2-up*(upperFall*upperFall*36)+lateral*upperFall*15);
        v.Fairing.Visible=mission.Loaded>0 && !mission.Cancelled && ascent<1;
        v.Fairing.Transform=new(turn,base2+turn.Y*1.4f-up*(ascent*ascent*37));
        v.Satellite.Visible=mission.Loaded>0 && !mission.Cancelled;
        v.Satellite.Transform=new(turn,satellite);
        bool sunlight=!free||OrbitalMotion.Sunlit(now,mission.Orbit);
        var solar=turn.Transposed()*MorningStar;
        v.Animate(fold,mission.Retired||world.WeatherOffline?0:Mathf.Atan2(solar.Z,solar.Y),Mathf.SmoothStep(0,.38f,ascent),
            lift&&!split,reduced,mission.Dispatched>0 && mission.Loaded==0);
        v.UpperThrust(split&&!free,reduced);

        float chase=Mathf.SmoothStep(0,.58f,ascent);
        Vector3 aim=free?satellite:split?base2+up*Mathf.Lerp(-.49f,1.88f,chase):foot+up*2.91f;
        float dist=Mathf.Lerp(13.35f,8.6f,chase)-1.35f*drift;
        var pivot=free?frame:Basis.Identity;
        float pitch=-.157f-.063f*ignition;
        if(mode==WeatherView.Shore){aim=up*2.7f;dist=14;pivot=Basis.Identity;}
        if(mode==WeatherView.Delivery){aim=v.Truck.Position+up*.7f;dist=4.9f;pivot=Basis.Identity;}
        if(mode==WeatherView.Booster && v.Booster.Visible){aim=rest+up*1.7f;dist=8;pivot=Basis.Identity;}
        if(mode==WeatherView.Overview){aim=BayOrigin;dist=350;pivot=Basis.Identity;pitch=0;}
        if(mode==WeatherView.Chase && free)pitch=-.68f;
        if(mode==WeatherView.Chase && split && !free)pitch=-.22f-.46f*ascent;
        var rig=pivot*new Basis(up,spin.X)*new Basis(Vector3.Right,Math.Clamp(pitch+spin.Y,-1.568f,1.568f));
        var eye=aim+rig.Z*(dist/zoom);
        if(mode==WeatherView.Horizon)
        {
            eye=new(-3,1.18f,5);
            // Fixed on the shore. The craft sweeps through this field of view.
            var toward=(up*(BayRadius*.31f)-eye).Normalized();
            rig=Basis.LookingAt(toward,Vector3.Forward)*
                new Basis(up,spin.X)*new Basis(Vector3.Right,spin.Y);
        }
        else if(eye.DistanceTo(BayOrigin)<BayRadius+.59f)
        {
            eye=BayOrigin+(eye-BayOrigin).Normalized()*(BayRadius+.59f);
            rig=Basis.LookingAt((aim-eye).Normalized(),rig.Y);
        }
        float focal=mode==WeatherView.Horizon?1.2f*zoom:1.19f;
        var centre=Size*new Vector2(.54f,.469f);
        BeginPassage(world,centre,rig,eye,focal);
        float near=mode==WeatherView.Overview?.5f:.048f;
        _observer.SetFrustum(Size.Y*near/_focal,South2(Size/2-centre)*near/_focal,near,750);
        WeatherFocus=ToScreen(rig.Transposed()*(aim-eye));
        float height=eye.DistanceTo(BayOrigin)-BayRadius;
        _keyLight.LightEnergy=(!sunlight && mode==WeatherView.Chase)?.015f:1.55f;
        _keyLight.ShadowEnabled=mode!=WeatherView.Overview;
        var planet=rig.Transposed()*(BayOrigin-eye);
        _centers[2]=planet;_worldRadii[2]=BayRadius;
        _radii[2]=_focal*BayRadius/Mathf.Sqrt(Math.Max(.1f,planet.LengthSquared()-BayRadius*BayRadius));
        _points[2]=ToScreen(planet);
        _localFrames[2]=new Basis(new Quaternion(BayNormal,up));
        PaintGlobe(world,2,MorningStar,(float)((now%World.YearSeconds)/(double)World.DaySeconds),false);
        // The shell below the shoreline camera would otherwise cover the whole launch pad.
        _globes[2].GetChild<Node3D>(1).Visible=height>9;
        _globes[2].GetChild<Node3D>(2).Visible=height>10;
        _blueAir.Size=Size;
        _blueAir.Visible=height<24;
        if(_blueAir.Visible)
        {
            _airMaterial.SetShaderParameter("east",rig.X);
            _airMaterial.SetShaderParameter("up",rig.Y);
            _airMaterial.SetShaderParameter("back",rig.Z);
            _airMaterial.SetShaderParameter("size_px",Size);
            _airMaterial.SetShaderParameter("axis_px",centre);
            _airMaterial.SetShaderParameter("focal",_focal);
            _airMaterial.SetShaderParameter("air",1-Mathf.SmoothStep(1,24,height));
        }
        foreach(var part in WeatherParts)
        {
            var node=WeatherNode(part);
            if(node.Visible)v.Detail(node,4*_focal/Math.Max(.1f,eye.DistanceTo(node.Position)));
        }
    }
}

