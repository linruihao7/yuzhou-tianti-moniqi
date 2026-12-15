using Cosmos.Core;
using Godot;
using System;

internal sealed partial class ForgeKit
{
    private readonly SubViewport _view;
    private readonly Rig _rig;
    private readonly DirectionalLight3D _sun=new(){LightColor=new("ffecd1"),LightEnergy=1.18f,
        ShadowEnabled=true,LightCullMask=1,ShadowBias=.017f,ShadowNormalBias=.46f};
    private readonly DirectionalLight3D _bounce=new(){LightColor=new("93c6ff"),LightEnergy=.52f};
    private readonly ShaderMaterial _planetPaint=new(),_skyPaint=new();
    private readonly MeshInstance3D _planet,_sky,_guide;
    private static readonly Vector3 Home=new(16,-283,-185),Key=new Vector3(-.49f,.74f,.47f).Normalized();
    private const float Radius=272;
    private static readonly Transform3D MineFrame=At(-237,36,74);
    private World _world=null!;
    private Tag _target;
    private View _framing;
    private float _yaw,_pitch,_zoom;
    private bool _guides;
    private int _mode;
    private Vector2 _pan;
    internal int LastIndex {get;private set;}
    internal bool Turntable {get;set;}
    internal int StylePreview {get;set;}=-1;
    internal Camera3D Camera {get;}=new(){Current=true,Fov=39,KeepAspect=Camera3D.KeepAspectEnum.Height};
    internal ForgeKit(SubViewport viewport)
    {
        _view=viewport;
        viewport.OwnWorld3D=true;viewport.TransparentBg=false;
        Camera.Environment=new Godot.Environment{
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("050a16"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightSkyContribution=0,AmbientLightColor=new("acbdd4"),AmbientLightEnergy=.41f};
        viewport.AddChild(Camera);viewport.AddChild(_sun);viewport.AddChild(_bounce);
        var scene=new Node3D{Name="MineralRoute"};
        viewport.AddChild(scene);_rig=new Rig(scene);
        MeshInstance3D Add(string name,Mesh shape,Material paint)
        {
            var p=new MeshInstance3D{Name=name,Mesh=shape,MaterialOverride=paint,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            scene.AddChild(p);return p;
        }
        _skyPaint.Shader=new Shader{Code=Stars};
        _planetPaint.Shader=new Shader{Code=Atmosphere+Regolith+Oceans};
        _sky=Add("Backdrop",new SphereMesh{Radius=3300,Height=6600,RadialSegments=40,Rings=20},_skyPaint);
        _planet=Add("CapeSea",new SphereMesh{Radius=Radius,Height=2*Radius,RadialSegments=288,Rings=144},_planetPaint);
        _planet.Position=Home;
        _guide=Add("OrbitalReference",new TorusMesh{InnerRadius=1,OuterRadius=1.0017f,RingSegments=6,Rings=192},
            new StandardMaterial3D{AlbedoColor=new("5c9ead"),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded});
    }
    internal bool Has(Part part,int index=0)=>_rig.Has(new(part,index));
    internal int Lod(Part part,int index=0)=>Has(part,index)?_rig.Bodies[new Tag(part,index).Slot].Lod:-1;
    internal Vector3 Anchor(Part part,int index=0)=>Has(part,index)?_rig.Bodies[new Tag(part,index).Slot].Centre:Vector3.Zero;
    internal Vector2 Screen(Part p,int index=0)=>!Has(p,index)||Camera.IsPositionBehind(Anchor(p,index))?
        new(-999,-999):Camera.UnprojectPosition(Anchor(p,index));
    internal void Sync(World world,View view,Part focus,float yaw=0,float pitch=0,float zoom=1,
        bool guides=false,Vector2 pan=default,int index=0)
    {
        var f=world.Forge!;
        _world=world;_yaw=yaw;_pitch=pitch;_zoom=zoom;_guides=guides;_pan=pan;_framing=view;
        _rig.Locate(f,world.Seconds,MineFrame,Transform3D.Identity,Home,Radius,preview:Turntable?StylePreview:-1);
        _target=new(focus,index);
        if(!_rig.Has(_target))_target=new(f.Silver?Part.Silver:Part.Rock);
        var tag=_target;var id=tag.Id;
        var body=_rig.Bodies[tag.Slot];
        var axes=body.Pose.Basis;
        var pivot=body.Centre;
        bool surface=id is Part.Mine or Part.Base;
        bool rock=id is Part.Mine or Part.Base or Part.Rock or Part.Silver or Part.Lift or Part.Climber;
        float azimuth=.54f,elevation=.34f;
        float distance=id switch
        {
            Part.Mine=>26,Part.Base=>22,Part.Rock=>112,Part.Silver=>195,Part.Lift=>86,Part.Climber=>8.4f,
            Part.Port=>f.Active>0?194:95,Part.Module=>6.5f,Part.Berth=>11,
            Part.Fuel=>21,Part.Solar=>53,Part.Refinery=>31,Part.Depot=>25,
            Part.Yard=>38,Part.Hull=>23.3f,_=>20.8f
        };
        switch(id)
        {
            case Part.Rock:case Part.Silver:elevation=.87f;azimuth=.28f;break;
            case Part.Mine:azimuth=-.27f;elevation=.42f;break;
            case Part.Yard:case Part.Hull:azimuth=.33f;elevation=.36f;break;
            case Part.Base:azimuth=-.67f;elevation=.31f;break;
            case Part.Depot:azimuth=-.78f;elevation=.34f;break;
            case Part.Ferry:case Part.Ship:
                elevation=.17f;azimuth=-.48f;
                if(f.Ships[tag.Index].Leg is ForgeLeg.Lock or ForgeLeg.Unload or ForgeLeg.Approach)
                {elevation=-.22f;azimuth=.26f;pivot+=axes.X*1.39f;distance=24;}
                break;
            case Part.Lift:azimuth=-.42f;elevation=.13f;if(pan!=default)distance*=1.24f;break;
            case Part.Climber:azimuth=.64f;elevation=.32f;break;
            case Part.Module:case Part.Berth:azimuth=1.12f;elevation=.36f;break;
            case Part.Port:azimuth=-.4f;elevation=.37f;pivot+=axes.Y*(f.Active>0?10:0);break;
        }
        _guide.Visible=guides&&!Turntable;
        _guide.Transform=Scale(new Transform3D(_rig.Planet.Basis,MineFrame.Origin),f.Silver?95:54);
        if(view==View.Orbit&&!Turntable)
        {
            if(rock)
            {
                pivot=MineFrame.Origin;distance=f.Silver?292:165;
                axes=_rig.Planet.Basis;azimuth=.53f;elevation=.49f;
            }
            else
            {
                pivot=Home;distance=1020;
                axes=Basis.Identity;azimuth=-.31f;elevation=.71f;
                _guide.Transform=Scale(new Transform3D(new Basis(Vector3.Right,-.992f),Home),Home.Length());
            }
        }
        else if(view==View.Wide&&!Turntable)
        {
            axes=Basis.Identity;pivot=new(-105,-19,0);
            distance=453;elevation=.41f;azimuth=.35f;
        }
        var tilt=Mathf.Clamp(elevation+pitch,surface&&!Turntable&&view==View.Close?.075f:-1.56f,1.56f);
        if(Turntable&&Mathf.Abs(pitch)>1.23f)tilt=Mathf.Sign(pitch)*1.56f;
        float range=distance*Mathf.Clamp(zoom,.35f,3.6f);
        var orbit=axes*new Basis(Vector3.Up,azimuth+yaw)*new Basis(Vector3.Right,-tilt);
        var shift=(-orbit.X*pan.X+orbit.Y*pan.Y)*(range/Focal);
        var eye=pivot+shift+orbit.Z*range;
        if(!Turntable)
        {
            if(eye.DistanceTo(Home)<Radius+1)eye=Home+(eye-Home).Normalized()*(Radius+1);
            if(eye.DistanceTo(MineFrame.Origin)<_rig.Rock.Radius+3)
            {
                var local=_rig.Planet.AffineInverse()*eye;
                if(Mathf.Abs(local.X)<17&&Mathf.Abs(local.Z)<17&&local.Y>0)
                    local.Y=Mathf.Max(local.Y,_rig.Rock.Ground(local.X,local.Z)+.56f);
                else local=local.Normalized()*(_rig.Rock.Radius*(f.Silver?1.08f:1.62f));
                eye=_rig.Planet*local;
            }
            if((eye-pivot-shift).Normalized().Dot(orbit.Z)<.99999f)
                orbit=Basis.LookingAt((pivot+shift-eye).Normalized(),orbit.Y);
        }
        Camera.Transform=new(orbit,eye);Camera.Near=Mathf.Clamp(.004f*range,.045f,1.55f);SpaceArt.Backdrop(Camera,_sky,range,3300,4060);
        _sky.Position=eye;_sky.Visible=!Turntable&&_mode==0;
        _planet.Visible=!Turntable;
        _sun.ShadowEnabled=view==View.Close;
        _sun.DirectionalShadowMaxDistance=Mathf.Clamp(range*1.9f,17,390);
        _rig.Solo=Turntable?_target:default;_rig.Selected=view==View.Close?_target:default;
        _planetPaint.SetShaderParameter("spin",(float)((world.Seconds%World.DaySeconds)*Math.Tau/World.DaySeconds));
        Illuminate(Key);
    }
    private float Focal=>Math.Max(1,_view.Size.Y)/(2*Mathf.Tan(Mathf.DegToRad(Camera.Fov)*.5f));
    private void Illuminate(Vector3 light)
    {
        _sun.LookAt(-light,Mathf.Abs(light.Y)>.95f?Vector3.Back:Vector3.Up);
        _bounce.LookAt(new Vector3(-.62f,.74f,.52f),Vector3.Up);
        _skyPaint.SetShaderParameter("starlight",light);
        _planetPaint.SetShaderParameter("starlight",light);
        _rig.Render(Camera.Position,Focal,light);
    }
    internal Part Pick(Vector2 pixel)
    {
        var o=Camera.ProjectRayOrigin(pixel);
        var d=Camera.ProjectRayNormal(pixel);
        float hit=_rig.Pick(o,d,out var tag);
        if(_planet.Visible&&Blocked(o,d,Home,Radius)<hit)tag=default;
        LastIndex=tag.Index;
        return tag.Id;
    }
    internal void Diagnostics(int mode)
    {
        if(mode is <0 or >3)throw new ArgumentOutOfRangeException(nameof(mode));
        _mode=mode;
        _rig.Diagnostics(mode);_planetPaint.SetShaderParameter("inspection",mode);
        _sky.Visible=mode==0&&!Turntable;
        if(_world!=null)_rig.Render(Camera.Position,Focal,_rig.Light);
    }
    private const string Atmosphere="""
        shader_type spatial;
        render_mode unshaded,cull_back;
        varying vec3 point;
        uniform vec3 starlight;
        uniform float spin;
        uniform int inspection;
        void vertex(){point=VERTEX;}
        """;
    private const string Oceans="""
        float cloud(vec3 p){
            return .52*stone(p)+.27*stone(2.1*p+6.)+.14*stone(4.21*p)+.07*stone(8.5*p);
        }
        void fragment(){
            vec3 n=normalize(point);
            float c=cos(spin),s=sin(spin);
            vec3 d=vec3(n.x*c+n.z*s,n.y,n.z*c-n.x*s);
            float continents=cloud(d*5.6);
            float islands=cloud(d*21.+continents*3.);
            float h=continents*.69+islands*.31;
            vec3 sea=mix(vec3(.016,.107,.218),vec3(.082,.47,.61),smoothstep(.31,.56,h));
            vec3 land=mix(vec3(.083,.204,.186),vec3(.56,.52,.36),smoothstep(.36,.79,islands));
            vec3 ground=mix(sea,land,smoothstep(.548,.574,h));
            float strands=cloud(d*vec3(14.,31.,14.)+cloud(d*7.)*4.);
            float cirrus=cloud(d*84.+strands*5.);
            float weather=smoothstep(.47,.72,strands*.72+cirrus*.28+abs(d.y)*.08);
            vec3 base=mix(ground,vec3(.99,.986,.962),weather*.92);
            float lit=dot(n,starlight);
            float dawn=smoothstep(-.13,.18,lit);
            float rim=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.25);
            float cities=step(.862,stone(d*490.))*smoothstep(.55,.57,h)*(1.-smoothstep(.59,.68,h));
            vec3 night=vec3(.006,.024,.063)+cities*vec3(.84,.57,.32);
            vec3 day=base*(.24+.71*sqrt(max(0.,lit)))+vec3(.065,.147,.26)*rim;
            vec3 glow=mix(vec3(.19,.29,.57),vec3(.28,.71,1.0),dawn);
            ALBEDO=.73*mix(night,day,dawn)+glow*rim*(.27+.36*dawn);
            if(inspection==1)ALBEDO=vec3(1./(1.+max(0.,-VERTEX.z)*.029));
            if(inspection==2)ALBEDO=vec3(.025,.041,.087);
            if(inspection==3)ALBEDO=vec3(.29+.29*lit);
        }
        """;
    private const string Stars="""
        shader_type spatial;
        render_mode unshaded,cull_front,depth_draw_never;
        uniform vec3 starlight;
        varying vec3 ray;
        void vertex(){ray=VERTEX;}
        float seed(vec3 p){p=fract(p*.1031);p+=dot(p,p.yzx+31.32);return fract((p.x+p.y)*p.z);}
        void fragment(){
            vec3 n=normalize(ray);
            float strip=abs(dot(n,normalize(vec3(-.37,.84,-.33))));
            float belt=exp(-strip*6.);
            vec3 sky=vec3(.007,.016,.041)+vec3(.041,.063,.11)*belt;
            for(int j=0;j<3;j++){
                vec3 u=n*(j==0?118.:(j==1?283.:521.));
                float s=seed(floor(u));float d=length(fract(u)-.5);
                float star=smoothstep(.969-.078*belt,.999,s)*(1.-smoothstep(.026,.193,d));
                sky+=star*mix(vec3(.59,.75,1.),vec3(.97,.83,.66),fract(s*64.));
            }
            float k=max(0.,dot(n,starlight));
            ALBEDO=sky+vec3(1.,.68,.35)*(.13*pow(k,21.)+.58*pow(k,427.)+step(.99978,k));
        }
        """;
}
