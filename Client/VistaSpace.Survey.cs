using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using Kind=OrbitalModels.SurveyKind;

public partial class VistaSpace
{
    private sealed class SatelliteNode(Node3D model,Kind type)
    {
        internal Node3D Model=model;
        internal readonly Kind Type=type;
        internal Vector2 Pixel;
        internal float Radius;
        internal bool Shown;
    }
    private Node3D? _registry;
    private DirectionalLight3D _portSun=null!;
    private readonly Dictionary<string,SatelliteNode> _satellites=[];
    private readonly List<SkyContact> _visibleCraft=[];
    private readonly List<string> _unusedKeys=[];
    private readonly Dictionary<Vector2I,List<string>> _hitCells=[];
    private readonly Vector3[] _surveyCenters=new Vector3[4];
    private readonly float[] _surveySizes=new float[4];
    private bool _surveyCamera;
    private World? _registryWorld;
    private static readonly Vector3 SurveyLight=new Vector3(-.48f,.8f,.36f).Normalized();
    internal int SkyModels=>_registry is {Visible:true}?_satellites.Count:0;
    internal int SurveyLoadCopies;
    private Node3D? _stressRocket;
    internal Vector2 ContactPoint(string key)=>_registry is {Visible:true} && _satellites.TryGetValue(key,out var entry) && entry.Shown
        ?entry.Pixel:new(-10000,-10000);

