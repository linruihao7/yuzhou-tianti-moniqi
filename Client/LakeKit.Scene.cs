using Cosmos.Core;
using Godot;
using System;

internal sealed partial class LakeKit
{
    private readonly DirectionalLight3D _sun=new(){LightColor=new("ffe5ba"),LightEnergy=1.19f,
        LightCullMask=1,ShadowBias=.026f,ShadowNormalBias=.54f,ShadowEnabled=true};
    private readonly DirectionalLight3D _bounce=new(){LightColor=new("95caff"),LightEnergy=.41f};
    private readonly MeshInstance3D _land,_sea,_planet,_sky,_clouds,_atmosphere,_guide;
    private readonly ShaderMaterial _ground=new(){Shader=new Shader{Code=Ground}};
    private readonly ShaderMaterial _liquid=new(){Shader=new Shader{Code=Water}};
    private readonly ShaderMaterial _iceworld=new(){Shader=new Shader{Code=Globe}};
    private readonly ShaderMaterial _firmament=new(){Shader=new Shader{Code=Sky}};
    private readonly ShaderMaterial _vapour=new(){Shader=new Shader{Code=Clouds}};
    private readonly ShaderMaterial _limb=new(){Shader=new Shader{Code=Limb}};
    private readonly ShaderMaterial[] _landPaint;
    private readonly ArrayMesh _dryMesh=Relief(false),_wetMesh=Relief(true);
    private readonly Godot.Environment _air=new()
    {
        BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("040914"),
        AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightSkyContribution=0,
        AmbientLightColor=new("a7c4e0"),AmbientLightEnergy=.49f
    };
    internal LakeKit(SubViewport view)
    {
        _view=view;view.OwnWorld3D=true;view.TransparentBg=false;
        Camera.Environment=_air;
        view.AddChild(Camera);view.AddChild(_sun);view.AddChild(_bounce);view.AddChild(_root);
        _landPaint=[_ground,_liquid,_iceworld];
        var day=new Shader{Code=Hardware};var night=new Shader{Code=Hardware+Umbra};
        for(int i=0;i<4;i++)
        {
            var m=_hardware[i]=SpaceFinish.Bind(new ShaderMaterial{Shader=i>=2?night:day});
            m.SetShaderParameter("lit",(i&1)!=0);
            m.SetShaderParameter("shade",i>=2);
        }
        MeshInstance3D Add(string name,Mesh mesh,Material paint)
        {
            var node=new MeshInstance3D{Name=name,Mesh=mesh,MaterialOverride=paint,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _root.AddChild(node);
            return node;
        }
        static SphereMesh Sphere(float r,int n)=>new(){Radius=r,Height=2*r,RadialSegments=n,Rings=n/2};
        _sky=Add("RemoteSky",Sphere(3000,32),_firmament);
        _planet=Add("FarTide",Sphere(Radius,288),_iceworld);
        _land=Add("NorthernRidges",_dryMesh,_ground);
        _land.CastShadow=GeometryInstance3D.ShadowCastingSetting.On;
        _sea=Add("Meltwater",_wetMesh,_liquid);
        _clouds=Add("Front",Sphere(Radius+17.8f,172),_vapour);
        _atmosphere=Add("Atmosphere",Sphere(Radius+8,172),_limb);
        _guide=Add("MirrorTrack",new TorusMesh{InnerRadius=MirrorRadius-.061f,OuterRadius=MirrorRadius+.061f,
            Rings=240,RingSegments=6},new StandardMaterial3D{AlbedoColor=new("69b9ce"),
                ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded});
        _guide.Rotation=new(Mathf.Pi*.5f,0,0);
        _bounce.LookAt(new(.67f,-.59f,.49f),Vector3.Up);
    }
    internal void Sync(World world,View view,Part focus,float yaw=0,float pitch=0,float zoom=1,
        Vector2 pan=default,int index=0)
    {
        if(_world!=world){_pool.Clear();Array.Clear(_bayLod);}
        _world=world;_now=world.Seconds;_mode=view;_yaw=yaw;_pitch=pitch;_zoom=zoom;_pan=pan;
        // A strictly visual day. Exact integer anniversaries share the same
        // stellar direction, including in independent replays and comparisons.
        float phase=.64f+Mathf.Tau*((_now-P.Start)%World.YearSeconds)*4f/World.YearSeconds;
        var sun=new Vector3(-Mathf.Sin(phase),Mathf.Cos(phase),-.36f).Normalized();
        if(Turntable)sun=new Vector3(-.51f,.73f,.39f).Normalized();
        _sunward=sun;
        Locate();
        _target=Has(focus,index)?new(focus,index):Basin;
        var b=_bodies[_target];
        bool site=IsGround(_target.Id);
        bool groundView=(view==View.Shore||view==View.Descent||view==View.Close&&site)&&!Turntable;
        var axes=Basis.Identity;
        var pivot=Centre+Vector3.Up*5.41f;
        float distance=47,azimuth=.041f,elevation=.27f;
        Camera.Fov=42;
        if(view==View.Descent&&!Turntable)
        {
            pivot=Centre+Vector3.Up*2.88f;distance=81;elevation=1.087f;azimuth=-.169f;
        }
        else if(view==View.Orbit&&!Turntable)
        {
            pivot=Vector3.Zero;distance=581;azimuth=-.21f;elevation=.96f;
            if(focus==Part.Belt)
            {
                axes=Incline*new Basis(Vector3.Back,-(index-1)*Mathf.Tau/6);
                distance=629;azimuth=.04f;elevation=.78f;
            }
            if(P.Aim==1&&focus==Part.Mirror)axes=new(Vector3.Back,-Mathf.Pi/2);
        }
        else if((view==View.Close||Turntable)&&_target.Id!=Part.Lake)
        {
            Camera.Fov=39;
            pivot=b.Centre;axes=b.Pose.Basis.Orthonormalized();
            azimuth=.45f;elevation=.44f;
            distance=_target.Id switch
            {
                Part.Mirror=>31.6f,Part.Shade=>33,Part.Coil=>30,Part.Belt=>57,
                Part.Freighter=>7.29f,Part.OldPort=>13.5f,Part.NewPort=>15.1f,
                Part.Town=>18.2f,Part.Farm=>16.1f,Part.Ice=>17.4f,_=>46
            };
            switch(_target.Id)
            {
                case Part.Mirror:elevation=.84f;azimuth=-1.57f;break;
                case Part.Shade:elevation=.8f;azimuth=.47f;break;
                case Part.Coil:elevation=.58f;azimuth=-.56f;break;
                case Part.Belt:elevation=.37f;azimuth=-1.02f;break;
                case Part.Freighter:elevation=.291f;azimuth=.52f;break;
                case Part.OldPort:pivot+=Vector3.Up*.51f;azimuth=.77f;elevation=.35f;break;
                case Part.NewPort:azimuth=-.69f;elevation=.32f;break;
                case Part.Town:azimuth=.62f;elevation=.39f;break;
                case Part.Farm:azimuth=-.57f;elevation=.66f;break;
            }
        }
        float tilt=Mathf.Clamp(elevation+pitch,groundView?.033f:-1.564f,1.564f);
        if(Turntable&&Mathf.Abs(pitch)>=1.5f)tilt=Mathf.Sign(pitch)*1.564f;
        var orbit=axes*new Basis(Vector3.Up,azimuth+yaw)*new Basis(Vector3.Right,-tilt);
        float range=distance*Mathf.Clamp(zoom,.32f,3.75f);
        if(view==View.Orbit&&!Turntable)range=Mathf.Max(range,Radius+50);
        var shift=(-orbit.X*pan.X+orbit.Y*pan.Y)*(range/Focal);
        var eye=pivot+shift+orbit.Z*range;
        if(!Turntable)
        {
            if(eye.Length()<Radius+1)eye=eye.Normalized()*(Radius+1);
            if(eye.Y>100&&eye.X*eye.X+eye.Z*eye.Z<97*97)
                eye.Y=Mathf.Max(eye.Y,Mathf.Max(Height(eye.X,eye.Z),Curve(eye.X,eye.Z)+WaterLevel)+.64f);
            var aim=(pivot+shift-eye).Normalized();
            if(aim.Dot(-orbit.Z)<.99999f)
                orbit=Basis.LookingAt(aim,Mathf.Abs(aim.Dot(orbit.Y))>.998f?orbit.X:orbit.Y);
        }
        Camera.Transform=new(orbit,eye);
        Camera.Near=Mathf.Clamp(range*.021f,.025f,7.7f);
        SpaceArt.Backdrop(Camera,_sky,range,3000,3600);
        bool visible=!Turntable||_target==Basin;
        _land.Visible=_planet.Visible=visible;
        _sea.Visible=visible&&Region.Lake;
        _sea.Position=Vector3.Up*WaterLevel;
        _land.Mesh=_diagnostic==2?Wire(_dryMesh):_dryMesh;
        _sea.Mesh=_diagnostic==2?Wire(_wetMesh):_wetMesh;
        _sky.Position=eye;_sky.Visible=visible&&_diagnostic==0;
        _clouds.Visible=_sky.Visible;_atmosphere.Visible=_sky.Visible&&eye.Length()>Radius+8.5f;
        _guide.Visible=visible&&Guides&&!Turntable&&_diagnostic==0&&P.Mirrors>0;
        _sun.ShadowEnabled=view!=View.Orbit||Turntable;
        _sun.DirectionalShadowMaxDistance=Mathf.Clamp(range*1.87f,8,186);
        Light();
    }

    private static bool IsGround(Part part)=>part is Part.Ice or Part.Lake or Part.OldPort or Part.NewPort or Part.Town or Part.Farm;
    private void Light()
    {
        var sun=_sunward;
        _sun.LookAt(-sun,Mathf.Abs(sun.Y)>.97f?Vector3.Back:Vector3.Up);
        float time=Cycle(7);
        float day=Mathf.SmoothStep(-.14f,.33f,sun.Y);
        bool low=Camera.Position.Y>130&&Camera.Position.Length()<215;
        _air.AmbientLightEnergy=low?.225f+.25f*day:.47f;
        _bounce.LightEnergy=low?.19f+.21f*day:.42f;
        _sky.MaterialOverride=_firmament;
        foreach(var m in _hardware)m.SetShaderParameter("sun",sun);
        foreach(var m in _landPaint)
        {
            m.SetShaderParameter("sun",sun);
            m.SetShaderParameter("tide",WaterLevel);
            m.SetShaderParameter("snow",Region.IceLine*.01f);
            m.SetShaderParameter("green",Region.Green*.01f);
            m.SetShaderParameter("phase",time);
            m.SetShaderParameter("spot_a",_footprints[0]);
            m.SetShaderParameter("spot_b",_footprints[1]);
            m.SetShaderParameter("spot_c",_footprints[2]);
            m.SetShaderParameter("eclipse_a",_silhouettes[0]);
            m.SetShaderParameter("eclipse_b",_silhouettes[1]);
        }
        _firmament.SetShaderParameter("sun",sun);
        _firmament.SetShaderParameter("aurora",P.Aurora);
        _firmament.SetShaderParameter("phase",time);
        _firmament.SetShaderParameter("density",Math.Clamp(Region.Atmosphere/80f,.21f,1));
        _limb.SetShaderParameter("sun",sun);
        _vapour.SetShaderParameter("sun",sun);
        _vapour.SetShaderParameter("front",Cycle(37));
        _vapour.SetShaderParameter("humidity",Math.Clamp(Region.Cloud*.01f,0,1));
        DrawHardware();
    }
}
