using Godot;
using Cosmos.Core;
using System;

internal sealed partial class IceKit
{
    private readonly SubViewport _viewport;
    private readonly Carrier _fleet;
    private readonly MeshInstance3D _planet,_sky,_field,_lanes;
    private readonly ShaderMaterial _globePaint=new(),_skyPaint=new(),_groundPaint=new();
    private readonly DirectionalLight3D _sun=new()
    {
        LightColor=new("fff0d6"),LightEnergy=1.44f,ShadowEnabled=true,LightCullMask=1,
        DirectionalShadowMaxDistance=80,ShadowBias=.026f,ShadowNormalBias=.44f
    };
    private readonly DirectionalLight3D _fill=new(){LightColor=new("8dcafe"),LightEnergy=.33f};
    internal Camera3D Camera {get;}=new(){Current=true,Fov=39,KeepAspect=Camera3D.KeepAspectEnum.Height};
    private IceMission _mission=null!;
    private long _now;
    private View _view;
    private Part _focus;
    private float _yaw,_pitch,_zoom;
    private Vector2 _pan;
    private bool _guides,_surface;
    private int _mode;
    private Vector3 _light;
    private Transform3D _pad;
    private readonly ArrayMesh _terrain;
    private readonly MeshInstance3D[] _footprints=new MeshInstance3D[10];
    private static readonly Vector3 Starlight=new Vector3(.89f,-.39f,-.49f).Normalized();

    internal IceKit(SubViewport viewport)
    {
        _viewport=viewport;
        viewport.OwnWorld3D=true;
        viewport.TransparentBg=false;
        Camera.Environment=new Godot.Environment{
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("060c1b"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightSkyContribution=0,AmbientLightColor=new("9fbada"),AmbientLightEnergy=.43f
        };
        viewport.AddChild(Camera);
        viewport.AddChild(_sun);viewport.AddChild(_fill);
        var scene=new Node3D{Name="PolarExpedition"};
        viewport.AddChild(scene);
        _fleet=new Carrier(scene);
        MeshInstance3D Body(string name,Mesh mesh,Material paint)
        {
            var unit=new MeshInstance3D{Name=name,Mesh=mesh,MaterialOverride=paint,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            scene.AddChild(unit);
            return unit;
        }
        _globePaint.Shader=new Shader{Code=WorldNoise+WorldIce};
        _skyPaint.Shader=new Shader{Code=SkyProgram};
        _groundPaint.Shader=new Shader{Code=WorldNoise+Snow};
        _sky=Body("FarStars",new SphereMesh{Radius=2700,Height=5400,RadialSegments=48,Rings=23},_skyPaint);
        _planet=Body("TargetWorld",new SphereMesh{Radius=Radius,Height=Radius*2,RadialSegments=288,Rings=143},_globePaint);
        _terrain=OrbitalModels.IceField();
        _field=Body("TerminalRidge",_terrain,_groundPaint);
        _field.CastShadow=GeometryInstance3D.ShadowCastingSetting.On;
        var orbit=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoColor=new("638dab")};
        var pass=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,AlbedoColor=new("81f6d4")};
        _lanes=Body("OrbitalGuides",OrbitalModels.IceTracks(false),orbit);
        var patch=OrbitalModels.IceTracks(true);
        for(int i=0;i<_footprints.Length;i++)_footprints[i]=Body("Swath"+i,patch,pass);
    }
    internal bool Has(Part part)=>_fleet.Present[(int)part];
    internal int Lod(Part part)=>_fleet.Levels[(int)part];
    internal Vector3 Anchor(Part part)
    {
        var pose=_fleet.Poses[(int)part];
        return pose*(Vector3.Up*(part switch
        {
            Part.Lander=>Ruined(_mission)?.36f:2.32f,
            Part.Rover=>.71f,
            Part.Capsule=>.74f,
            _=>0
        }));
    }
    internal Vector2 Screen(Part p)=>!Has(p)||Camera.IsPositionBehind(Anchor(p))?new(-999,-999):Camera.UnprojectPosition(Anchor(p));
    internal bool SiteVisible
    {
        get
        {
            if(!Has(Part.Site)||_surface||Turntable)return false;
            var point=Anchor(Part.Site);
            var pixel=Screen(Part.Site);
            return (Camera.Position-point).Dot(_pad.Basis.Y)>0&&pixel.X>=0&&pixel.Y>=0&&
                pixel.X<_viewport.Size.X&&pixel.Y<_viewport.Size.Y;
        }
    }
    private static bool Ruined(IceMission m)=>m.WreckedAt>0;
    internal bool Turntable {get;set;}

