using System;
using Godot;
using Cosmos.Core;

public partial class VistaSpace
{
    private Node3D? _craftScene,_routes;
    private MeshInstance3D _ferry=null!,_carrier=null!,_habitat=null!,_hub=null!,_probe=null!,_jet=null!;
    private readonly Node3D[] _nearStars=new Node3D[3];
    private readonly Vector2[] _starScreen=new Vector2[3];
    private ShaderMaterial _metal=null!;
    private bool _voyage;
    private Vector2 _vesselPoint;
    private Vector2 _probePoint;
    private float _vesselWidth;
    internal Vector2 VesselPoint=>_vesselPoint;
    internal Vector2 ProbePoint=>_probePoint;
    internal bool VesselAt(Vector2 point)=>_craftScene?.Visible==true &&
        (point-_vesselPoint).Length()<Math.Max(27,_vesselWidth*.94f);
    internal Vector2 StellarPoint(int index)=>_starScreen[index];

    private const string PaintedMetal="""
shader_type spatial;
render_mode unshaded,cull_back;
uniform vec3 key_direction;
uniform vec3 rim_direction;
uniform vec3 bounce_direction;
"""+SpaceFinish.Surface+"""
void vertex(){coat_point=VERTEX;coat_axis=NORMAL;}
void fragment() {
    vec3 n=normalize(NORMAL);
    vec3 paint=COLOR.rgb;
    float finish_rough=.45;
    coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),paint,n,finish_rough);
    vec3 v=normalize(VIEW);
    vec3 l=normalize(key_direction);
    vec3 rim=normalize(rim_direction);
    float direct=dot(n,l);
    float facing=max(0.,dot(n,v));
    float planet=max(0.,dot(n,bounce_direction));
    float gloss=(COLOR.a<.8 ? 1.:.35)*clamp(1.45-finish_rough,.55,1.);
    float edge=pow(1.-facing,3.);
    float shine=pow(max(0.,dot(n,normalize(v+l))),mix(24.,116.,gloss));
    float heat=max(0.,dot(n,rim));
    vec3 cool=vec3(.22,.31,.46)*(.47+.78*planet);
    vec3 warm=vec3(1.,.926,.793)*sqrt(max(0.,direct))*.91;
    vec3 base=paint*(cool+warm);
    vec3 reflected=vec3(.36,.69,.99)*pow(heat,3.)*(.16+.66*edge);
    vec3 glint=vec3(1.,.91,.75)*(shine*gloss+max(0.,direct)*edge*.64);
    vec3 final_color=base+reflected+glint+vec3(.047,.069,.083)*edge;
    ALBEDO=COLOR.a<.30?min(COLOR.rgb*1.09,vec3(1.)):final_color;
}
""";

    private const string Burn="""
shader_type spatial;
render_mode unshaded,blend_add,depth_draw_never,cull_disabled;
varying vec3 dp;
void vertex(){dp=VERTEX;}
void fragment(){
    float radius=length(dp.yz);
    float t=clamp(.5-dp.x*.5,0.,1.);
    float rim=max(0.,1.-radius/(.3+.11*t));
    float face=abs(dot(normalize(NORMAL),normalize(VIEW)));
    float energy=pow(1.-t,1.55)*(.13+.87*face);
    ALBEDO=mix(vec3(.09,.52,1.),vec3(.85,.99,1.),rim);
    ALPHA=energy;
}
""";

    private readonly int[] _passageDetail=[-1,-1,-1,-1,-1];
    private void PassageDetail(MeshInstance3D body,int slot,string key,float projected)
    {
        int last=_passageDetail[slot];
        int next=IceKit.Carrier.Level(Math.Max(0,last),projected);
        if(last==next)return;
        _passageDetail[slot]=next;
        body.Mesh=SpaceArt.Get(key,next);
    }

