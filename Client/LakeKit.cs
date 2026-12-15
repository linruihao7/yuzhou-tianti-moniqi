using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

// Local horizon of the surveyed basin. +Y is the zenith, +X is east, -Z is
// north. Orbit, descent and ground cameras all use this same planet-fixed frame.
internal sealed partial class LakeKit
{
    internal enum View { Orbit, Close, Descent, Shore }
    internal enum Part { None, Mirror, Shade, Coil, Belt, Freighter, Ice, OldPort, NewPort, Farm, Town, Lake }
    internal enum Form
    {
        Frame, Petal, Outrigger, Louver, Canopy, Magnet, Arc, Girder, Plant, Berth, Repair, Welder,
        Keel, Panel, Receiver, Scanner, Vessel, Pallet, Bus, Antenna, Refinery, Greenhouse,
        Road, Bypass, Causeway, Old, New, Wharf, District, House, Yard, Pump, Field, Orchard,
        Truck, Wheel, Worker, Sleeve, Beacon, IceWorks, Mine, Stake, Tree, Shard
    }
    private readonly record struct Tag(Part Id,int Index=0);
    private sealed class Body(Tag tag)
    {
        internal readonly Tag Tag=tag;
        internal Transform3D Pose;
        internal Vector3 Centre;
        internal float Span;
        internal int Lod;
        internal bool Powered;
        internal LakeAsset? Asset;
    }
    private readonly record struct Piece(Tag Tag,Form Form,Transform3D Pose,ArrayMesh Mesh,
        Batch Group,int Slot,bool Lit,bool Shadow);

