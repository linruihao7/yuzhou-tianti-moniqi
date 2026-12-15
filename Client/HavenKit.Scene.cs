using Godot;
using Cosmos.Core;
using System;

internal sealed partial class HavenKit
{
    private readonly SubViewport _view;
    private readonly Rig _rig;
    private readonly DirectionalLight3D _sun=new(){LightColor=new("ffebcd"),LightEnergy=1.12f,LightCullMask=1,
        ShadowBias=.017f,ShadowNormalBias=.41f,ShadowEnabled=true};
    private readonly DirectionalLight3D _bounce=new(){LightColor=new("92c3fa"),LightEnergy=.66f};
    private readonly ShaderMaterial _sea=new(){Shader=new Shader{Code=CloudWorld}};
    private readonly ShaderMaterial _stars=new(){Shader=new Shader{Code=Firmament}};
    private readonly MeshInstance3D _planet,_sky,_guide;
    private static readonly Vector3 Home=new(146,-276,-228);
    private const float Radius=290;
    private static readonly Transform3D Silver=new(new Basis(Vector3.Right,.13f),new(-212,-22,39));
    private static readonly Transform3D IceField=new(new Basis(Vector3.Right,-.12f),new(263,28,75));
    private Tag _target;
    private View _viewMode;
    private float _yaw,_pitch,_zoom;
    private bool _guides;
    private int _diagnostic;
    private Vector2 _pan;
    private float Focal=>Math.Max(1,_view.Size.Y)/(2*Mathf.Tan(Mathf.DegToRad(Camera.Fov)*.5f));
    internal int LastIndex {get;private set;}
    internal bool Turntable {get;set;}
    internal int StylePreview {get;set;}=-1;
    internal Camera3D Camera {get;}=new(){Current=true,Fov=39,KeepAspect=Camera3D.KeepAspectEnum.Height};
    internal HavenKit(SubViewport viewport)
    {
        _view=viewport;viewport.OwnWorld3D=true;viewport.TransparentBg=false;
        Camera.Environment=new Godot.Environment
        {
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("050a16"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightSkyContribution=0,AmbientLightColor=new("a8bcd8"),AmbientLightEnergy=.56f
        };
        viewport.AddChild(Camera);viewport.AddChild(_sun);viewport.AddChild(_bounce);
        var scene=new Node3D{Name="WheelCity"};viewport.AddChild(scene);
        _rig=new Rig(scene);
        MeshInstance3D Add(string name,Mesh shape,Material paint)
        {
            var item=new MeshInstance3D{Name=name,Mesh=shape,MaterialOverride=paint,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            scene.AddChild(item);return item;
        }
        _sky=Add("Firmament",new SphereMesh{Radius=3000,Height=6000,RadialSegments=36,Rings=18},_stars);
        _planet=Add("Homeworld",new SphereMesh{Radius=Radius,Height=Radius*2,RadialSegments=288,Rings=144},_sea);
        _planet.Position=Home;
        _guide=Add("ApproachGuide",new TorusMesh{InnerRadius=1,OuterRadius=1.0021f,RingSegments=6,Rings=192},
            new StandardMaterial3D{AlbedoColor=new("61a8ba"),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded});
    }
    internal bool Has(Part part,int index=0)=>_rig.Bodies.ContainsKey(new(part,index));
    internal int Lod(Part part,int index=0)=>_rig.Bodies.TryGetValue(new(part,index),out var body)?body.Lod:-1;
    internal Vector3 Anchor(Part part,int index=0)=>_rig.Bodies.TryGetValue(new(part,index),out var body)?body.Centre:Vector3.Zero;
    internal Vector2 Screen(Part p,int index=0)=>Has(p,index)&&!Camera.IsPositionBehind(Anchor(p,index))?
        Camera.UnprojectPosition(Anchor(p,index)):new(-999,-999);
    internal void Sync(World world,View view,Part focus,float yaw=0,float pitch=0,float zoom=1,
        bool guides=false,Vector2 pan=default,int index=0)
    {
        _viewMode=view;_yaw=yaw;_pitch=pitch;_zoom=zoom;_pan=pan;_guides=guides;
        _rig.Locate(world,Transform3D.Identity,Home,Radius,Silver,IceField,preview:Turntable?StylePreview:-1);
        _target=Has(focus,index)?new(focus,index):Centre;
        var h=_rig.Program;
        var body=_rig.Bodies[_target];var part=_target.Id;
        var axes=body.Pose.Basis.Orthonormalized();
        var pivot=body.Centre;
        float azimuth=.61f,elevation=.53f;
        int surface=part is Part.Site or Part.Store or Part.Landmark?_target.Index:
            part==Part.Person?h.People[_target.Index].Location:1;
        float distance=part switch
        {
            Part.City=>h.Modules.Count switch{0=>40,1=>67,2=>89,_=>112},
            Part.Module=>58+_target.Index*19,Part.Ship=>12.8f,Part.Person=>Turntable?.46f:Mathf.Lerp(.78f,1.24f,Mathf.Clamp((body.Pose.Basis.X.Length()-.97f)/.84f,0,1)),
            Part.Berth=>Turntable?14.4f:12.7f,Part.Window=>6.85f,Part.Landmark=>17.7f,
            Part.Store=>16.3f,_=>45.5f
        };
        switch(part)
        {
            case Part.City:
                if(!Turntable&&pan!=default&&view==View.Close)
                    pan.Y-=_view.Size.Y*(h.Modules.Count==0?.046f:.108f);
                break;
            case Part.Window:azimuth=-.24f;elevation=.294f;break;
            case Part.Person:
                if(h.People[_target.Index].Age(world.Seconds)<2)
                {
                    azimuth=-.17f;elevation=.53f;distance=Turntable?.69f:.76f;
                }
                else {azimuth=-.31f;elevation=Turntable?.14f:.337f;}
                break;
            case Part.Site:
                azimuth=-.54f;elevation=.68f;
                if(!Turntable&&pan!=default&&view==View.Close)pan.Y-=_view.Size.Y*.059f;
                break;
            case Part.Landmark:azimuth=.55f;elevation=.37f;break;
            case Part.Store:azimuth=-.51f;elevation=.44f;break;
            case Part.Ship:azimuth=.55f;elevation=.31f;break;
            case Part.Berth:azimuth=-.78f;elevation=.46f;pivot-=axes.Z*2.17f;break;
            case Part.Module:
                // Watch the spokes pass a fixed meridian. Only a resident or
                // window camera rides the wheel and keeps the horizon level.
                axes=Basis.Identity;azimuth=-.32f;elevation=.64f;break;
        }
        _guide.Visible=guides&&!Turntable;
        _guide.Transform=Scale(At(0,13,0),14);
        if(surface>=2)_guide.Transform=Scale(_rig.Surfaces[surface],69);
        if(view==View.Orbit&&!Turntable)
        {
            if(surface>=2)
            {
                pivot=_rig.Surfaces[surface].Origin;axes=_rig.Surfaces[surface].Basis;distance=226;
                azimuth=.42f;elevation=.84f;
            }
            else
            {
                axes=Basis.Identity;pivot=Home;distance=1060;azimuth=.25f;elevation=.68f;
                var normal=Vector3.Right.Cross(Home).Normalized();
                _guide.Transform=Scale(new Transform3D(new Basis(new Quaternion(Vector3.Up,normal)),Home),Home.Length());
            }
        }
        if(view==View.Wide&&!Turntable)
        {
            axes=Basis.Identity;pivot=new(51,14,14);
            distance=799;azimuth=.965f;elevation=.47f;
        }
        var tilt=Mathf.Clamp(elevation+pitch,surface>=2&&!Turntable&&view==View.Close?.079f:-1.565f,1.565f);
        if(Turntable&&Mathf.Abs(pitch)>1.23f)tilt=Mathf.Sign(pitch)*1.565f;
        float range=distance*Mathf.Clamp(zoom,.34f,3.7f);
        var orbit=axes*new Basis(Vector3.Up,azimuth+yaw)*new Basis(Vector3.Right,-tilt);
        var shift=(-orbit.X*pan.X+orbit.Y*pan.Y)*(range/Focal);
        var eye=pivot+shift+orbit.Z*range;
        if(!Turntable)
        {
            if(eye.DistanceTo(Home)<Radius+.76f)eye=Home+(eye-Home).Normalized()*(Radius+.76f);
            for(int i=2;i<4;i++)
            {
                var frame=_rig.Surfaces[i];
                if(eye.DistanceTo(frame.Origin)>62)continue;
                var local=frame.AffineInverse()*eye;
                if(local.Y>0&&Mathf.Abs(local.X)<17&&Mathf.Abs(local.Z)<17)
                    local.Y=Mathf.Max(local.Y,Rig.Platform+.04f);
                else local=local.Normalized()*61;
                eye=frame*local;
            }
            var aim=(pivot+shift-eye).Normalized();
            if(aim.Dot(-orbit.Z)<.99999f)orbit=Basis.LookingAt(aim,Mathf.Abs(aim.Dot(orbit.Y))>.998f?orbit.X:orbit.Y);
        }
        Camera.Transform=new(orbit,eye);
        Camera.Near=Mathf.Clamp(range*.0029f,.005f,1.39f);SpaceArt.Backdrop(Camera,_sky,range,3000,3600);
        _sky.Position=eye;_sky.Visible=!Turntable&&_diagnostic==0;_planet.Visible=!Turntable;
        _sun.ShadowEnabled=view==View.Close;
        _sun.DirectionalShadowMaxDistance=Mathf.Clamp(range*1.94f,3,315);
        _rig.Solo=Turntable?_target:default;_rig.Selected=view==View.Close?_target:default;
        float t=(world.Seconds-h.Start)/(float)World.DaySeconds;
        _sea.SetShaderParameter("spin",Mathf.Tau*((world.Seconds-h.Start)%(31*World.DaySeconds))/(31f*World.DaySeconds));
        float phase=Turntable?.47f:Mathf.Tau*(t%113)/113+.47f;
        var light=(-Home.Normalized()*Mathf.Cos(phase)+Home.Cross(Vector3.Back).Normalized()*Mathf.Sin(phase)).Normalized();
        Illuminate(light);
    }
    private void Illuminate(Vector3 dir)
    {
        _sun.LookAt(-dir,Mathf.Abs(dir.Y)>.97f?Vector3.Back:Vector3.Up);
        _bounce.LookAt(new Vector3(-.62f,.73f,.47f),Vector3.Up);
        _stars.SetShaderParameter("sun",dir);_sea.SetShaderParameter("sun",dir);
        _rig.Render(Camera.Position,Focal,dir);
    }
    internal Part Pick(Vector2 pixel)
    {
        var o=Camera.ProjectRayOrigin(pixel);var d=Camera.ProjectRayNormal(pixel);
        var hit=_rig.Pick(o,d,out var tag);
        if(_planet.Visible&&Intersect(o,d,Home,Radius)<hit)tag=default;
        LastIndex=tag.Index;
        return tag.Id;
    }
    internal void Diagnostics(int mode)
    {
        if(mode is <0 or >3)throw new ArgumentOutOfRangeException(nameof(mode));
        _diagnostic=mode;_rig.Diagnostics(mode);_sea.SetShaderParameter("inspection",mode);
        _sky.Visible=mode==0&&!Turntable;
        // The simulation may already be at the next date. Locations and
        // mesh submission must be rebuilt together by the next Sync.
    }
}
