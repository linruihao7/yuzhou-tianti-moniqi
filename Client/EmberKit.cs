using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

// The five cameras look at a single set of transforms. All times and equipment
// addresses come from the simulation, including when an observer is absent.
internal sealed partial class EmberKit
{
    internal enum View { Galaxy, System, Orbit, Close, Ground }
    internal enum Part { None, Star, Collector, Builder, Dock, Relay, Scout, Ark, Colony,
        Mine, Ruin, Freighter, Home, Return }
    private readonly record struct Tag(Part Id,int Index=0);
    private sealed class Body(Tag tag)
    {
        internal readonly Tag Tag=tag;
        internal Transform3D Pose;
        internal Vector3 Pivot;
        internal float Span;
        internal int System,Level;
        internal bool Powered,Shadow;
    }

    // Rotate the campaign coordinates (0,0), (.96,.72), (-.84,1.44) into 3D.
    private static readonly Vector3[] Suns=[Vector3.Zero,new(211.2f,95.04f,-126.72f),new(-184.8f,190.08f,-253.44f)];
    private static readonly int[] Signs=[-1,1];
    private const float SunRadius=12,PlanetRadius=6.8f,PortScale=.148f;
    private static Transform3D At(float x,float y,float z)=>new(Basis.Identity,new(x,y,z));
    private static Transform3D Turn(float angle)=>new(new Basis(Vector3.Up,angle),default);
    private static Transform3D Roll(float angle)=>new(new Basis(Vector3.Back,angle),default);
    private static Transform3D Pitch(float angle)=>new(new Basis(Vector3.Right,angle),default);
    private static Transform3D Scale(Transform3D t,float k)=>new(t.Basis.Scaled(Vector3.One*k),t.Origin);
    private static Transform3D Rod(Vector3 a,Vector3 b,float width=1)
    {
        Vector3 y=b-a,z=(Mathf.Abs(y.Normalized().X)>.9f?Vector3.Back:Vector3.Right).Cross(y).Normalized();
        return new(new Basis(y.Cross(z).Normalized()*width,y,z*width),a);
    }
    private static Basis Forward(Vector3 direction)
    {
        var x=direction.Normalized();
        var z=x.Cross(Mathf.Abs(x.Y)>.97f?Vector3.Back:Vector3.Up).Normalized();
        return new(x,z.Cross(x),z);
    }
    private static float Intersect(Vector3 o,Vector3 d,Vector3 centre,float radius)
    {
        Vector3 offset=centre-o;
        float along=offset.Dot(d);
        float inside=radius*radius-(offset-d*along).LengthSquared();
        return inside<0||along<0?float.PositiveInfinity:Mathf.Max(0,along-Mathf.Sqrt(inside));
    }
    private float Cycle(int days,long? epoch=null)
    {
        long period=days*(long)World.DaySeconds;
        return Mathf.Tau*((_now-(epoch??P.Start))%period)/period;
    }
    private readonly SubViewport _view;
    private readonly Node3D _root=new(){Name="Ember"};
    private readonly Swarm _swarm;
    private readonly Dictionary<Tag,Body> _pool=[],_bodies=[];
    private readonly Transform3D[] _worlds=new Transform3D[3];
    private readonly float[] _orbits=new float[3];
    private Tag _target;
    private View _mode;
    private float _yaw,_pitch,_zoom,_focal,_range;
    private Vector2 _pan;
    private int _diagnostic,_systems;
    private World _world=null!;
    private long _now;
    private EmberProgram P=>_world.Ember!;
    private int Style=>Turntable&&StylePreview>=0?StylePreview%6:Math.Abs(P.Style%6);
    internal int LastIndex { get; private set; }
    internal Camera3D Camera {get;}=new(){Current=true,KeepAspect=Camera3D.KeepAspectEnum.Height};
    internal bool Guides {get;set;}
    internal bool DockEclipse=>_bodies.TryGetValue(Resolve(Part.Dock,0),out var body)&&body.Shadow;
    internal bool Turntable {get;set;}
    internal int StylePreview {get;set;}=-1;
    internal string Stats=>_swarm.Stats+$" lod={Lod(_target.Id,_target.Index)} native={_view.Size.X}x{_view.Size.Y}";
    private Tag Resolve(Part part,int index)
    {
        if(part is Part.Dock or Part.Ruin)
            part=P.Dock.Dark>0&&!P.Dock.Online?Part.Ruin:Part.Dock;
        return new(part,index);
    }
    internal bool Has(Part p,int index=0)=>p==Part.Collector?_swarm.Has(index):_bodies.ContainsKey(Resolve(p,index));
    internal Vector3 Anchor(Part p,int index=0)=>p==Part.Collector?_swarm.Pose(index).Origin:
        _bodies.TryGetValue(Resolve(p,index),out var b)?b.Pivot:default;
    internal int Lod(Part p,int index=0)=>p==Part.Collector?_swarm.Level(index):
        _bodies.TryGetValue(Resolve(p,index),out var b)?b.Level:-1;
    internal Vector2 Screen(Part p,int index=0)
    {
        var point=Anchor(p,index);
        if(!Has(p,index)||Camera.IsPositionBehind(point))return new(-999,-999);
        return Camera.UnprojectPosition(point);
    }
    private Body Set(Tag tag,Transform3D pose,float span,bool powered,int system=0,Vector3 offset=default)
    {
        if(!_pool.TryGetValue(tag,out var b))_pool.Add(tag,b=new(tag));
        b.Pose=pose;b.Span=span*pose.Basis.X.Length();b.Pivot=pose*offset;
        b.Powered=powered;b.System=system;
        var light=(Suns[system]-b.Pivot).Normalized();
        b.Shadow=tag.Id!=Part.Star&&Intersect(b.Pivot,light,_worlds[system].Origin,PlanetRadius-.003f)<float.PositiveInfinity;
        _bodies.Add(tag,b);
        return b;
    }

    internal void Sync(World world,View view,Part focus,float yaw=0,float pitch=0,float zoom=1,
        Vector2 pan=default,int index=0)
    {
        if(_world!=world)_pool.Clear();
        _world=world;_now=world.Seconds;_mode=view;_yaw=yaw;_pitch=pitch;_zoom=zoom;_pan=pan;
        _bodies.Clear();
        _swarm.Locate(P,_now,Scale(Transform3D.Identity,SunRadius));
        Locate();
        _target=Has(focus,index)?Resolve(focus,index):new(Part.Star);
        if(_target.Id==Part.Collector)
            Set(_target,_swarm.Pose(index),2,P.Collectors[index].Online);
        var selected=_bodies[_target];
        Compose(selected);
        Celestial(selected);
        _swarm.Submit(Camera.Position,_focal,Turntable?_target.Id==Part.Collector?_target.Index:-2:-1,
            _diagnostic,_mode==View.Close&&_target.Id==Part.Collector?_target.Index:-1,Style);
        Assemble();
    }
    internal void Diagnostics(int mode)
    {
        if(mode is <0 or >3)throw new ArgumentOutOfRangeException(nameof(mode));
        _diagnostic=mode;
    }
}