    internal void Sync(IceMission mission,long now,View view,Part focus,float yaw=0,float pitch=0,float zoom=1,
        bool guides=false,Vector2 pan=default)
    {
        _mission=mission;_now=now;_view=view;_focus=focus;
        _yaw=yaw;_pitch=pitch;_zoom=zoom;_pan=pan;_guides=guides;
        _pad=Orbit((float)mission.Longitude,Radius);
        _fleet.Locate(mission,now,false);
        var target=Has(focus)?focus:view==View.Ground?Part.Site:Has(Part.Mother)?Part.Mother:Part.Planet;
        bool around=view==View.Orbit||target==Part.Planet;
        bool atSite=target==Part.Site || target is Part.Lander or Part.Rover or Part.Capsule &&
            Anchor(target).DistanceTo(_pad.Origin)<21;
        _surface=!around&&atSite;
        _planet.Visible=!_surface&&!Turntable;
        _field.Visible=_surface&&!Turntable;
        _sky.Visible=!Turntable&&_mode==0;
        _field.Transform=_pad;
        _skyPaint.SetShaderParameter("surface_scene",_surface);
        _skyPaint.SetShaderParameter("up_axis",_pad.Basis.Y);
        _skyPaint.SetShaderParameter("rock",mission.Target==5);
        _globePaint.SetShaderParameter("rock",mission.Target==5);
        _groundPaint.SetShaderParameter("rock",mission.Target==5);
        _lanes.Visible=around&&guides&&mission.Launched>0;
        for(int i=0;i<_footprints.Length;i++)
        {
            var patch=_footprints[i];
            patch.Visible=false;
            if(!around||!guides||i>=mission.Scans.Count)continue;
            var scan=mission.Scans[i];
            if(!scan.Success)continue;
            // Core cells are 4 longitudes by 3 pointing bands. A later pass
            // over the same cell coincides exactly, even after reloading.
            float centre=(float)mission.Longitude+(scan.Cell%4-3)*Mathf.Pi*.5f;
            float latitude=(scan.Cell/4-2)*.33f;
            if(mission.Target==5){centre=(float)mission.Longitude;latitude=0;}
            var axis=Frame(centre)*new Basis(Vector3.Right,latitude);
            patch.Transform=new(axis,axis.Y*(Radius+.74f));
            if(scan.Site==mission.Site)patch.Transform=_pad*At((float)mission.LandingX,.74f,0);
            patch.Visible=true;
        }
        var axes=_fleet.Poses[(int)target].Basis;
        var pivot=Anchor(target);
        float azimuth=.57f,elevation=.48f;
        float distance=target switch
        {
            Part.Mother=>32,Part.Probe=>11.5f,Part.Capsule=>4.55f,Part.Lander=>12.4f,
            Part.Rover=>5.46f,_=>24
        };
        if(around)
        {
            float a=target==Part.Planet?(float)mission.Longitude:Mathf.Atan2(pivot.X,pivot.Z);
            axes=new Basis(Vector3.Up,a);
            pivot=Vector3.Zero;
            distance=Mathf.Max(924,Anchor(target).Length()*1.53f);
            azimuth=-.52f;elevation=.37f;
        }
        else if(_surface)
        {
            axes=_pad.Basis;
            azimuth=target==Part.Rover?(mission.Deployed?.58f:1.52f):.84f;
            elevation=target==Part.Rover?.182f:.132f;
            if(target==Part.Site){pivot=_pad*new Vector3(5.5f,1.38f,0);azimuth=.23f;distance=19;elevation=.112f;}
            if(target==Part.Lander&&Ruined(mission))distance=10;
            if(target==Part.Rover&&mission.Phase==IcePhase.Unload&&!Turntable)
            {
                // Both sockets and the moving tin must stay inside the frame.
                pivot=_pad*new Vector3(1.21f,2.28f,0);
                azimuth=.38f;elevation=.14f;distance=12.7f;
            }
        }
        else if(target==Part.Mother)
            pivot-=axes.Y*(mission.Released==0&&Has(Part.Lander)?1.1f:0);
        else if(target==Part.Capsule)
            elevation=-.33f;
        else if(target==Part.Lander)
            elevation=.11f;
        float v=Mathf.Clamp(elevation+pitch,_surface&&!Turntable?.038f:-1.56f,1.56f);
        if(Turntable&&Mathf.Abs(pitch)>1.23f)v=Mathf.Sign(pitch)*1.56f;
        var orbit=axes*new Basis(Vector3.Up,azimuth+yaw)*new Basis(Vector3.Right,-v);
        float range=distance*Mathf.Clamp(zoom,.45f,3);
        if(around)range=Mathf.Max(Radius+55,range);
        Vector3 shift=(-orbit.X*pan.X+orbit.Y*pan.Y)*(range*2*Mathf.Tan(Mathf.DegToRad(Camera.Fov)*.5f)/Math.Max(1,_viewport.Size.Y));
        var eye=pivot+shift+orbit.Z*range;
        if(_surface&&!Turntable)
        {
            var inv=_pad.AffineInverse();
            var focusAt=inv*(pivot+shift);
            var local=inv*eye;
            float lift=0;
            for(int k=1;k<=32;k++)
            {
                float u=k/32f;
                var q=focusAt.Lerp(local,u);
                lift=Mathf.Max(lift,(Ground(q.X,q.Z)+.32f*u-q.Y)/u);
            }
            if(lift>0)
            {
                eye+=axes.Y*lift;
                orbit=Basis.LookingAt(pivot+shift-eye,axes.Y);
            }
        }
        else if(!Turntable&&eye.Length()<Radius+1)eye=eye.Normalized()*(Radius+1);
        Camera.Near=around?1.2f:Mathf.Min(.15f,.005f*range);
        SpaceArt.Backdrop(Camera,_sky,range,2700,3400);
        Camera.Transform=new(orbit,eye);
        _sky.Position=eye;
        _sun.DirectionalShadowMaxDistance=around?range*1.6f:Mathf.Max(19,range*1.8f);
        _sun.ShadowEnabled=!around;
        var sun=mission.Target==5?new Vector3(.78f,-.46f,.43f).Normalized():Starlight;
        Illuminate(Turntable?axes*new Vector3(.53f,.72f,.45f).Normalized():sun);
    }