    private sealed class Batch
    {
        internal readonly MultiMesh Data=new(){TransformFormat=MultiMesh.TransformFormatEnum.Transform3D};
        internal readonly MultiMeshInstance3D Node;
        internal readonly List<Transform3D> Instances=new(8);
        internal Batch(Node3D parent,ArrayMesh mesh,Material material,bool shadow,bool cast)
        {
            Data.Mesh=mesh;
            Node=new(){Multimesh=Data,MaterialOverride=material,Layers=shadow?2u:1u,
                CastShadow=cast?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off};
            parent.AddChild(Node);
        }
        internal bool Submit()
        {
            int n=Instances.Count;
            if(Node.Visible!=(n!=0))Node.Visible=n!=0;
            if(n==0)return false;
            if(Data.InstanceCount<n)Data.InstanceCount=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n);
            if(Data.VisibleInstanceCount!=n)Data.VisibleInstanceCount=n;
            for(int i=0;i<n;i++)Data.SetInstanceTransform(i,Instances[i]);
            return true;
        }
    }

    internal const float Radius=160, MirrorRadius=Radius*1.41421356f, BeltRadius=195;
    private static readonly Tag Basin=new(Part.Lake);
    private static readonly Vector3 Centre=Vector3.Up*Radius;
    private static readonly Vector3 East=Vector3.Right*Radius;
    private static readonly Vector2 OldPort=new(-12.6f,6.5f),NewPort=new(12.6f,8.8f),
        Town=new(-20,-6.4f),Farm=new(17.8f,-7.5f),Glacier=new(-33,-15);
    private static readonly Basis Incline=new(Vector3.Right,-.345f);
    private static readonly int[] Signs=[-1,1];
    private static Transform3D At(float x,float y,float z)=>new(Basis.Identity,new(x,y,z));
    private static Transform3D Axis(Vector3 v,float a)=>new(new Basis(v,a),default);
    private static Transform3D Turn(float a)=>Axis(Vector3.Up,a);
    private static Transform3D Scale(Transform3D p,float k)=>new(p.Basis.Scaled(Vector3.One*k),p.Origin);
    private static Basis Upward(Vector3 up,Vector3 side)
    {
        var z=side.Cross(up);
        if(z.LengthSquared()<.0001f)z=(Mathf.Abs(up.Y)>.9f?Vector3.Back:Vector3.Up).Cross(up);
        z=z.Normalized();
        return new(up.Cross(z),up,z);
    }
    private static float HitBall(Vector3 o,Vector3 d,float radius)
    {
        float h=-o.Dot(d),w=radius*radius-(o+d*h).LengthSquared();
        if(w<0||h<0)return float.PositiveInfinity;
        return Mathf.Max(0,h-Mathf.Sqrt(w));
    }
    private static bool Eclipsed(Vector3 p,Vector3 light)
        =>p.Dot(light)<0 && p.Cross(light).LengthSquared()<Radius*Radius;
    private static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    private float Cycle(int days)=>
        Mathf.Tau*((_now-P.Start)%(days*World.DaySeconds))/(days*(float)World.DaySeconds);
    private int Style=>Math.Abs((Turntable&&StylePreview>=0?StylePreview:P.Style)%6);
    private float Focal=>Math.Max(1,_view.Size.Y)/(2*Mathf.Tan(Mathf.DegToRad(Camera.Fov)*.5f));
    private readonly SubViewport _view;
    private readonly Node3D _root=new(){Name="LakeDistrict"};
    private readonly Dictionary<Tag,Body> _pool=new(32),_bodies=new(32);
    private readonly List<Piece> _items=new(640);
    private readonly Dictionary<(Form,int,int),ArrayMesh> _meshes=[];
    private readonly Dictionary<ArrayMesh,ArrayMesh> _wire=[];
    private readonly Dictionary<(ArrayMesh,int),Batch> _groups=[];
    private readonly ShaderMaterial[] _hardware=new ShaderMaterial[4];
    private readonly byte[,] _bayLod=new byte[6,Bays];
    private int _batches,_diagnostic;
    private Tag _target;
    private long _now;
    private World _world=null!;
    private LakeProgram P=>_world.Lake!;
    private LakeRegion Region=>P.Region;
    private Vector3 _sunward;
    private float _focal;
    private readonly Vector3[] _footprints=new Vector3[3];
    private readonly Vector3[] _silhouettes=new Vector3[2];
    private View _mode;
    private float _yaw,_pitch,_zoom;
    private Vector2 _pan;
    internal int LastIndex {get;private set;}
    internal bool Turntable {get;set;}
    internal bool Guides {get;set;}
    internal int StylePreview {get;set;}=-1;
    internal Camera3D Camera {get;}=new(){Current=true,KeepAspect=Camera3D.KeepAspectEnum.Height};

    internal bool Has(Part p,int index=0)=>_bodies.ContainsKey(new(p,index));
    internal Vector3 Anchor(Part p,int index=0)=>_bodies.TryGetValue(new(p,index),out var b)?b.Centre:default;
    internal int Lod(Part p,int index=0)=>_bodies.TryGetValue(new(p,index),out var b)?b.Lod:-1;
    internal Vector2 Screen(Part p,int index=0)
    {
        if(!_bodies.TryGetValue(new(p,index),out var b)||Camera.IsPositionBehind(b.Centre))
            return new(-999,-999);
        return Camera.UnprojectPosition(b.Centre);
    }
    private Body Set(Tag tag,Transform3D pose,float span,bool lit,Vector3 offset=default,LakeAsset? asset=null)
    {
        if(!_pool.TryGetValue(tag,out var b))_pool.Add(tag,b=new(tag));
        b.Pose=pose;b.Span=span;b.Centre=pose*offset;b.Powered=lit;b.Asset=asset;
        _bodies.Add(tag,b);
        return b;
    }
    private ArrayMesh Wire(ArrayMesh mesh)
    {
        if(!_wire.TryGetValue(mesh,out var result))_wire.Add(mesh,result=OrbitalModels.StationWire(mesh));
        return result;
    }
    private void Put(Body b,Form form,Transform3D pose,int variant=0,bool? power=null,int level=-1)
    {
        if(Turntable&&b.Tag!=_target)return;
        int lod=level<0?b.Lod:level;
        var key=(form,lod,variant);
        if(!_meshes.TryGetValue(key,out var shape))
            _meshes.Add(key,shape=OrbitalModels.LakeMesh(form,lod,variant));
        var mesh=_diagnostic==2?Wire(shape):shape;
        bool lit=power??b.Powered;
        bool shade=Eclipsed(pose.Origin,_sunward);
        // At ground level the optical footprint is evaluated only by the
        // interval selected by the simulation. A parked louver must not
        // accidentally occlude the basin through the local shadow atlas.
        bool cast=b.Asset==null||Turntable||_mode==View.Close&&!IsGround(_target.Id);
        int material=(lit?1:0)|(shade?2:0)|(cast?0:4);
        if(!_groups.TryGetValue((mesh,material),out var group))
            _groups.Add((mesh,material),group=new(_root,mesh,_hardware[material&3],shade,cast));
        _items.Add(new(b.Tag,form,pose,shape,group,group.Instances.Count,lit,shade));
        group.Instances.Add(pose);
    }
    private void DrawHardware()
    {
        _items.Clear();_batches=0;
        foreach(var g in _groups.Values)g.Instances.Clear();
        _focal=Focal;
        foreach(var body in _bodies.Values)
        {
            float px=body.Span*_focal/Mathf.Max(.01f,Camera.Position.DistanceTo(body.Centre));
            body.Lod=(Turntable||_mode==View.Close)&&_target==body.Tag?2:IceKit.Carrier.Level(body.Lod,px);
            if(Turntable&&body.Tag!=_target)continue;
            if(body.Asset is {} a)Equipment(body,a);
            else if(body.Tag.Id==Part.Freighter)Ship(body);
            else Community(body);
        }
        foreach(var g in _groups.Values)if(g.Submit())_batches++;
    }
    internal void Diagnostics(int mode)
    {
        if(mode is <0 or >3)throw new ArgumentOutOfRangeException(nameof(mode));
        _diagnostic=mode;
        foreach(var mat in _hardware)mat.SetShaderParameter("inspection",mode);
        foreach(var mat in _landPaint)mat.SetShaderParameter("inspection",mode);
    }
}
