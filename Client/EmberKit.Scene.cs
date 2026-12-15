using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class EmberKit
{
    private readonly MeshInstance3D[] _stars=new MeshInstance3D[3],_halo=new MeshInstance3D[3],
        _planets=new MeshInstance3D[3],_air=new MeshInstance3D[3],_tracks=new MeshInstance3D[3];
    private readonly OmniLight3D[] _lamps=new OmniLight3D[3];
    private readonly DirectionalLight3D _sun=new(){LightColor=new("ffdfad"),LightEnergy=1.66f,
        ShadowEnabled=true,ShadowBias=.023f,ShadowNormalBias=.38f};
    private readonly DirectionalLight3D _bounce=new(){LightColor=new("9cc7ff"),LightEnergy=.58f};
    private readonly MeshInstance3D _sky;
    private readonly ShaderMaterial[] _sunlight=new ShaderMaterial[3];
    private readonly ArrayMesh _globe=new();
    private ArrayMesh? _meridians;
    private readonly ShaderMaterial _hardware,_wings;
    private readonly List<MeshInstance3D> _route=[];
    private readonly StandardMaterial3D _ink=new(){AlbedoColor=new("5ca7bc"),
        ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded};
    private readonly CylinderMesh _dashes=new(){TopRadius=.12f,BottomRadius=.12f,Height=1,
        RadialSegments=6,Rings=1};

    private MeshInstance3D Add(string name,Mesh mesh,Material paint)
    {
        var node=new MeshInstance3D{Name=name,Mesh=mesh,MaterialOverride=paint,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        _root.AddChild(node);
        return node;
    }
    internal EmberKit(SubViewport view)
    {
        _view=view;view.OwnWorld3D=true;view.TransparentBg=false;
        view.AddChild(Camera);view.AddChild(_sun);view.AddChild(_bounce);view.AddChild(_root);
        Camera.Environment=new Godot.Environment{
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("040914"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightSkyContribution=0,
            AmbientLightColor=new("afc8ed"),AmbientLightEnergy=.67f};
        _bounce.LookAt(new(.48f,-.51f,-.72f),Vector3.Up);
        var metal=new Shader{Code=Hardware};
        _hardware=SpaceFinish.Bind(new ShaderMaterial{Shader=metal});
        _wings=SpaceFinish.Bind(new ShaderMaterial{Shader=metal});
        _wings.SetShaderParameter("panels",true);
        _swarm=new(_root,_wings);
        var noise=Volume();
        ShaderMaterial Paint(Shader s)
        {
            var material=new ShaderMaterial{Shader=s};
            material.SetShaderParameter("volume_map",noise);return material;
        }
        static SphereMesh Globe(float r,int n)=>new(){Radius=r,Height=2*r,RadialSegments=n,Rings=n/2-1};
        var field=Paint(new Shader{Code=VistaSpace.EmberSky});
        field.RenderPriority=-127;
        _sky=Add("Starfield",Globe(3400,48),field);
        var globe=Globe(1,216);var veil=Globe(1,160);
        using(var nodes=globe.GetMeshArrays())
            _globe.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,nodes);
        var star=new Shader{Code=VistaSpace.EmberSun(false)};
        var streamers=new Shader{Code=VistaSpace.EmberSun(true)};
        var basalt=new Shader{Code=VistaSpace.EmberNoise+Planet};
        var atmosphere=new Shader{Code=Limb};
        var reference=new TorusMesh{InnerRadius=.99933f,OuterRadius=1.00067f,Rings=256,RingSegments=5};
        for(int i=0;i<3;i++)
        {
            _lamps[i]=new(){Position=Suns[i],LightColor=i==1?new("d6ebff"):new("ffd49f"),
                LightEnergy=2.63f,OmniRange=169,OmniAttenuation=.14f};
            _root.AddChild(_lamps[i]);
            _sunlight[i]=Paint(star);
            _stars[i]=Add("Photosphere"+i,_globe,_sunlight[i]);
            var corona=Paint(streamers);
            corona.RenderPriority=1;
            _halo[i]=Add("Corona"+i,Globe(2.68f,96),corona);
            _planets[i]=Add("World"+i,globe,Paint(basalt));
            _air[i]=Add("Atmosphere"+i,veil,new ShaderMaterial{Shader=atmosphere});
            _tracks[i]=Add("Revolution"+i,reference,_ink);
        }
    }

    private void Compose(Body b)
    {
        var axes=Basis.Identity;
        var pivot=b.Pivot;
        float azimuth=0,elevation=.24f;
        float range=104;
        Camera.Fov=42;
        bool terrain=b.Tag.Id is Part.Home or Part.Colony or Part.Mine;
        bool ground=terrain&&(_mode is View.Ground or View.Close)&&!Turntable;
        if(Turntable||_mode==View.Close||ground)
        {
            Camera.Fov=39;axes=b.Pose.Basis.Orthonormalized();
            range=b.Span*1.59f;azimuth=.61f;elevation=.34f;
            switch(b.Tag.Id)
            {
                case Part.Star:range=49;break;
                case Part.Collector:azimuth=.42f;elevation=.192f;range=b.Span*(Turntable?1.93f:1.495f);break;
                case Part.Builder:
                    azimuth=.71f;elevation=.30f;range=b.Span*1.36f;
                    if(!Turntable)
                    {
                        // Include the tool tip and the receiving socket while
                        // following the ship. Blend back out on undocking.
                        var ship=P.Builders[b.Tag.Index];
                        float u=Ease((float)ship.Progress(_now));
                        float docked=ship.Leg switch
                        {
                            EmberLeg.Approach=>Ease((u-.56f)/.44f),
                            EmberLeg.Lock or EmberLeg.Unload or EmberLeg.Assemble or EmberLeg.Trial=>1,
                            EmberLeg.Return=>1-Ease(u/.109f),
                            _=>0
                        };
                        pivot=b.Pose*new Vector3(5.32f*docked,-.27f*docked,0);
                        range*=1+.68f*docked;
                        elevation+=.143f*docked;
                    }
                    break;
                case Part.Dock:case Part.Ruin:azimuth=.58f;elevation=.51f;range=b.Span*(Turntable?1.99f:1.59f);break;
                case Part.Ark:azimuth=.69f;elevation=.249f;range=b.Span*1.485f;break;
                case Part.Scout:case Part.Freighter:case Part.Return:range=b.Span*1.33f;break;
                case Part.Home:case Part.Colony:azimuth=-.29f;elevation=.36f;range=b.Span*1.58f;break;
                case Part.Mine:
                    elevation=.63f;azimuth=-.6f;range=b.Span*1.33f;
                    if(Turntable)
                    {
                        pivot=_mine.Origin;
                        range=(_rock.Radius+8)*_mine.Basis.X.Length()*3.66f;
                    }
                    break;
            }
        }
        else if(_mode==View.Galaxy)
        {
            pivot=_systems==2?Suns[1]*.5f:new(4,61,-95);
            azimuth=-.13f;elevation=.21f;range=_systems==2?389:614;
        }
        else if(_mode==View.Orbit&&b.Tag.Id==Part.Collector)
        {
            // Look along the active face from within the orbit. No impostor
            // replaces the individual plates crossing the near plane.
            axes=b.Pose.Basis.Orthonormalized();range=b.Span*3.1f;
            azimuth=Mathf.Pi-.64f;elevation=.19f;
        }
        else if(_mode==View.Orbit||_mode==View.Ground)
        {
            var planet=_worlds[b.System].Origin;
            if(b.Tag.Id==Part.Star||b.Pivot.DistanceTo(planet)>27)
            {
                pivot=planet;axes=_worlds[b.System].Basis;range=37;elevation=.44f;
            }
            else
            {
                axes=b.Pose.Basis.Orthonormalized();
                var radial=(b.Pivot-planet).Normalized();
                if(b.Tag.Id is not (Part.Home or Part.Mine or Part.Colony or Part.Dock or Part.Ruin))
                    axes=Basis.LookingAt(-radial,Mathf.Abs(radial.Y)>.91f?Vector3.Back:Vector3.Up)*
                        new Basis(Vector3.Right,-Mathf.Pi*.5f);
                pivot=planet.Lerp(b.Pivot,.51f);
                azimuth=.46f;elevation=.54f;range=b.Tag.Id==Part.Mine?37:29;
            }
        }
        else
        {
            pivot=Suns[b.System];
            azimuth=.52f;elevation=.283f;
            range=b.System==0?Math.Max(102,_swarm.Radius*2.94f):117;
        }
        if(_mode==View.Ground&&!terrain&&!Turntable)
        {
            var site=_worlds[b.System];axes=site.Basis;pivot=site*new Vector3(0,PlanetRadius+.28f,0);
            elevation=.31f;azimuth=-.28f;range=4.61f;ground=true;
        }
        float tilt=Mathf.Clamp(elevation+_pitch,ground?.045f:-1.567f,1.567f);
        if(Math.Abs(_pitch)>1.5f&&!ground)tilt=Mathf.Sign(_pitch)*1.566f;
        var aim=axes*new Basis(Vector3.Up,azimuth+_yaw)*new Basis(Vector3.Right,-tilt);
        if(!Turntable&&_mode==View.System)aim*=new Basis(Vector3.Back,-.147f);
        _focal=Math.Max(1,_view.Size.Y)/(2*Mathf.Tan(Mathf.DegToRad(Camera.Fov)*.5f));
        if(!Turntable&&_mode is View.Close or View.Ground)
            range*=b.Tag.Id switch { Part.Dock or Part.Ruin=>1.486f,Part.Collector=>1.23f,Part.Mine=>1.21f,_=>1.19f };
        range*=Math.Clamp(_zoom,.25f,4f);
        if(b.Tag.Id==Part.Star&&(_mode is View.Close or View.System||Turntable))range=Math.Max(15,range);
        var shift=(-aim.X*_pan.X+aim.Y*_pan.Y)*(range/_focal);
        var eye=pivot+shift+aim.Z*range;
        if(!Turntable)
        {
            for(int i=0;i<_systems;i++)
            {
                Constrain(Suns[i],SunRadius+.6f);
                Constrain(_worlds[i].Origin,PlanetRadius+.07f);
            }
            if(ground&&b.Tag.Id==Part.Mine)
            {
                var site=_mine.AffineInverse()*eye;
                if(Mathf.Abs(site.X)<17.8f&&Mathf.Abs(site.Z)<17.8f)
                {
                    site.Y=Math.Max(site.Y,_rock.Ground(site.X,site.Z)+.53f);
                    eye=_mine*site;
                }
            }
            var direction=(pivot+shift-eye).Normalized();
            if(direction.LengthSquared()>.9f&&direction.Dot(-aim.Z)<.99999f)
                aim=Basis.LookingAt(direction,Mathf.Abs(direction.Dot(aim.Y))>.998f?aim.X:aim.Y);
        }
        _range=range;
        Camera.Transform=new(aim,eye);Camera.Near=Math.Clamp(range*.0047f,.004f,.53f);
        SpaceArt.Backdrop(Camera,_sky,range+shift.Length(),3400,3600);
        _sky.Position=eye;
        void Constrain(Vector3 centre,float radius)
        {
            var radial=eye-centre;
            if(radial.LengthSquared()<radius*radius)
                eye=centre+(radial.LengthSquared()<.00001f?Vector3.Up:radial.Normalized())*radius;
        }
    }

    private void Celestial(Body selected)
    {
        var eye=Camera.Position;
        float time=Cycle(365)*2.1f;
        _sky.Visible=!Turntable&&_diagnostic==0;
        ((ShaderMaterial)_sky.MaterialOverride).SetShaderParameter("resolution",_view.Size.Y/720f);
        bool local=_mode is View.Close or View.Ground||Turntable;
        float intensity=Mathf.Clamp(P.Light*.001f,.18f,1.55f);
        _sun.Visible=local;
        _sun.DirectionalShadowMaxDistance=Math.Clamp(_range*1.85f,3,93);
        _sun.LightEnergy=.94f*(selected.System==0?intensity:1);
        var sun=(Suns[selected.System]-selected.Pivot).Normalized();
        if(sun==default)sun=Vector3.Down;
        _sun.LookAt(-sun,Mathf.Abs(sun.Y)>.97f?Vector3.Back:Vector3.Up);
        foreach(var mat in new[]{_hardware,_wings})
        {
            mat.SetShaderParameter("inspection",_diagnostic);
            mat.SetShaderParameter("range_scale",_range);
        }
        for(int i=0;i<3;i++)
        {
            bool visible=i<_systems&&!Turntable;
            bool show=visible||Turntable&&selected.Tag==new Tag(Part.Star,i);
            float flux=i==0?intensity:1;
            _lamps[i].Visible=!local&&visible;
            _lamps[i].LightEnergy=2.66f*flux;
            var star=_stars[i];var corona=_halo[i];
            star.Visible=show;corona.Visible=show&&_diagnostic==0&&!Turntable;
            var axis=new Basis(Vector3.Back,.34f)*new Basis(Vector3.Up,Cycle(79+i*4));
            star.Transform=corona.Transform=Scale(new(axis,Suns[i]),SunRadius);
            var rel=axis.Transposed()*(eye-Suns[i])/SunRadius;
            var tint=i switch{1=>new Vector3(.79f,.907f,1.32f),2=>new Vector3(1,.68f,.45f),
                _=>new Vector3(1,.69f+.31f*flux,.46f+.54f*flux)};
            void Paint(MeshInstance3D node)
            {
                if(!node.Visible)return;
                var mat=(ShaderMaterial)node.MaterialOverride;
                mat.SetShaderParameter("eye",rel);
                mat.SetShaderParameter("screen_radius",_focal/Mathf.Max(1,rel.Length()));
                mat.SetShaderParameter("clock_time",time+i*8.17f);
                mat.SetShaderParameter("stellar_flux",flux);
                mat.SetShaderParameter("stellar_tint",tint);
            }
            var structure=_diagnostic==2?(_meridians??=OrbitalModels.StationWire(_globe)):_globe;
            if(star.Mesh!=structure)star.Mesh=structure;
            var surface=_diagnostic==0?_sunlight[i]:_hardware;
            if(star.MaterialOverride!=surface)star.MaterialOverride=surface;
            if(_diagnostic==0){Paint(star);Paint(corona);}
            var rock=_planets[i];var limb=_air[i];
            rock.Visible=visible;
            limb.Visible=visible&&_diagnostic==0&&eye.DistanceTo(_worlds[i].Origin)>PlanetRadius*1.86f;
            _tracks[i].Visible=visible&&Guides&&_diagnostic==0&&_mode is View.System or View.Galaxy;
            if(!visible)continue;
            _tracks[i].Transform=Scale(new(new Basis(Vector3.Right,-.092f*i),Suns[i]),_orbits[i]);
            rock.Transform=Scale(_worlds[i],PlanetRadius);
            limb.Transform=Scale(_worlds[i],PlanetRadius*1.055f);
            var light=(Suns[i]-_worlds[i].Origin).Normalized();
            var paint=(ShaderMaterial)rock.MaterialOverride;
            paint.SetShaderParameter("sun",light);
            paint.SetShaderParameter("front",Cycle(61+i*4));
            paint.SetShaderParameter("world",i);
            paint.SetShaderParameter("input_flux",i==0?flux*(1-P.Shade*.001f):1);
            paint.SetShaderParameter("settled",i==0?P.Extinct==0:i==1&&P.Founded>0&&P.Colony>0);
            paint.SetShaderParameter("inspection",_diagnostic);
            ((ShaderMaterial)limb.MaterialOverride).SetShaderParameter("sun",light);
        }
        int k=0;
        if(Guides&&!Turntable&&_mode==View.Galaxy&&_diagnostic==0)
        {
            foreach(var f in _flights.Values)
            {
                if(f.Departed<=0)continue;
                var a=Endpoint(f,false,f.Departed);var b=Endpoint(f,true,f.Departed+f.Duration);
                for(int j=0;j<50;j++)
                {
                    float h=93+13*(int)f.Kind;
                    var t0=Crossing(a,b,j/50f,h).Origin;
                    var t1=Crossing(a,b,(j+.57f)/50f,h).Origin;
                    if(k==_route.Count)_route.Add(Add("Passage"+k,_dashes,_ink));
                    var dash=_route[k++];dash.Visible=true;
                    dash.Transform=Rod(t0,t1,1.94f)*At(0,.5f,0);
                }
            }
        }
        for(;k<_route.Count;k++)_route[k].Visible=false;
    }
}