    private void PrepareRegistry(World world,bool tracking)
    {
        if(_registry==null)
        {
            InitWeather();
            HideWeather();
            _registry=new Node3D{Name="OrbitalFleet"};
            _scene.AddChild(_registry);
            _portSun=new DirectionalLight3D{LightColor=new("fff0d6"),LightEnergy=1.62f,
                DirectionalShadowMaxDistance=27,ShadowBias=.028f,ShadowNormalBias=.46f};
            _registry.AddChild(_portSun);
            _portSun.LookAt(-SurveyLight,Vector3.Up);
            var earth=new DirectionalLight3D{LightColor=new("82bfff"),LightEnergy=.51f};
            _registry.AddChild(earth);
            earth.LookAt(new Vector3(-.52f,.77f,.34f),Vector3.Up);
        }
        if(_registryWorld!=world)
        {
            foreach(var n in _satellites.Values)DiscardHardware(n);
            _satellites.Clear();_registryWorld=world;
        }
        if(_iceCarrier!=null)_iceCarrier.Root.Visible=false;
        IceShipPixel=null;ClearForge();ClearHaven();ClearLake();_emberChart?.Hide();
        _registry.Visible=true;
        _portSun.ShadowEnabled=tracking;
        _surveyCamera=tracking;
        _stationPosed=false;
        if(!tracking)StationDemo=0;
        SkyContact.Collect(world,_visibleCraft);
        if(_stressRocket!=null)_stressRocket.Visible=SurveyLoadCopies>0;
        if(SurveyLoadCopies>0)AddStressObjects(world);
    }
    // Graphics benchmark only. No world records or shadow copies in normal play.
    private void AddStressObjects(World w)
    {
        for(int i=0;i<SurveyLoadCopies;i++)
        {
            var p=new Basis(Vector3.Up,i*.83f)*SkyContact.Vec(OrbitalMotion.Radial(OrbitalMotion.Phase(w.Seconds,0)+i*2.4))*(1.19f+i*.048f);
            _visibleCraft.Add(new("test"+i,i%2==0?Kind.Mapping:Kind.Communication,"压力样件",2,p,"试验",true,Variant:i));
        }
        EnsureCarrier();
        _stressRocket!.Transform=new(Basis.Identity.Scaled(Vector3.One*.78f),new Vector3(1,13,31));
    }
    private void EnsureCarrier()
    {
        if(_stressRocket==null)
        {
            _stressRocket=new Node3D{Name="LaunchLoad"};_registry!.AddChild(_stressRocket);
            foreach(var (root,h) in new[]{(_vehicles.Booster,0f),(_vehicles.Upper,3.4f),(_vehicles.Fairing,4.8f)})
            {
                var part=(Node3D)root.Duplicate();
                _stressRocket.AddChild(part);part.Position=Vector3.Up*h;part.Visible=true;
            }
        }
    }
    internal void HideRegistry()
    {
        if(_registry!=null)_registry.Visible=false;
        if(_surveyCamera){LeavePassage();_surveyCamera=false;}
    }
    private static float Diameter(Kind type)=>type switch {
        Kind.Outpost=>.31f,Kind.Relay=>.208f,Kind.Ship=>.164f,Kind.Scout=>.148f,Kind.Probe=>.148f*OrbitalModels.ProbeScale,
        Kind.Cleaner=>.098f,Kind.Wreck=>.07f,_=>.126f};
    private Vector3 CenterFor(in SkyContact c)
    {
        float u=Math.Clamp(c.Transit,0,1);
        var from=_surveyCenters[c.Body];
        var to=c.Destination<0?from+new Vector3(26,14,-40):c.Destination>0?_surveyCenters[c.Destination]:from;
        // The two trajectories share the same arc up to payload separation.
        return from.Lerp(to,u)+Vector3.Up*(Mathf.Sin(u*Mathf.Pi)*from.DistanceTo(to)*.38f);
    }
    private float UnitFor(in SkyContact c)=>c.Destination>0?
        Mathf.Lerp(_surveySizes[c.Body],_surveySizes[c.Destination],c.Transit):_surveySizes[c.Body];
    private Vector3 PlaceFor(in SkyContact c)=>CenterFor(c)+c.Offset*UnitFor(c);
    private static Basis Orientation(in SkyContact c)
    {
        var up=c.Offset.Normalized();
        if(up.IsZeroApprox())up=Vector3.Up;
        var side=(Mathf.Abs(up.Z)>.97f?Vector3.Up:Vector3.Back);
        var right=up.Cross(side).Normalized();
        return new Basis(right,up,right.Cross(up));
    }
    internal void PopulateSky(World w)
    {
        if(w.Haven==null && w.Forge==null && !SkyContact.Any(w) && w.WeatherSatellite is not {Launch:>0,Orbit:0}){HideRegistry();return;}
        PrepareRegistry(w,false);
        for(int i=1;i<=3;i++)
        {
            _surveyCenters[i]=_inSystem?_positions[i]:_cameraOrigin+_cameraFrame*_centers[i];
            _surveySizes[i]=_worldRadii[i];
        }
        if(_stressRocket!=null)_stressRocket.Visible=false;
        if(w.WeatherSatellite is {Launch:>0,Orbit:0} rocket && _surveySizes[2]>0)
        {
            EnsureCarrier();
            var root=_stressRocket!;
            root.Visible=true;
            float outbound=Portion(w.Seconds,rocket.Launch,3),upper=Portion(w.Seconds,rocket.Split,3);
            var unit=_surveySizes[2]/BayRadius;
            root.Transform=new Transform3D(Basis.Identity.Scaled(Vector3.One*unit),
                _surveyCenters[2]+Vector3.Up*(_surveySizes[2]+unit*(12*outbound*outbound+.23f)));
            root.GetChild<Node3D>(0).Position=new Vector3(-2.95f*upper,-12*upper*upper,3.8f*upper);
            root.GetChild<Node3D>(1).Position=Vector3.Up*(3.4f+(BayRadius*.31f-17.51f)*upper);
            root.GetChild<Node3D>(2).Position=root.GetChild<Node3D>(1).Position+Vector3.Up*1.4f;
            root.GetChild<Node3D>(2).Visible=rocket.Split==0;
        }
        RenderRegistry(w,false);
        PositionIceCarrier(w);PositionForge(w);PositionHaven(w);PositionLake(w);PositionEmber(w);
    }

