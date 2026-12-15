using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class EmberKit
{
    private readonly record struct Piece(Tag Tag,Form Form,ArrayMesh Mesh,Transform3D Pose,
        Batch Batch,int Instance,Color State);
    private sealed class Batch
    {
        // Compatibility packs color and custom data into one instance stream.
        // Initialize the color explicitly so baked vertex colors and alpha survive.
        internal readonly MultiMesh Data=new(){TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,UseCustomData=true};
        internal readonly MultiMeshInstance3D Node;
        internal readonly List<(Transform3D Pose,Color State)> Items=[];
        internal Batch(Node3D root,ArrayMesh mesh,ShaderMaterial paint)
        {
            Data.Mesh=mesh;
            Node=new(){Multimesh=Data,MaterialOverride=paint};
            root.AddChild(Node);
        }
        internal void Submit()
        {
            int n=Items.Count;
            if(Node.Visible!=(n>0))Node.Visible=n>0;
            if(n==0)return;
            if(Data.InstanceCount<n)
            {
                int capacity=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n);
                Data.InstanceCount=capacity;
                for(int i=0;i<capacity;i++)Data.SetInstanceColor(i,Colors.White);
            }
            if(Data.VisibleInstanceCount!=n)Data.VisibleInstanceCount=n;
            for(int i=0;i<n;i++)
            {
                Data.SetInstanceTransform(i,Items[i].Pose);
                Data.SetInstanceCustomData(i,Items[i].State);
            }
        }
    }
    private readonly Dictionary<ArrayMesh,Batch> _batches=[];
    private readonly Dictionary<(Form,int,int),ArrayMesh> _meshes=[];
    private readonly Dictionary<ArrayMesh,ArrayMesh> _wires=[];
    private readonly List<Piece> _pieces=new(196);
    private void Put(Body b,Form form,Transform3D pose,int variant=0,bool? lit=null,float wear=-1)
    {
        int level=b.Level;
        var key=(form,variant,level);
        if(!_meshes.TryGetValue(key,out var physical))
            _meshes.Add(key,physical=OrbitalModels.EmberMesh(form,level,variant));
        var mesh=physical;
        if(_diagnostic==2&&!_wires.TryGetValue(physical,out mesh))
            _wires.Add(physical,mesh=OrbitalModels.StationWire(physical));
        if(!_batches.TryGetValue(mesh,out var group))
            _batches.Add(mesh,group=new(_root,mesh,_hardware));
        if(wear<0)wear=b.Tag.Id switch
        {
            Part.Ruin=>.94f,Part.Dock=>P.Dock.Relit>0?.48f:Math.Clamp(P.Dock.Wear*.008f,0,.72f),
            Part.Home or Part.Mine or Part.Builder when P.Extinct!=0=>.74f,
            Part.Ark=>Math.Clamp(P.ArkWear*.0075f,0,.72f),_=>0
        };
        var data=new Color((lit??b.Powered)?1:0,wear,b.Shadow?1:0,form==Form.HotRing?1:0);
        _pieces.Add(new(b.Tag,form,physical,pose,group,group.Items.Count,data));
        group.Items.Add((pose,data));
    }
    private void Assemble()
    {
        _pieces.Clear();
        foreach(var batch in _batches.Values)batch.Items.Clear();
        foreach(var b in _bodies.Values)
        {
            float pixels=b.Span*_focal/Mathf.Max(.001f,Camera.Position.DistanceTo(b.Pivot));
            b.Level=(_mode is View.Close or View.Ground||Turntable)&&b.Tag==_target?2:
                IceKit.Carrier.Level(b.Level,pixels);
            if((Turntable&&b.Tag!=_target)||b.Tag.Id is Part.Star or Part.Collector)continue;
            switch(b.Tag.Id)
            {
                case Part.Dock:case Part.Ruin:Port(b);break;
                case Part.Mine:Quarry(b);break;
                case Part.Home:case Part.Colony:Settlement(b);break;
                case Part.Builder:Constructor(b,P.Builders[b.Tag.Index]);break;
                case Part.Relay:Transponder(b);break;
                default:Spacecraft(b,_flights[b.Tag]);break;
            }
        }
        foreach(var batch in _batches.Values)batch.Submit();
    }
    private void Port(Body b)
    {
        var frame=b.Pose;
        var d=P.Dock;
        int yard=Style;
        bool damaged=d.Dark>0,reopened=d.Relit>0;
        bool running=b.Powered&&P.Shipping&&P.Extinct==0&&P.Decision is 1 or 3;
        float rotation=b.Powered?Cycle(13,reopened?d.Relit:d.Built):Angle(d.Dark>0?d.Dark:_now,13);
        Put(b,Form.Slip,frame,yard);
        Put(b,Form.Shackle,frame,yard);
        Put(b,Form.Spire,Scale(frame*At(9.16f,4.91f,4.74f)*Pitch(-Mathf.Pi*.5f),.78f),yard);
        for(int j=0;j<3;j++)Put(b,Form.Lock,frame*Berth(j));
        float gate=running?Mathf.Sin(Cycle(9))*6.8f:-8.3f;
        Put(b,Form.Carriage,frame*At(gate,0,0),0,running||reopened);
        var kiln=frame*At(0,0,-15);
        Put(b,Form.Furnace,kiln,yard);
        Put(b,Form.HotRing,kiln,0,b.Powered&&(running||P.Output>0||reopened));
        Put(b,Form.Collar,Scale(kiln*At(0,6.24f,0)*Turn(rotation),.76f));
        Put(b,Form.Dish,Scale(kiln*At(0,6.78f,0)*Turn(-rotation)*Pitch(.33f),2.47f),0,b.Powered&&P.Receiver);
        foreach(int sign in Signs)
        {
            var side=frame*At(sign*10.6f,0,-15)*Turn(Mathf.Pi*.5f*sign);
            if(sign<0&&damaged)
            {
                Put(b,Form.Torn,side,0,false,.9f);
                if(!reopened)continue;
                Put(b,Form.Built,side,0,true,0);
                side*=At(0,0,3.79f);
            }
            var axis=side*Roll(sign*(b.Powered?.25f+.17f*Mathf.Sin(Cycle(41)):
                -1.04f));
            Put(b,Form.Slat,axis,reopened&&sign<0?(yard+1)%3:yard,wear:reopened&&sign<0?0:-1);
        }
        if(d.Protected>0)Put(b,Form.Commemorative,frame*At(0,4.76f,-15)*Turn(.19f),0,false,.1f);
        if(d.Pressure>0)
            Put(b,Form.Keel,Scale(frame*At(-9.1f,1.88f,-5.21f),1.41f),yard);
        else Put(b,Form.Torn,frame*At(-9.1f,1.88f,-5.21f)*Pitch(-1.47f),0,false);
        if(reopened)
        {
            Put(b,Form.Beacon,Scale(frame*At(9.16f,5.36f,3.17f),1.76f),0,true,0);
            Put(b,Form.Beacon,Scale(frame*At(-9.16f,5.36f,4.74f),1.76f),0,true,0);
        }
        int slots=Math.Min(6,P.Stock/2);
        for(int i=0;i<slots;i++)Put(b,Form.Pack,frame*At((i-2.5f)*2.44f,-1.03f,4.24f),i%3,false);
    }

    private void Constructor(Body b,EmberBuilder ship)
    {
        var p=b.Pose;int style=(Style+ship.Index)%3;
        Put(b,Form.Ship,p,style);
        float u=Ease((float)ship.Progress(_now));
        bool unload=ship.Leg==EmberLeg.Unload;
        bool assemble=ship.Leg==EmberLeg.Assemble;
        float rise=ship.Leg==EmberLeg.Loading?1-u:0;
        float lower=unload?Ease(u/.34f):0;
        float slide=unload?Ease((u-.34f)/.66f):0;
        var hold=new Vector3(slide*8.68f,-.63f-rise*2.08f-lower*2.47f,0);
        if(ship.Cargo>0)Put(b,Form.Load,p*new Transform3D(Basis.Identity,hold),style,false);
        if(ship.Target<0||ship.Target>=P.Collectors.Count||!(assemble||unload||ship.Leg==EmberLeg.Lock))return;
        var panel=_swarm.Pose(ship.Target);
        var shoulder=new Vector3(2.48f,-.12f,1.12f);
        var grip=assemble?
            p.AffineInverse()*(panel*new Vector3(.112f,.34f-.65f*u,.109f)):
            hold+new Vector3(1.47f,.11f,1.14f);
        var elbow=shoulder.Lerp(grip,.51f)+new Vector3(0,-1.73f,2.39f);
        Put(b,Form.Boom,p*Rod(shoulder,elbow));
        Put(b,Form.Boom,p*Rod(elbow,grip));
        Put(b,Form.Joint,p*new Transform3D(Basis.Identity,elbow));
        Put(b,Form.Tool,p*new Transform3D(Basis.Identity,grip),0,b.Powered&&ship.Remaining==0);
    }
    private void Transponder(Body b)
    {
        var pose=b.Pose;
        int design=(Style+b.Tag.Index+1)%3;
        Put(b,Form.Relay,pose,design);
        Put(b,Form.Dish,Scale(pose*At(0,.76f,0),1.37f));
        foreach(int sign in Signs)
            Put(b,Form.Vane,Scale(pose*At(.24f*sign,-.13f,0)*Turn(sign<0?Mathf.Pi:0)*
                Pitch(b.Powered?.27f:-.91f),.79f),design);
    }
    private void Spacecraft(Body b,EmberFlight f)
    {
        var pose=b.Pose;
        int design=Turntable&&StylePreview>=0?Style:(Style+Math.Abs(f.Ship%6))%6;
        switch(b.Tag.Id)
        {
            case Part.Scout:
                Put(b,Form.SailBus,pose,design);
                Put(b,Form.Scanner,pose*At(2.14f,2.18f,0)*Turn(b.Powered?Cycle(23):0));
                if(f.Cargo>0)Put(b,Form.Probe,pose*At(0,-1.87f,0),design);
                break;
            case Part.Ark:
                if(f.Kind==EmberTrip.Evacuate)
                {
                    // This smaller passenger liner carries evacuees. Its
                    // belly collar remains clear after jettisoning the load.
                    Put(b,Form.Liner,Scale(pose,1.79f),design);
                    if(f.Cargo>0)Put(b,Form.Pack,pose*At(0,-2.76f,0),design);
                    break;
                }
                Put(b,Form.Trunk,pose,design);
                Put(b,Form.Engine,pose*At(-7.37f,0,0),design);
                Put(b,Form.Cockpit,pose*At(8.27f,0,0),design);
                bool rotating=b.Powered&&f.Arrived==0;
                float t=Angle(rotating?_now:f.Failed>0?f.Failed:f.Arrived,11);
                for(int side=-1;side<=1;side+=2)
                {
                    var axle=pose*At(side*3.11f,0,0)*Roll(-Mathf.Pi*.5f);
                    var ring=Scale(axle*Turn(side*t),.53f);
                    Put(b,Form.Wheel,Scale(axle,.53f));
                    Put(b,Form.WheelFrame,ring);
                    for(int i=0;i<16;i++)
                    {
                        if(i%8==3||i%8==4)continue;
                        var seat=ring*Turn(i*Mathf.Tau/16)*At(0,0,HavenKit.RingRadius(0));
                        bool farm=i%3==1;
                        Put(b,farm?Form.Glass:Form.Cabin,seat,(i+design)%4,
                            b.Powered&&(!farm||P.Recycling));
                        if(i%8==1)Put(b,Form.Spire,Scale(seat*At(0,0,.6f),.55f),design);
                    }
                }
                if(f.Cargo>0)Put(b,Form.Pack,pose*At(0,-1.36f,0),design);
                break;
            default:
                if(b.Tag.Id==Part.Return)
                {
                    Put(b,Form.Ship,pose,design);
                    if(f.Cargo>0)Put(b,Form.Load,pose*At(0,-.63f,0),design);
                }
                else
                {
                    Put(b,Form.Skiff,Scale(pose,1.57f),design);
                    if(f.Cargo>0)Put(b,Form.Freight,Scale(pose,1.57f));
                }
                break;
        }
    }
}
