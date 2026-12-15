using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class EmberKit
{
    // Transform once per orbital family, upload a sector only when a slot
    // changes. A physical address never depends on its GPU instance number.
    private sealed class Swarm
    {
        private sealed class Plane
        {
            internal readonly Node3D Root=new();
            internal Transform3D Frame;
        }
        private sealed class Sector(Plane plane,int first,int count,bool relay)
        {
            internal readonly Plane Plane=plane;
            internal readonly int First=first;
            internal int Count=count;
            internal readonly string Key=relay?"HRelay":"HCollector";
            internal readonly MultiMesh Data=new(){TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                UseColors=true,UseCustomData=true,InstanceCount=12};
            internal readonly MultiMeshInstance3D Node=new(){CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            internal readonly Transform3D[] Seat=new Transform3D[12];
            internal readonly int[] Slot=new int[12];
            internal int Mask=-1,Lod,Live,Dark,Uploaded,Design=-1;
            internal float Size,Extent;
            internal Vector3 Pivot;
            internal ArrayMesh? Physical,Shown;
        }

        private readonly Node3D _root=new(){Name="Collectors"};
        private readonly List<Plane> _planes=[];
        private readonly List<Sector> _groups=[];
        private readonly List<Sector> _lookup=[];
        private readonly Dictionary<ArrayMesh,ArrayMesh> _wires=[];
        private readonly ShaderMaterial _finish;
        private readonly int[] _levels=new int[3];
        private int _slots,_instances,_dark,_batches,_solo=-1,_diagnostic;
        private Transform3D _star;
        internal float Radius {get;private set;}
        internal string Stats=>$"instances={_instances} gaps={_lookup.Count-_instances} dark={_dark} batches={_batches} orbits={_planes.Count} far={_levels[0]} mid={_levels[1]} near={_levels[2]}";
        internal Swarm(Node3D parent,ShaderMaterial paint)
        {
            _finish=paint;parent.AddChild(_root);
        }
        internal void Hide()=>_root.Visible=false;
        internal bool Has(int i)=>i>=0&&i<_lookup.Count&&_lookup[i].Slot[i-_lookup[i].First]>=0;
        internal int Level(int i)=>Has(i)?_lookup[i].Lod:-1;
        internal Transform3D Pose(int i)
        {
            if(i<0||i>=_lookup.Count)return default;
            var g=_lookup[i];return g.Plane.Frame*g.Seat[i-g.First];
        }
        internal ArrayMesh? Shape(int i)=>Has(i)?_lookup[i].Physical:null;
        internal static bool Present(EmberCollector c)=>c.Built>0&&c.Retired==0&&c.Scrapped==0;
        private static int State(EmberCollector c)=>!Present(c)?0:c.Online?1:c.Failed>0?3:2;
        private void Rebuild(EmberProgram p)
        {
            foreach(var plane in _planes)
            {
                _root.RemoveChild(plane.Root);plane.Root.QueueFree();
            }
            _planes.Clear();_groups.Clear();_lookup.Clear();_slots=p.Slots;
        }
        private void Expand(EmberProgram p)
        {
            if(p.Slots!=_slots||_lookup.Count>p.Collectors.Count)Rebuild(p);
            for(int i=_lookup.Count;i<p.Collectors.Count;i++)
            {
                var c=p.Collectors[i];
                if(c.Plane==_planes.Count)
                {
                    var plane=new Plane();_root.AddChild(plane.Root);_planes.Add(plane);
                }
                var parent=_planes[c.Plane];
                if(i==0||i%12==0||i%p.Slots==0)
                {
                    var g=new Sector(parent,i,0,c.Sector%4==0);
                    g.Node.Multimesh=g.Data;g.Node.MaterialOverride=_finish;
                    parent.Root.AddChild(g.Node);_groups.Add(g);
                }
                var group=_groups[^1];
                group.Count++;group.Mask=-1;
                _lookup.Add(group);
            }
        }
        internal void Locate(EmberProgram p,long now,Transform3D star)
        {
            _star=star;
            Expand(p);_instances=_dark=0;Radius=0;
            for(int i=0;i<_planes.Count;i++)
            {
                var plane=_planes[i];var c=p.Collectors[i*p.Slots];
                var axes=new Basis(Vector3.Right,-(float)c.Inclination)*new Basis(Vector3.Up,-(float)c.Phase(now));
                plane.Frame=star*new Transform3D(axes,default);
                plane.Root.Transform=plane.Frame;
                Radius=(float)c.Radius*star.Basis.X.Length();
            }
            foreach(var g in _groups)
            {
                int mask=0;
                for(int j=0;j<g.Count;j++)mask|=State(p.Collectors[g.First+j])<<(j*2);
                if(mask!=g.Mask)Update(g,p,mask);
                _instances+=g.Live;_dark+=g.Dark;
            }
        }
        private static void Update(Sector g,EmberProgram p,int mask)
        {
            g.Mask=mask;g.Live=g.Dark=0;g.Pivot=default;g.Extent=0;
            for(int j=0;j<g.Count;j++)
            {
                var c=p.Collectors[g.First+j];
                float a=Mathf.Tau*(c.Index%c.Slots)/c.Slots;
                var radial=new Basis(Vector3.Up,Mathf.Pi*.5f-a);
                // Tilt a failed panel nearly edge-on. The collector and its dark
                // spine still exist until the salvage event removes this slot.
                var axes=radial;
                if(c.Failed>0)axes*=new Basis(Vector3.Up,(c.Index%2==0?1:-1)*1.17f);
                float radius=(float)c.Radius;
                g.Size=radius*Mathf.Tau/c.Slots*.795f;
                var pose=Scale(new(axes,radial.Z*radius),.5f*g.Size);
                g.Seat[j]=pose;g.Pivot+=pose.Origin;
                g.Slot[j]=!Present(c)?-1:g.Live++;
                if(Present(c)&&!c.Online)g.Dark++;
            }
            g.Pivot/=g.Count;
            for(int j=0;j<g.Count;j++)g.Extent=Mathf.Max(g.Extent,g.Pivot.DistanceTo(g.Seat[j].Origin)+g.Size*.72f);
            g.Uploaded=int.MinValue;
        }
        private static void Upload(Sector g,int solo)
        {
            if(g.Uploaded==solo)return;
            int n=0;
            for(int j=0;j<g.Count;j++)
            {
                if(g.Slot[j]<0||solo>=0&&solo!=g.First+j)continue;
                int state=(g.Mask>>(j*2))&3;
                g.Data.SetInstanceTransform(n,g.Seat[j]);
                g.Data.SetInstanceColor(n,Colors.White);
                g.Data.SetInstanceCustomData(n,new(state==1?1:0,state==3?1:0,0,1));n++;
            }
            g.Data.VisibleInstanceCount=n;g.Uploaded=solo;
        }
        internal void Submit(Vector3 eye,float focal,int solo,int mode,int force,int style)
        {
            _diagnostic=mode;_solo=solo;_batches=0;Array.Clear(_levels);
            _root.Visible=solo!=-2&&_instances>0;
            if(!_root.Visible)return;
            float scale=_star.Basis.X.Length();
            foreach(var g in _groups)
            {
                bool draw=g.Live>0&&(solo<0||solo>=g.First&&solo<g.First+g.Count);
                if(g.Node.Visible!=draw)g.Node.Visible=draw;
                if(!draw)continue;
                int n=solo>=0?1:g.Live;
                float distance=eye.DistanceTo(g.Plane.Frame*g.Pivot);
                if(focal>0&&distance<g.Extent*scale*2.65f)
                {
                    distance=float.PositiveInfinity;
                    for(int j=0;j<g.Count;j++)
                        if(g.Slot[j]>=0)distance=Math.Min(distance,eye.DistanceTo(g.Plane.Frame*g.Seat[j].Origin));
                }
                bool near=solo>=0||force>=g.First&&force<g.First+g.Count;
                int level=near?2:IceKit.Carrier.Level(g.Lod,focal*g.Size*scale/Mathf.Max(.001f,distance));
                int design=solo>=0?style:(style+g.First/48+g.First/_slots)%6;
                if(g.Physical==null||level!=g.Lod||g.Design!=design)
                {
                    g.Physical=OrbitalModels.CollectorMesh(g.Key,level,design);
                    g.Design=design;
                }
                var mesh=g.Physical;
                if(mode==2&&!_wires.TryGetValue(g.Physical,out mesh))
                    _wires.Add(g.Physical,mesh=OrbitalModels.StationWire(g.Physical));
                if(g.Shown!=mesh){g.Data.Mesh=mesh;g.Shown=mesh;}
                var cast=near?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off;
                if(g.Node.CastShadow!=cast)g.Node.CastShadow=cast;
                g.Lod=level;_levels[level]+=n;
                Upload(g,solo);_batches++;
            }
        }
        internal int Pick(Vector3 origin,Vector3 direction,ref float best,float near=0)
        {
            if(!_root.Visible)return -1;
            int found=-1;float scale=_star.Basis.X.Length();
            foreach(var g in _groups)
            {
                if(g.Live==0||g.Physical==null||!g.Node.Visible||
                    Intersect(origin,direction,g.Plane.Frame*g.Pivot,g.Extent*scale)>=best)continue;
                for(int j=0;j<g.Count;j++)
                {
                    if(g.Slot[j]<0||_solo>=0&&_solo!=g.First+j)continue;
                    var pose=g.Plane.Frame*g.Seat[j];
                    if(Intersect(origin,direction,pose.Origin,g.Size*scale*.72f)>=best)continue;
                    var inv=pose.AffineInverse();
                    float t=OrbitalModels.StationHit(g.Physical,inv*origin,inv.Basis*direction);
                    if(t>=best||t<near)continue;
                    best=t;found=g.First+j;
                }
            }
            return found;
        }
        internal int Verify(EmberProgram p,long now)
        {
            int checkedCount=0;
            foreach(var g in _groups)
            {
                if(g.Live==0||!_root.Visible||!g.Node.Visible)continue;
                int n=0;var frame=g.Plane.Root.Transform;
                if(g.Physical==null||!g.Physical.GetAabb().HasVolume()||g.Data.Mesh!=g.Shown||
                    _diagnostic!=2&&g.Shown!=g.Physical)throw new InvalidOperationException("ember mesh "+g.First);
                for(int j=0;j<g.Count;j++)
                {
                    int i=g.First+j;
                    if(_solo>=0&&_solo!=i)continue;
                    var c=p.Collectors[i];
                    if(Has(i)!=Present(c)||c.Index!=i)throw new InvalidOperationException("ember index "+i);
                    if(!Has(i))continue;
                    var pose=frame*g.Data.GetInstanceTransform(n);
                    double a=c.Angle(now),s=Math.Sin(a);
                    var expected=_star*(new Vector3((float)Math.Cos(a),(float)(s*Math.Sin(c.Inclination)),
                        (float)(s*Math.Cos(c.Inclination)))*(float)c.Radius);
                    if(pose.Basis.Determinant()<=0||!pose.IsFinite()||expected.DistanceTo(pose.Origin)>.0005f||
                        pose.Origin.DistanceTo(Pose(i).Origin)>.0005f||(g.Data.GetInstanceCustomData(n).R>.5f)!=c.Online)
                        throw new InvalidOperationException($"ember address {i} ID={c.Id} {pose.Origin} {expected}");
                    n++;checkedCount++;
                }
                if(n!=g.Data.VisibleInstanceCount)throw new InvalidOperationException("ember batch "+g.First);
            }
            if(_solo==-1&&checkedCount!=_instances)throw new InvalidOperationException("ember collector total");
            return checkedCount;
        }
    }

    // No simulation or second set of coordinates in the normal-world chart.
    internal sealed class Chart
    {
        private readonly Swarm _swarm;
        private EmberProgram? _current;
        private Transform3D _star;
        internal Chart(Node3D parent)
        {
            var paint=SpaceFinish.Bind(new ShaderMaterial{Shader=new Shader{Code=ChartFinish}});
            _swarm=new(parent,paint);
        }
        internal void Sync(World w,Transform3D star)
        {
            if(w.Ember is not {} p||p.Collectors.Count==0){Hide();return;}
            _current=p;_star=star;
            _swarm.Locate(p,w.Seconds,star);
            _swarm.Submit(default,0,-1,0,-1,Math.Abs(p.Style%6));
        }
        internal void Hide(){_swarm.Hide();_current=null;}
        internal int Pick(Vector3 rayOrigin,Vector3 direction,ref float best)=>_swarm.Pick(rayOrigin,direction,ref best);
        internal Vector2 Probe(Camera3D camera)
        {
            if(_current==null)return new(-1,-1);
            var projection=camera.GetCameraTransform();
            var size=camera.GetViewport().GetVisibleRect().Size;
            float focal=size.Y*camera.Near/camera.Size;
            var shift=camera.FrustumOffset*(focal/camera.Near);
            var axis=size*.5f+new Vector2(-shift.X,shift.Y);
            for(int i=0;i<_current.Collectors.Count;i++)
            {
                if(!_swarm.Has(i))continue;
                var delta=_swarm.Pose(i).Origin-projection.Origin;
                var local=projection.Basis.Transposed()*delta;
                if(local.Z>=-camera.Near)continue;
                Vector2 pixel=axis+new Vector2(local.X,-local.Y)*(focal/-local.Z);
                if(pixel.X<1||pixel.Y<1||pixel.X>=size.X-1||pixel.Y>=size.Y-1)continue;
                var ray=delta.Normalized();
                float best=Intersect(projection.Origin,ray,_star.Origin,_star.Basis.X.Length());
                if(Pick(projection.Origin,ray,ref best)==i)return pixel;
            }
            return new(-1,-1);
        }
    }
}