    private void PrepareSpacecraft()
    {
        if(_craftScene!=null)return;
        _craftScene=new Node3D{Name="Expedition",Visible=false};
        _scene.AddChild(_craftScene);
        _metal=SpaceFinish.Bind(new ShaderMaterial{Shader=new Shader{Code=PaintedMetal}});
        MeshInstance3D Body(Mesh? mesh,string title)
        {
            var instance=new MeshInstance3D{Mesh=mesh,MaterialOverride=_metal,Name=title,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _craftScene.AddChild(instance);
            return instance;
        }
        _ferry=Body(null,"Ferry");
        _carrier=Body(null,"Freight");
        _habitat=Body(null,"Habitat");
        _hub=Body(null,"Relay");
        _probe=Body(null,"Probe");
        _jet=Body(new SphereMesh{Radius=1,Height=2,Rings=12,RadialSegments=24},"Plume");
        _jet.MaterialOverride=new ShaderMaterial{Shader=new Shader{Code=Burn}};
    }

    private void LeavePassage()
    {
        if(!_voyage)return;
        _voyage=false;
        SetFirmament(0);
        if(_craftScene!=null)_craftScene.Visible=false;
        if(_routes!=null)_routes.Visible=false;
        _focusAt=-1;_lastTime=-1;
    }

    private void BeginPassage(World world,Vector2 centre,Basis frame,Vector3 camera,float focal)
    {
        HideSystem();
        _voyage=true;_view=world;_diagram=0;
        _focal=Size.Y*focal;
        _star.Visible=_lens.Visible=false;
        if(_craftScene!=null)_craftScene.Visible=false;
        if(_routes!=null)_routes.Visible=false;
        for(int i=0;i<5;i++)
        {
            _radii[i]=_worldRadii[i]=0;
            _points[i]=Vector2.One*-11000;
            _centers[i]=Vector3.Zero;
            if(i>0)_globes[i].Visible=false;
        }
        PlaceCamera(centre,frame,camera);
        SetFirmament(1);
        QueueRedraw();
    }

    // Camera distances on a journey are compressed for legibility. The endpoints,
    // order of events, separation and engagement of the vehicles come from Flight.
    private void BackgroundPlanet(World world,int id,Vector3 relative,float radius,Vector3 sun,float time)
    {
        _centers[id]=relative;
        _worldRadii[id]=radius;
        _radii[id]=radius*_focal/Mathf.Sqrt(Math.Max(.1f,relative.LengthSquared()-radius*radius));
        _points[id]=ToScreen(relative);
        Orient(id,time,(world.Seed&1023)*.00019f+world.SystemNumber*1.89f);
        PaintGlobe(world,id,sun,time,false);
    }
    internal void ShowTransfer(World world,Flight f,Vector2 centre,Vector2 spin,float zoom,float scenic,bool quiet)
    {
        PrepareSpacecraft();
        float leg=(float)f.Progress(world.Seconds);
        float coast=(float)f.PassageAt(world.Seconds);
        float phase=f.Stage switch {FlightStage.Orbit=>leg,FlightStage.Docked=>1f,_=>0};
        bool coasting=f.Stage is FlightStage.Survey or FlightStage.Cruise;
        bool arriving=f.Stage is FlightStage.Approach or FlightStage.Descent;
        bool crossing=f.Kind==FlightKind.Passage;
        float advance=f.Stage==FlightStage.Orbit?Mathf.SmoothStep(0,1,leg):
            f.Stage==FlightStage.Docked?1:
            coasting?1-Mathf.SmoothStep(0,.051f,coast):0;
        float release=coasting?Mathf.SmoothStep(0,.051f,coast):0;
        float settle=f.Stage==FlightStage.Descent?leg:f.Stage==FlightStage.Approach?leg*.68f:0;
        bool showStation=phase>0 || f.Stage==FlightStage.Orbit || coasting && coast<.06;
        float yaw=-.56f+spin.X+(quiet?0:Mathf.Sin(scenic*.15f)*.12f)
            +(coasting?.91f*Mathf.SmoothStep(.05f,.88f,coast):0)+(arriving?.83f:0);
        float pitch=-.23f+spin.Y;
        float roll=.144f+(!quiet?.05f*Mathf.Sin(scenic*.19f):0)+.12f*settle;
        var frame=new Basis(Vector3.Up,yaw)*new Basis(Vector3.Right,pitch)*new Basis(Vector3.Back,-roll);
        float distance=(6.81f+advance*1.37f-.92f*settle)/zoom;
        var camera=frame.Z*distance;
        var sun=new Vector3(-.63f,.68f,.41f).Normalized();
        BeginPassage(world,centre,frame,camera,1.26f);
        _craftScene!.Visible=true;
        _metal.SetShaderParameter("key_direction",frame.Transposed()*sun);
        _metal.SetShaderParameter("rim_direction",frame.Transposed()*new Vector3(.68f,.24f,-.69f).Normalized());
        _metal.SetShaderParameter("bounce_direction",new Vector3(-.46f,-.74f,.34f).Normalized());
        // One optical axis, one depth buffer. The hull and probe remain visible
        // against the planet and may be occluded by the station's ring or truss.
        float scale=.845f;
        var pos=new Vector3(-1.147f*advance-(coasting?.21f*release:0),-.13f+.09f*advance,0);
        var axis=new Basis(Vector3.Back,arriving?-.22f-.56f*settle:0)*
            new Basis(Vector3.Up,coasting?.09f*release:0)*
            new Basis(Vector3.Right,.28f+coast*1.09f);
        bool cargo=f.Kind==FlightKind.Supply;
        _ferry.Visible=!cargo;_carrier.Visible=cargo;
        var ship=cargo?_carrier:_ferry;
        ship.Transform=new Transform3D(axis.Scaled(Vector3.One*scale),pos);
        _vesselPoint=ToScreen(frame.Transposed()*(pos-camera));
        _vesselWidth=_focal*1.56f*scale/distance;
        PassageDetail(ship,cargo?1:0,cargo?"FCargo_0":"FFerry_0",_vesselWidth*2);
        _hub.Visible=_habitat.Visible=showStation;
        if(showStation)
        {
            const float stationScale=.79f;
            float gap=coasting?release*9f:f.Stage==FlightStage.Orbit?Mathf.Pow(1-phase,2)*7.7f:0;
            if(!world.Station(f.From.Planet).Active && f.StationParts==0)gap+=.58f;
            // The mating planes coincide only when docking has actually completed.
            var arrival=pos+Vector3.Right*(scale*PassageHull.ShipNose+stationScale*PassageHull.PortLip);
            // Back away along the mating axis first. Only after both collars
            // clear one another does the vehicle turn past the station.
            float traverse=Mathf.SmoothStep(0,1.1f,gap);
            var port=arrival+new Vector3(.69f*gap,.19f*gap*traverse,-gap*1.44f*traverse);
            float viewScale=_focal*stationScale/Mathf.Max(.001f,port.DistanceTo(camera));
            PassageDetail(_hub,2,"FHub_0",4.9f*viewScale);
            PassageDetail(_habitat,3,"FHabitat_0",2.6f*viewScale);
            _hub.Transform=new Transform3D(new Basis(Vector3.Right,-.18f).Scaled(Vector3.One*stationScale),port);
            float rotation=quiet?0:phase*.66f+
                (f.Stage==FlightStage.Docked?leg*3.38f:coasting?4.04f+release*.58f:0);
            _habitat.Transform=new Transform3D(new Basis(Vector3.Right,rotation).Scaled(Vector3.One*stationScale),port);
        }
        _probe.Visible=coasting && f.Stage==FlightStage.Survey;
        _probePoint=Vector2.One*-12000;
        if(_probe.Visible)
        {
            var scout=pos+new Vector3(.74f+leg*2.38f,.77f+.73f*leg,.45f-leg*leg*6.8f);
            var scoutFrame=new Basis(Vector3.Right,.58f+.64f*leg)*new Basis(Vector3.Up,.62f);
            PassageDetail(_probe,4,"FBeacon_0",_focal*.97f/Mathf.Max(.001f,scout.DistanceTo(camera)));
            _probe.Transform=new Transform3D(scoutFrame,scout);
            _probePoint=ToScreen(frame.Transposed()*(scout-camera));
        }
        _jet.Visible=f.Stage==FlightStage.Descent || coasting && coast>.015f && coast<.116f;
        if(_jet.Visible)
        {
            float burn=f.Stage==FlightStage.Descent?.71f:1.11f*Mathf.Sin(Mathf.Pi*(coast-.015f)/.101f);
            float plume=Mathf.Max(.1f,burn);
            _jet.Transform=new Transform3D(axis*Basis.FromScale(new(plume,.243f,.243f)),pos-axis.X*(1.39f*scale+plume));
        }
        if(!arriving && (!coasting || coast<.41f))
        {
            float recede=coasting?Mathf.SmoothStep(.006f,.41f,coast):0;
            BackgroundPlanet(world,f.From.Planet,new Vector3(-14f-12*recede,-43.7f+32*recede,-74f),
                43.6f*(1-.98f*recede),sun,scenic+19+phase*7);
        }
        if(arriving || coasting && coast>(crossing?.70f:.038f) && (!crossing || coast>=.41f))
        {
            float gain=arriving?1:Mathf.SmoothStep(crossing?.70f:.038f,1,coast);
            float grow=f.Stage==FlightStage.Descent?1+leg:f.Stage==FlightStage.Approach?leg:0;
            float planetSize=.4f+12.5f*gain+grow*14.4f;
            var site=world.Sector(f.To.System);
            BackgroundPlanet(site,f.To.Planet,new Vector3(24.8f-10*gain-4*grow,11-7f*gain-grow*21.5f,-73),
                planetSize,sun,scenic+2+leg*4);
        }
    }

    internal void ShowLights(World sector,PortAddress place,Vector2 centre,Vector2 spin,float zoom,float time)
    {
        int id=place.Planet;
        Orient(id,time,(sector.Seed&1023)*.00019f);
        var location=_localFrames[id]*_harbours[sector.SystemNumber,id,place.Region];
        var anchor=new Basis(Vector3.Up,Mathf.Atan2(location.X,location.Z))*
            new Basis(Vector3.Right,-Mathf.Asin(location.Y))*new Basis(Vector3.Up,.13f)*
            new Basis(Vector3.Right,-.09f);
        var frame=anchor*new Basis(Vector3.Up,spin.X)*new Basis(Vector3.Right,spin.Y);
        float radius=Size.Y*.356f*zoom;
        float distance=Mathf.Sqrt(1+Mathf.Pow(Size.Y*1.33f/radius,2));
        BeginPassage(sector,centre,frame,frame.Z*distance,1.33f);
        _worldRadii[id]=1;_radii[id]=radius;
        _centers[id]=Vector3.Forward*distance;
        _points[id]=centre;
        var daylight=new Vector3(-.827f,.447f,-.29f).Normalized();
        PaintGlobe(sector,id,anchor*daylight,time,false);
    }

    private void CreateStellarChart()
    {
        if(_routes!=null)return;
        _routes=new Node3D{Visible=false,Name="DistantSuns"};
        _scene.AddChild(_routes);
        for(int i=0;i<3;i++)
        {
            var star=_nearStars[i]=new Node3D();
            _routes.AddChild(star);
            for(int k=0;k<2;k++)
            {
                var original=_systemSun.GetChild<MeshInstance3D>(k);
                var mat=(ShaderMaterial)original.MaterialOverride.Duplicate();
                mat.SetShaderParameter("stellar_tint",i==0?Vector3.One:i==1?new Vector3(.69f,.91f,1.37f):new Vector3(1.22f,.77f,.55f));
                star.AddChild(new MeshInstance3D{MaterialOverride=mat,Mesh=original.Mesh,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
            }
        }
    }
    internal void ShowSignals(World world,Vector2 centre,Vector2 spin,float zoom,float time)
    {
        CreateStellarChart();
        var frame=new Basis(Vector3.Up,.13f+spin.X)*new Basis(Vector3.Right,-.39f+spin.Y);
        float range=6.3f/zoom;
        var camera=frame.Z*range;
        if(world.SystemCount==3)centre.Y+=Size.Y*.046f;
        BeginPassage(world,centre,frame,camera,1.31f);
        _routes!.Visible=true;
        for(int i=0;i<3;i++)
        {
            var star=_nearStars[i];
            star.Visible=i<world.SystemCount;
            if(!star.Visible)continue;
            var loc=world.StellarLocation(i);
            float unit=(float)World.SecondsPerUnit/World.YearSeconds;
            var pos=new Vector3((float)loc.X*unit,(float)loc.Y*unit,0);
            // Rotate the whole triangle around its centre, preserving both
            // distances. The third star clears the two history controls.
            pos=world.SystemCount==2?(pos-new Vector3(.48f,.36f,0))*2.08f:
                (new Basis(Vector3.Back,.380506f)*pos+new Vector3(.345f,-.513f,0))*1.94f;
            var rotation=new Basis(Vector3.Up,time*.032f+.83f*i);
            float size=i switch {0=>.276f,1=>.232f,_=>.196f};
            star.Transform=new Transform3D(rotation.Scaled(Vector3.One*size),pos);
            var cameraPoint=frame.Transposed()*(pos-camera);
            _starScreen[i]=ToScreen(cameraPoint);
            for(int k=0;k<2;k++)
            {
                var mat=(ShaderMaterial)star.GetChild<MeshInstance3D>(k).MaterialOverride;
                mat.SetShaderParameter("eye",rotation.Transposed()*(camera-pos)/size);
                mat.SetShaderParameter("clock_time",time+i*21.21f);
                mat.SetShaderParameter("screen_radius",size*_focal/Math.Max(.01f,-cameraPoint.Z));
                mat.SetShaderParameter("stellar_flux",i==0?1f:i==1?1.1f:.86f);
            }
        }
    }
}