    internal void TrackSky(World w,string key,bool wide,Vector2 spin,float zoom)
    {
        PrepareRegistry(w,true);
        if(_visibleCraft.Count==0){HideRegistry();return;}
        for(int i=1;i<=3;i++)
        {
            var p=Space(w,i);
            _surveyCenters[i]=new Vector3(p.X,0,p.Y)*ChartUnits*24;
            _surveySizes[i]=Sizes[i]*24;
        }
        var target=_visibleCraft[0];
        foreach(var c in _visibleCraft)if(c.Key==key){target=c;break;}
        var centre=CenterFor(target);
        var unit=UnitFor(target);
        var point=PlaceFor(target);
        bool crossing=target.Transit>0 && target.Transit<1;
        var aim=wide && !crossing?centre:point;
        // Keep model vertices and the eye near zero even on long flights.
        for(int i=1;i<=3;i++)_surveyCenters[i]-=aim;
        var basis=wide?Basis.Identity:Orientation(target);
        var rig=basis*new Basis(Vector3.Up,spin.X)*new Basis(Vector3.Right,Mathf.Clamp(spin.Y,-1.55f,1.55f));
        float distance=(wide?4.27f:Diameter(target.Type)*2.32f)*unit/zoom;
        Vector3 offset=Vector3.Zero;
        if(!wide && target.Type==Kind.Outpost)
        {
            var kit=PrepareStation(w,true);
            kit.Root.Transform=StationTransform(target,point-aim,unit);
            PoseStation(kit,w,true);
            distance=StationDistance(kit,unit,zoom,out offset);
        }
        var eye=rig.Z*distance+offset;
        for(int i=1;i<=3;i++)
        {
            var p=_surveyCenters[i];
            if(eye.DistanceTo(p)>=_surveySizes[i]*1.016f)continue;
            eye=p+(eye-p).Normalized()*_surveySizes[i]*1.016f;
            rig=Basis.LookingAt((offset-eye).Normalized(),rig.Y);
        }
        var axis=Size*(!wide&&target.Type==Kind.Outpost?new Vector2(.602f,.515f):new Vector2(.59f,.48f));
        BeginPassage(w,axis,rig,eye,1.19f);
        float near=wide?.16f:.025f;
        _observer.SetFrustum(Size.Y*near/_focal,South2(Size/2-axis)*near/_focal,near,1900);
        float day=(float)((w.Seconds%World.YearSeconds)/(double)World.DaySeconds);
        for(int i=1;i<=3;i++)
        {
            var local=rig.Transposed()*(_surveyCenters[i]-eye);
            _worldRadii[i]=_surveySizes[i];_centers[i]=local;
            _points[i]=ToScreen(local);
            _radii[i]=_focal*_worldRadii[i]/Mathf.Sqrt(Mathf.Max(.001f,local.LengthSquared()-_worldRadii[i]*_worldRadii[i]));
            Orient(i,day,(w.Seed&1023)*.00019f);
            if(i==2)_localFrames[2]=new Basis(new Quaternion(BayNormal,Vector3.Up));
            PaintGlobe(w,i,SurveyLight,day,false);
        }
        _portSun.LightEnergy=!wide && target.Retired?1.06f:1.62f;
        if(!wide && target.Type==Kind.Outpost)
        {
            var rel=point-centre;
            var perpendicular=rel-SurveyLight*rel.Dot(SurveyLight);
            if(rel.Dot(SurveyLight)<0)_portSun.LightEnergy*=Mathf.SmoothStep(.94f,1.08f,perpendicular.Length()/unit);
        }
        RenderRegistry(w,true);
    }