    private void Illuminate(Vector3 light)
    {
        _light=light;
        _sun.LightEnergy=_surface?1.02f:1.24f;
        _sun.LookAt(-light,Vector3.Up);
        _fill.LookAt(new(.68f,-.61f,.83f),Vector3.Up);
        _globePaint.SetShaderParameter("starlight",light);
        _skyPaint.SetShaderParameter("starlight",light);
        var height=_viewport.Size.Y/(2*Mathf.Tan(Mathf.DegToRad(Camera.Fov)*.5f));
        for(int i=1;i<=5;i++)
        {
            if(!_fleet.Present[i])continue;
            var p=(Part)i;
            var centre=Anchor(p);
            _fleet.Shadow[i]=!Turntable&&Sphere(centre,light)<float.PositiveInfinity;
            float distance=Camera.Position.DistanceTo(centre);
            _fleet.Levels[i]=Carrier.Level(_fleet.Levels[i],Span(p)*height/Mathf.Max(.01f,distance));
        }
        _fleet.Solo=Turntable?_focus:Part.None;
        _fleet.Draw(_mission,_now,light);
    }
    private static float Sphere(Vector3 o,Vector3 d)
    {
        float b=-o.Dot(d);
        if(b<=0)return float.PositiveInfinity;
        // b is positive ray travel to the foot of the perpendicular.
        float disc=Radius*Radius-(o+b*d).LengthSquared();
        return disc<0?float.PositiveInfinity:b-Mathf.Sqrt(disc);
    }
    internal Part Pick(Vector2 pixels)
    {
        var o=Camera.ProjectRayOrigin(pixels);
        var d=Camera.ProjectRayNormal(pixels);
        float item=_fleet.Pick(o,d,out Part part);
        if(Turntable)return part;
        if(_surface)
        {
            var inv=_pad.AffineInverse();
            var floor=OrbitalModels.StationHit(_terrain,inv*o,inv.Basis*d);
            return floor<item?Part.Site:part;
        }
        float world=Sphere(o,d);
        if(world>=item)return part;
        return (o+d*world).DistanceTo(Anchor(Part.Site))<14?Part.Site:Part.Planet;
    }
    internal void Diagnostics(int mode)
    {
        if(mode is <0 or >3)throw new ArgumentOutOfRangeException(nameof(mode));
        _mode=mode;
        _fleet.Diagnostics(mode);
        _globePaint.SetShaderParameter("inspection",mode);
        _groundPaint.SetShaderParameter("inspection",mode);
        _sky.Visible=mode==0;
        if(_mission!=null)_fleet.Draw(_mission,_now,_light);
    }
}
