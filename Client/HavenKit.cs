using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class HavenKit
{
    internal enum Part { None, City, Module, Window, Person, Ship, Berth, Site, Store, Landmark }
    internal enum View { Close, Orbit, Wide }
    internal enum Form
    {
        Original, Pier, Light, Stator, Frame, Sector, Greenhouse, Street, Gallery, Scar, Signature,
        Liner, Freighter, Freight, Cradle, Canopy, Suit, Sleeve, Ground, GroundIce, Foot, Leg, Base, Shed, Case, Food,
        Extractor, Glasshouse, Lab, Terminal, Shelter, Sensor, Crane
    }
    internal readonly record struct Tag(Part Id,int Index=0);
    private static Transform3D At(float x,float y,float z)=>new(Basis.Identity,new(x,y,z));
    private static Transform3D Turn(float a)=>new(new Basis(Vector3.Up,a),default);
    private static Transform3D Scale(Transform3D p,float k)=>new(p.Basis.Scaled(Vector3.One*k),p.Origin);
    private static Transform3D Between(Vector3 a,Vector3 b,float thickness=1)
    {
        var y=b-a;
        var z=(Mathf.Abs(y.Normalized().X)>.9f?Vector3.Back:Vector3.Right).Cross(y).Normalized();
        return new(new Basis(y.Cross(z).Normalized()*thickness,y,z*thickness),a);
    }
    private static float Intersect(Vector3 o,Vector3 d,Vector3 centre,float radius)
    {
        var delta=centre-o;
        float t=delta.Dot(d),q=radius*radius-(delta-d*t).LengthSquared();
        return q>0&&t>0?t-Mathf.Sqrt(q):float.PositiveInfinity;
    }
    internal static float RingRadius(int index)=>12.7f+5.85f*index;
    internal static int Sectors(int index)=>16+index*8;
    internal static readonly Basis GalleryAxes=new(Vector3.Right,-Mathf.Pi/2);
    internal const float Floor=.98f,Deck=1.52f,FerryFoot=1.21f;
    private static readonly Tag Centre=new(Part.City);

    // Each public address owns a rigid pose and one or more pickable pieces.
    // Reuse cached meshes across records without assigning identity to a draw call.
    internal sealed partial class Rig
    {
        internal readonly Node3D Root=new(){Name="Haven"};
        internal readonly record struct Piece(Tag Tag,Form Form,Transform3D Pose,ArrayMesh Mesh,
            MultiMeshInstance3D Node,int Instance,bool Powered,bool Shadow);
        internal sealed class Body(Tag tag)
        {
            internal readonly Tag Tag=tag;
            internal Transform3D Pose;
            internal Vector3 Centre;
            internal float Span;
            internal bool Shadow;
            internal int Lod;
        }
        internal readonly Dictionary<Tag,Body> Bodies=new(40);
        internal readonly List<Piece> Items=new(340);
        private readonly Dictionary<Tag,Body> _pool=[];
        // Separate history for each physical bay. A close window must not force an
        // entire orbital district into its highest tier on the other side of the hub.
        private readonly byte[,] _bayLod=new byte[3,32];
        private Vector3 _eye;
        private float _focal;
        private readonly Dictionary<(Form,int,int,int),ArrayMesh> _meshes=[];
        private readonly Dictionary<ArrayMesh,ArrayMesh> _wire=[];
        private readonly Dictionary<(ArrayMesh,int),Batch> _batches=[];
        private readonly ShaderMaterial _cover=new(){Shader=new Shader{Code=ClearShell}};
        private readonly ShaderMaterial[] _paint=new ShaderMaterial[8];
        private int _mode;
        internal int Batches {get;private set;}
        internal World World=null!;
        internal HavenProgram Program=>World.Haven!;
        internal long Time=>World.Seconds;
        internal Vector3 Home,Sun;
        internal float HomeRadius;
        internal bool Chart;
        internal int Preview;
        internal Tag Selected,Solo;
        internal Transform3D Port;
        internal readonly Transform3D[] Surfaces=new Transform3D[4];
        private sealed class Batch
        {
            private readonly MultiMesh _data=new(){TransformFormat=MultiMesh.TransformFormatEnum.Transform3D};
            internal readonly MultiMeshInstance3D Node;
            internal readonly List<Transform3D> Poses=new(12);
            internal Batch(Node3D parent,ArrayMesh mesh,ShaderMaterial paint,bool shadow)
            {
                _data.Mesh=mesh;
                Node=new(){Multimesh=_data,MaterialOverride=paint,Layers=shadow?2u:1u,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.On};
                parent.AddChild(Node);
            }
            internal bool Submit()
            {
                int n=Poses.Count;
                if(Node.Visible!=(n>0))Node.Visible=n>0;
                if(n==0)return false;
                if(_data.InstanceCount<n)_data.InstanceCount=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n);
                if(_data.VisibleInstanceCount!=n)_data.VisibleInstanceCount=n;
                for(int i=0;i<n;i++)_data.SetInstanceTransform(i,Poses[i]);
                return true;
            }
        }
        internal Rig(Node3D parent)
        {
            parent.AddChild(Root);
            var bright=new Shader{Code=Hardware};
            var eclipse=new Shader{Code=Hardware+Umbra};
            for(int i=0;i<_paint.Length;i++)
            {
                var mat=_paint[i]=SpaceFinish.Bind(new ShaderMaterial{Shader=(i&2)!=0?eclipse:bright});
                mat.SetShaderParameter("lit",(i&1)!=0);
                mat.SetShaderParameter("terrain",(i&4)!=0);
            }
        }
        internal void Diagnostics(int mode)
        {
            _mode=mode;
            foreach(var mat in _paint)mat.SetShaderParameter("inspection",mode);
        }
        private void Set(Tag tag,Transform3D pose,float span,Vector3 offset=default)
        {
            if(!_pool.TryGetValue(tag,out var body))_pool.Add(tag,body=new(tag));
            body.Pose=pose;body.Centre=pose*offset;body.Span=span;
            Bodies.Add(tag,body);
        }
        private bool Includes(Tag tag)
        {
            if(Solo.Id==Part.None||Solo==tag)return true;
            return Solo.Id switch
            {
                Part.City=>tag.Id is Part.Module or Part.Window or Part.Berth,
                Part.Module=>tag.Id==Part.Window&&tag.Index==Solo.Index,
                Part.Site=>tag.Id is Part.Store or Part.Landmark&&tag.Index==Solo.Index,
                _=>false
            };
        }
        private void Put(Tag tag,Form form,Transform3D pose,bool power=false,int style=0,int variant=0,int bay=-1)
        {
            if(!Includes(tag))return;
            var body=Bodies[tag];
            bool ground=form is Form.Ground or Form.GroundIce;
            int level=ground?0:body.Lod;
            if(bay>=0 && Solo.Id==Part.None)
            {
                float px=8.4f*pose.Basis.X.Length()*_focal/Mathf.Max(.01f,_eye.DistanceTo(pose.Origin));
                level=IceKit.Carrier.Level(_bayLod[tag.Index,bay],px);
                _bayLod[tag.Index,bay]=(byte)level;
            }
            var key=(form,level,style,variant);
            if(!_meshes.TryGetValue(key,out var original))
                _meshes.Add(key,original=OrbitalModels.HavenMesh(form,level,style,variant));
            var mesh=original;
            if(_mode==2&&!_wire.TryGetValue(original,out mesh))
                _wire.Add(original,mesh=OrbitalModels.StationWire(original));
            int material=(power?1:0)|(body.Shadow?2:0)|(ground?4:0);
            bool transparent=form==Form.Canopy&&_mode==0;
            if(transparent)material=body.Shadow?9:8;
            if(!_batches.TryGetValue((mesh,material),out var group))
                _batches.Add((mesh,material),group=new(Root,mesh,transparent?_cover:_paint[material],body.Shadow));
            Items.Add(new(tag,form,pose,original,group.Node,group.Poses.Count,power,body.Shadow));
            group.Poses.Add(pose);
        }
        internal float Pick(Vector3 o,Vector3 direction,out Tag result)
        {
            float distance=float.PositiveInfinity;
            result=default;
            foreach(var p in Items)
            {
                var transform=p.Pose.AffineInverse();
                var hit=OrbitalModels.StationHit(p.Mesh,transform*o,transform.Basis*direction);
                if(hit>=distance)continue;
                distance=hit;result=p.Tag;
            }
            return distance;
        }
        internal void Render(Vector3 eye,float focal,Vector3 sun)
        {
            _eye=eye;_focal=focal;
            Sun=sun;Batches=0;Items.Clear();
            foreach(var g in _batches.Values)g.Poses.Clear();
            foreach(var b in Bodies.Values)
            {
                float px=b.Span*b.Pose.Basis.X.Length()*focal/Mathf.Max(.01f,eye.DistanceTo(b.Centre));
                b.Lod=Selected==b.Tag?2:IceKit.Carrier.Level(b.Lod,px);
                b.Shadow=Solo.Id==Part.None&&Intersect(b.Centre,sun,Home,HomeRadius)<float.PositiveInfinity;
                if(b.Shadow||Solo.Id!=Part.None)continue;
                for(int site=2;site<4;site++)
                {
                    var frame=Surfaces[site];
                    float radius=58*frame.Basis.X.Length();
                    if(Intersect(b.Centre,sun,frame.Origin,radius*.945f)<float.PositiveInfinity)b.Shadow=true;
                }
            }
            City();Communities();Traffic();
            foreach(var g in _batches.Values)if(g.Submit())Batches++;
        }
    }
}