    private void RenderRegistry(World w,bool tracking)
    {
        foreach(var cell in _hitCells.Values)cell.Clear();
        foreach(var pair in _satellites)pair.Value.Shown=false;
        foreach(var c in _visibleCraft)
        {
            if(!tracking && !_inSystem)
            {
                int home=c.Transit>=1 && c.Destination>0?c.Destination:c.Body;
                if(_surveySizes[home]<=0 || c.Transit is >0 and <1 || c.Destination<0 && c.Transit>=1)continue;
            }
            float r=UnitFor(c);
            if(r<=.0001f)continue;
            var location=PlaceFor(c);
            var view=_cameraFrame.Transposed()*(location-_cameraOrigin);
            float span=Diameter(c.Type)*r;
            bool inspecting=c.Type==Kind.Outpost && tracking && _stationPosed;
            if(view.Z>=0 && !inspecting)continue;
            float px=inspecting?Size.Length()*2:_focal*span/-view.Z;
            var pixel=inspecting?_principal:ToScreen(view);
            if(c.Type==Kind.Outpost && !inspecting)px*=2.8f;
            if(pixel.X< -px||pixel.Y< -px||pixel.X>Size.X+px||pixel.Y>Size.Y+px)continue;
            if(!_satellites.TryGetValue(c.Key,out var node))
            {
                node=new SatelliteNode(c.Type==Kind.Outpost?PrepareStation(w,tracking).Root:
                    _vehicles.CreateSurvey(_registry!,c.Type,c.Variant),c.Type);
                _satellites.Add(c.Key,node);
            }
            var model=node.Model;
            var basis=Orientation(c);
            if(c.Retired && c.Type!=Kind.Outpost)basis*=new Basis(Vector3.Forward,(float)(w.Seconds%(7*World.DaySeconds))*Mathf.Tau/(7*World.DaySeconds));
            model.Transform=c.Type==Kind.Outpost?StationTransform(c,location,r):
                new Transform3D(basis.Scaled(Vector3.One*span*.5f),location);
            var sun=basis.Transposed()*SurveyLight;
            model.Visible=px>=.65f;
            node.Shown=model.Visible;
            node.Pixel=pixel;node.Radius=px*.6f;
            if(!node.Shown)continue;
            if(c.Type==Kind.Outpost)
            {
                var kit=PrepareStation(w,tracking);
                node.Model=kit.Root;
                kit.Root.Transform=StationTransform(c,location,r);
                kit.Root.Visible=true;
                kit.Detail(px/2.8f);
                if(!tracking || !_stationPosed)PoseStation(kit,w,tracking);
            }
            else
            {
                _vehicles.Detail(model,px);
                _vehicles.PoseSurvey(model,w.Seconds,Mathf.Atan2(sun.Z,sun.Y),c.Powered,c.Retired,c.Carrying,c.Work);
            }
            int left=Math.Max(0,(int)((pixel.X-node.Radius)/96)),top=Math.Max(0,(int)((pixel.Y-node.Radius)/96));
            int right=(int)(Math.Min(Size.X,pixel.X+node.Radius)/96),bottom=(int)(Math.Min(Size.Y,pixel.Y+node.Radius)/96);
            for(int x=left;x<=right;x++)for(int y=top;y<=bottom;y++)
            {
                var index=new Vector2I(x,y);
                if(!_hitCells.TryGetValue(index,out var cell))_hitCells.Add(index,cell=[]);
                cell.Add(c.Key);
            }
        }
        _unusedKeys.Clear();
        foreach(var pair in _satellites)
        {
            if(pair.Value.Shown)continue;
            pair.Value.Model.Visible=false;
            bool exists=false;
            foreach(var c in _visibleCraft)if(c.Key==pair.Key){exists=true;break;}
            if(!exists)_unusedKeys.Add(pair.Key);
        }
        foreach(var key in _unusedKeys){DiscardHardware(_satellites[key]);_satellites.Remove(key);}
    }

    internal bool VisibleContact(string key,out Vector2 p)
    {
        p=ContactPoint(key);
        if(p.X<0 || p.Y<0 || p.X>=Size.X || p.Y>=Size.Y)return false;
        var local=_cameraFrame.Transposed()*(_satellites[key].Model.GlobalPosition-_cameraOrigin);
        var ray=local.Normalized();
        for(int i=_inSystem?0:1;i<=4;i++)
        {
            if(_worldRadii[i]<=0)continue;
            var delta=_centers[i];
            float d=delta.Dot(ray);
            float disc=_worldRadii[i]*_worldRadii[i]-(delta-ray*d).LengthSquared();
            if(d>0 && disc>=0 && d-Mathf.Sqrt(disc)<local.Length())return false;
        }
        return true;
    }

    internal string? PickContact(Vector2 pixel)
    {
        if(_registry is not {Visible:true}||!_hitCells.TryGetValue(new Vector2I((int)(pixel.X/96),(int)(pixel.Y/96)),out var cell)||cell.Count==0)return null;
        float best=float.PositiveInfinity;
        var ray=Ray(pixel);
        for(int i=_inSystem?0:1;i<=4;i++)
        {
            if(_worldRadii[i]<=0)continue;
            var delta=_centers[i];
            float along=delta.Dot(ray),det=_worldRadii[i]*_worldRadii[i]-(delta-ray*along).LengthSquared();
            if(along>0 && det>=0)best=Math.Min(best,along-Mathf.Sqrt(det));
        }
        string? key=null;
        var direction=_cameraFrame*ray;
        foreach(var id in cell)
        {
            var node=_satellites[id];
            if(node.Pixel.DistanceSquaredTo(pixel)>node.Radius*node.Radius)continue;
            float d=node.Type==Kind.Outpost?_stationKit!.Pick(_cameraOrigin,direction,out StationHit):
                OrbitalModels.Hit(node.Model,_cameraOrigin,direction);
            if(d>=0 && d<best){best=d;key=id;}
        }
        return key;
    }
}
