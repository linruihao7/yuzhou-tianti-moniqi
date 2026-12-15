using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class IceKit
{
    internal enum Part { None, Mother, Probe, Lander, Rover, Capsule, Site, Planet }
    internal enum View { Close, Orbit, Ground }
    private const float Radius=220, OrbitRadius=282;
    private static readonly Basis HalfTurn=new(Vector3.Up,Mathf.Pi);
    private static Transform3D At(float x,float y,float z)=>new(Basis.Identity,new(x,y,z));
    private static float Ease(float a)=>Mathf.SmoothStep(0,1,a);
    private static float Ground(float x,float z)=>(float)IceTerrain.Height(x,z);
    private static Basis Frame(float longitude)
    {
        var normal=new Vector3(Mathf.Sin(longitude),0,Mathf.Cos(longitude));
        return new(new(normal.Z,0,-normal.X),normal,Vector3.Down);
    }
    private static Transform3D Orbit(float a,float radius)
    {
        Basis b=Frame(a);
        return new(b,b.Y*radius);
    }
    private static Transform3D Segment(Vector3 a,Vector3 b)
    {
        var y=b-a;
        var z=(Math.Abs(y.Normalized().X)>.9f?Vector3.Back:Vector3.Right).Cross(y).Normalized();
        return new(new(y.Cross(z).Normalized(),y,z),a);
    }

    // The same visitor rig can be driven in a compressed system chart and in
    // the metre-scale survey scene. The chart only submits attached payloads.
    internal sealed class Carrier
    {
        internal Node3D Root { get; }=new(){Name="DeepSurvey"};
        internal sealed class Item(MeshInstance3D node)
        {
            internal readonly MeshInstance3D Node=node;
            internal ArrayMesh Shape=null!;
            internal Part Id;
            internal Form Form;
        }
        internal readonly List<Item> Items=new();
        internal int Count;
        internal Part Solo;
        internal readonly Transform3D[] Poses=new Transform3D[8];
        internal readonly bool[] Present=new bool[8];
        internal readonly int[] Levels=[2,2,2,2,2,2,2,2];
        internal readonly bool[] Shadow=new bool[8];
        internal int Wheels,Feet;
        internal float FootError,WheelError,SampleError,Travel;
        private readonly Dictionary<(Form,int,int),ArrayMesh> _shapes=new();
        private readonly Dictionary<ArrayMesh,ArrayMesh> _wire=new();
        private readonly ShaderMaterial[] _material=new ShaderMaterial[4];
        private int _diagnostic;
        private const string Equipment="""
            shader_type spatial;
            render_mode cull_back;
            uniform bool power;
            uniform int inspection;
            """+SpaceFinish.Surface+"""
            void vertex(){coat_point=VERTEX;coat_axis=NORMAL;}
            void fragment(){
                vec3 base=COLOR.rgb;
                if(!OUTPUT_IS_SRGB) base=pow(base,vec3(2.2));
                bool lamp=COLOR.a<0.3;
                bool metal=COLOR.a>0.6 && COLOR.a<0.9;
                if(lamp&&!power) base=vec3(0.024,0.048,0.076);
                ALBEDO=inspection==3?vec3(0.64):base;
                ROUGHNESS=metal?0.35:(COLOR.a<0.6?0.18:0.61);
                METALLIC=metal?0.41:0.04;
                if(inspection==0)coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
                if(inspection==0&&lamp&&power) EMISSION=base*0.89;
                if(inspection==1 || inspection==2){
                    SPECULAR=0.0; ALBEDO=vec3(0.0); METALLIC=0.0;
                    if(inspection==1){
                        EMISSION=vec3(1.0/(1.0+max(0.0,-VERTEX.z)*0.08));
                    }else{
                        vec3 w=smoothstep(vec3(0.0),max(vec3(0.00001),fwidth(COLOR.rgb)),COLOR.rgb);
                        EMISSION=mix(vec3(0.67,0.91,1.0),vec3(0.007,0.026,0.058),min(w.x,min(w.y,w.z)));
                    }
                }
            }
            """;
        internal Carrier(Node3D parent)
        {
            parent.AddChild(Root);
            var shader=new Shader{Code=Equipment};
            // GL Compatibility drivers can ignore a directional light's cull
            // mask. An eclipsed receiver admits only the blue bounce light.
            var shadowShader=new Shader{Code=Equipment+"""
                void light(){
                    if(LIGHT_COLOR.b>LIGHT_COLOR.r)
                        DIFFUSE_LIGHT+=max(dot(NORMAL,LIGHT),0.0)*ATTENUATION*LIGHT_COLOR/PI;
                }
                """};
            for(int i=0;i<_material.Length;i++)
            {
                _material[i]=SpaceFinish.Bind(new ShaderMaterial{Shader=i>=2?shadowShader:shader});
                _material[i].SetShaderParameter("power",(i&1)!=0);
            }
        }
        internal void Diagnostics(int mode)
        {
            _diagnostic=mode;
            foreach(var m in _material)m.SetShaderParameter("inspection",mode);
        }
        internal static int Level(int last,float diameter)
        {
            if(last==2&&diameter<136)last--;
            if(last==1&&diameter<27.2f)last--;
            if(last==0&&diameter>36.8f)last++;
            if(last==1&&diameter>184)last++;
            return last;
        }
        private void Put(Part id,Form form,Transform3D pose,bool power=false,int style=0)
        {
            if(Solo!=Part.None&&id!=Solo)return;
            if(Count==Items.Count)
            {
                var node=new MeshInstance3D{Name="Assembly"+Count,CastShadow=GeometryInstance3D.ShadowCastingSetting.On};
                Root.AddChild(node);
                Items.Add(new(node));
            }
            var p=Items[Count++];
            var key=(form,Levels[(int)id],style);
            if(!_shapes.TryGetValue(key,out var shape))
                _shapes.Add(key,shape=OrbitalModels.IceMesh(form,key.Item2,style));
            p.Id=id;
            p.Form=form;
            p.Shape=shape;
            var mesh=shape;
            if(_diagnostic==2 && !_wire.TryGetValue(shape,out mesh))
                _wire.Add(shape,mesh=OrbitalModels.StationWire(shape));
            if(p.Node.Mesh!=mesh)p.Node.Mesh=mesh;
            var mat=_material[(power?1:0)+(Shadow[(int)id]?2:0)];
            if(p.Node.MaterialOverride!=mat)p.Node.MaterialOverride=mat;
            // Exclude eclipsed pieces from the direct light's cull mask. They
            // retain the skylight and emissive lenses on their own power bus.
            uint layer=Shadow[(int)id]?2u:1u;
            if(p.Node.Layers!=layer)p.Node.Layers=layer;
            if(p.Node.Transform!=pose)p.Node.Transform=pose;
            if(!p.Node.Visible)p.Node.Visible=true;
        }
        internal float Pick(Vector3 origin,Vector3 direction,out Part part)
        {
            part=Part.None;
            float nearest=float.PositiveInfinity;
            if(!Root.IsVisibleInTree()||direction.IsZeroApprox())return nearest;
            var inv=Root.GlobalTransform.AffineInverse();
            var o=inv*origin;
            var d=inv.Basis*direction.Normalized();
            for(int i=0;i<Count;i++)
            {
                var p=Items[i];
                var local=p.Node.Transform.AffineInverse();
                float t=OrbitalModels.StationHit(p.Shape,local*o,local.Basis*d);
                if(t>=nearest)continue;
                nearest=t;
                part=p.Id;
            }
            return nearest;
        }
        internal void Sync(IceMission mission,long now,float projectedDiameter)
        {
            Locate(mission,now,true);
            for(int i=1;i<=5;i++)
                Levels[i]=Level(Levels[i],projectedDiameter*Span((Part)i)/18);
            Draw(mission,now,Vector3.Up);
        }

        private void Set(Part p,Transform3D pose)
        {
            Present[(int)p]=true;
            Poses[(int)p]=pose;
        }
        internal void Locate(IceMission m,long now,bool chart)
        {
            Array.Clear(Present);
            float a=(float)m.OrbitAngle(now),t=(float)m.Progress(now);
            float angle=(float)m.Longitude;
            Transform3D pad=Orbit(angle,Radius);
            if(!chart)
            {
                Set(Part.Planet,Transform3D.Identity);
                Set(Part.Site,pad*At((float)m.LandingX,Ground((float)m.LandingX,0),0));
            }
            if(m.Phase is IcePhase.Planned or IcePhase.Reserved or IcePhase.Cancelled)return;
            float flight=m.Phase switch
            {
                IcePhase.Outbound=>465*(1-Ease(t)),
                IcePhase.Returning=>465*Ease(t),
                IcePhase.Complete or IcePhase.Lab when m.Returned>0=>465,
                IcePhase.Loading=>465,
                _=>0
            };
            var ship=chart?Transform3D.Identity:Orbit(a,OrbitRadius+flight);
            Set(Part.Mother,ship);
            if(m.Kind==IceKind.Flyby)return;
            if(!m.Separated)Set(Part.Probe,ship*At(1,1.43f,0));
            else if(!chart)
            {
                float days=(now-m.Split)/(float)World.DaySeconds;
                // Clear the launch saddle before the lower orbit starts. The
                // first arc passes beyond the nose, never through a solar leaf.
                float turn=Ease((days-.06f)/.24f);
                var launch=Orbit(a,OrbitRadius+1.43f+10*Ease(days/.06f))*At(1,0,0);
                var free=Orbit(a+.22f*(1-Ease((days-.3f)/.48f)),Radius+36);
                Set(Part.Probe,turn<1?launch.InterpolateWith(free,turn):free);
            }
            if(m.Kind==IceKind.Orbit)return;
            bool attached=m.Released==0;
            bool ruined=Ruined(m);
            var lander=ship*At(1,-6.2f,0);
            var seat=ship*At(1,-3.02f,0);
            var landing=pad*At((float)m.LandingX,Ground((float)m.LandingX,0),0);
            if(!attached&&!chart)
            {
                if(m.Phase==IcePhase.Release)
                {
                    float sweep=Mathf.AngleDifference((float)m.OrbitAngle(m.Released),angle);
                    var arc=Orbit((float)m.OrbitAngle(m.Released)+sweep*t,Mathf.Lerp(OrbitRadius-6.2f,Radius+39,Ease(t)));
                    lander=arc*At(1-t,0,0);
                }
                else if(m.Phase==IcePhase.Descent)
                    lander=Orbit(angle,Radius+39).InterpolateWith(landing,Ease(t));
                else lander=landing;
            }
            if(attached||!chart)
            {
                Set(Part.Lander,lander);
                if(!ruined)
                {
                    var pt=m.RoverAt(now);
                    float x=(float)pt.X,z=(float)pt.Z;
                    var rover=m.Landed==0?lander:
                        pad*new Transform3D(new Basis(Vector3.Up,-(float)pt.Heading),new(x,Ground(x,z),z));
                    Set(Part.Rover,rover);
                }
            }
            if(ruined)return;
            if(m.Docked>0)Set(Part.Capsule,seat);
            else if(!chart||attached)
            {
                var capsule=lander*At(0,3.18f,0);
                if(m.Phase==IcePhase.Ascent)
                {
                    float u=Ease(t);
                    float sweep=Mathf.AngleDifference(angle,(float)m.OrbitAngle(m.Due));
                    float bend=Ease((t-.21f)/.79f);
                    capsule=Orbit(angle+bend*sweep,Mathf.Lerp(Radius+3.18f,OrbitRadius-13,u))*At(bend,0,0);
                }
                if(m.Phase==IcePhase.Dock)capsule=ship*At(1,Mathf.Lerp(-13,-3.02f,Ease(t)),0);
                Set(Part.Capsule,capsule);
            }
        }

        internal void Draw(IceMission m,long now,Vector3 sun)
        {
            Count=Feet=Wheels=0;
            WheelError=FootError=SampleError=Travel=0;
            float t=(float)m.Progress(now);
            int style=(int)((uint)(m.Mother.Serial+17*m.Owner+m.Source.Town+m.Start/World.YearSeconds)%3);
            bool uplink=m.Powered&&m.Relay;
            for(int i=1;i<=5;i++)
            {
                if(!Present[i])continue;
                var pose=Poses[i];
                var local=pose.Basis.Transposed()*sun;
                float twist=Mathf.Atan2(-local.X,local.Y);
                float aim=uplink?.61f+.18f*local.Z:.12f;
                switch((Part)i)
                {
                    case Part.Mother:
                        Put(Part.Mother,Form.Bus,pose,true,style);
                        for(int s=-1;s<=1;s+=2)
                        {
                            var b=new Basis(Vector3.Back,twist)*(s>0?Basis.Identity:HalfTurn);
                            Put(Part.Mother,Form.Array,pose*new Transform3D(b,new(-5.72f,0,s*2.14f)),false,style);
                        }
                        Put(Part.Mother,Form.Dish,pose*new Transform3D(new Basis(Vector3.Right,aim),new(-3.25f,2.18f,0)));
                        Put(Part.Mother,Form.Yoke,pose*new Transform3D(new Basis(Vector3.Back,
                            m.Phase==IcePhase.Outbound?.18f:-.57f+.18f*local.Z),new(6.3f,-1.39f,0)));
                        break;
                    case Part.Probe:
                        Put(Part.Probe,Form.Probe,pose,m.Powered);
                        for(int s=-1;s<=1;s+=2)
                        {
                            var b=new Basis(Vector3.Back,m.Separated?twist:0)*(s>0?Basis.Identity:HalfTurn);
                            Put(Part.Probe,Form.Paddle,pose*new Transform3D(b,new(0,0,s*.76f)));
                        }
                        Put(Part.Probe,Form.Receiver,pose*new Transform3D(new Basis(Vector3.Right,aim),new(0,1.29f,0)));
                        float tilt=m.Powered&&m.Separated?-.7f+.31f*Mathf.Sin((float)m.OrbitAngle(now)*3):.49f;
                        Put(Part.Probe,Form.Sounder,pose*new Transform3D(new Basis(Vector3.Back,tilt),new(.64f,0,0)));
                        break;
                    case Part.Lander: Platform(m,pose,t,style); break;
                    case Part.Rover: Crawler(m,pose,t); break;
                    case Part.Capsule:
                        Put(Part.Capsule,Form.Ascent,pose,m.Powered);
                        if(m.InCapsule>0)Put(Part.Capsule,Form.Seal,pose*At(.56f,.48f,0),true);
                        break;
                }
            }
            for(int i=Count;i<Items.Count&&Items[i].Node.Visible;i++)Items[i].Node.Visible=false;
        }

        private void Platform(IceMission m,Transform3D pose,float t,int style)
        {
            if(Ruined(m))
            {
                Put(Part.Lander,Form.Ruin,pose*new Transform3D(new Basis(Vector3.Back,.78f),new(0,.16f,0)));
                return;
            }
            bool down=m.Landed>0;
            float contact=down?1:m.Phase==IcePhase.Descent?Ease(t):0;
            Put(Part.Lander,Form.Descent,pose,m.Powered,style);
            float open=down?1:m.Phase==IcePhase.Descent?Ease((t-.68f)/.32f):0;
            Put(Part.Lander,Form.Door,pose*new Transform3D(new Basis(Vector3.Back,open*1.61f),new(1.28f,1.93f,0)));
            // Restraints bear on the edges of the rover deck until touchdown.
            // Retract before the first wheel moves along the deployment path.
            float slack=m.Phase==IcePhase.Landed?Ease(t):m.Deployed?1:0;
            for(int s=-1;s<=1;s+=2)
                Put(Part.Lander,Form.Link,pose*Segment(new(0,1.93f,s*.54f),new(0,.934f+.84f*slack,s*.54f)));
            for(int s=-1;s<=1;s+=2)
                for(int d=-1;d<=1;d+=2)
                {
                    float x=s*1.55f,z=d*1.55f;
                    var foot=new Vector3(x,Ground(x,z)*contact,z);
                    Put(Part.Lander,Form.Shoe,pose*new Transform3D(Basis.Identity,foot));
                    var joint=foot+Vector3.Up*.17f;
                    Put(Part.Lander,Form.Piston,pose*Segment(new(.99f*s,2.18f,.99f*d),joint));
                    Put(Part.Lander,Form.Stay,pose*Segment(new(.47f*s,1.89f,1.24f*d),joint));
                    Put(Part.Lander,Form.Stay,pose*Segment(new(1.24f*s,1.89f,.47f*d),joint));
                    if(down)
                    {
                        Feet++;
                        FootError=Mathf.Max(FootError,Mathf.Abs(foot.Y-Ground(x,z)));
                    }
                }
            if(m.Phase==IcePhase.Unload && m.OnRover>0)
            {
                var rover=Poses[(int)Part.Rover];
                var start=rover*new Vector3(.02f,1.09f,0);
                var end=pose*new Vector3(.56f,3.66f,0);
                var hold=SampleLift(pose,start,end,t);
                var elbow=pose*new Vector3(1.96f,2.65f,0);
                Put(Part.Lander,Form.Piston,Segment(pose*new Vector3(1.35f,2.49f,0),elbow));
                Put(Part.Lander,Form.Link,Segment(elbow,hold));
            }
        }
        private static Vector3 SampleLift(Transform3D pose,Vector3 start,Vector3 end,float t)
        {
            var knee=pose*new Vector3(2.67f,3.67f,0);
            return t<.53f?start.Lerp(knee,Ease(t/.53f)):knee.Lerp(end,Ease((t-.53f)/.47f));
        }
        private void Crawler(IceMission m,Transform3D pose,float t)
        {
            bool down=m.Landed>0;
            bool active=m.Powered&&m.Battery>0&&m.Phase!=IcePhase.Stranded;
            Put(Part.Rover,Form.Buggy,pose,active);
            float yaw=active&&m.Deployed?-.46f+.44f*Mathf.Sin((m.StepIndex+t)*2.5f):0;
            Put(Part.Rover,Form.Turret,pose*new Transform3D(new Basis(Vector3.Up,yaw),new(.375f,1.3f,0)),active);
            var plane=Orbit((float)m.Longitude,Radius).AffineInverse()*pose;
            var last=Vector2.Zero;
            foreach(var leg in m.Route)
            {
                var p=new Vector2((float)leg.Point.X,(float)leg.Point.Z);
                Travel+=p.DistanceTo(last);
                last=p;
            }
            if(down)Travel+=last.DistanceTo(new(plane.Origin.X,plane.Origin.Z));
            float contact=down?1:m.Phase==IcePhase.Descent?Ease(t):0;
            for(int s=-1;s<=1;s+=2)
                for(int j=-1;j<=1;j++)
                {
                    var axis=new Vector3(j*.61f,0,s*.666f);
                    var at=plane*axis;
                    float baseY=down?Ground(at.X,at.Z)-plane.Origin.Y:contact*Ground(axis.X,axis.Z);
                    var hub=axis+Vector3.Up*(baseY+.28f);
                    var line=new Transform3D(new Basis(Vector3.Back,-Travel/.28f),hub);
                    Put(Part.Rover,Form.Tyre,pose*line);
                    Put(Part.Rover,Form.Link,pose*Segment(new(j*.375f,.59f,s*.409f),hub));
                    if(down)
                    {
                        Wheels++;
                        var foot=plane*hub-Vector3.Up*.28f;
                        WheelError=Mathf.Max(WheelError,Mathf.Abs(foot.Y-Ground(foot.X,foot.Z)));
                    }
                }
            var tool=new Vector3(.926f,.424f,0);
            if(m.Phase==IcePhase.Sampling)
            {
                var target=plane.AffineInverse()*new Vector3(12.4f,Ground(12.4f,0),0);
                tool=tool.Lerp(target,Ease(t/.44f));
                if(t>=.44f)SampleError=tool.DistanceTo(target);
            }
            var pivot=new Vector3(.748f,.75f,0);
            var elbow=new Vector3((tool.X+pivot.X)*.5f,.98f,0);
            Put(Part.Rover,Form.Link,pose*Segment(pivot,elbow));
            Put(Part.Rover,Form.Link,pose*Segment(elbow,tool+Vector3.Up*.35f));
            Put(Part.Rover,Form.Drill,pose*new Transform3D(new Basis(Vector3.Up,m.Phase==IcePhase.Sampling?25*t:0),tool));
            if(m.OnRover>0)
            {
                var can=pose*new Vector3(.02f,1.09f,0);
                if(m.Phase==IcePhase.Unload)
                {
                    var l=Poses[(int)Part.Lander];
                    can=SampleLift(l,can,l*new Vector3(.56f,3.66f,0),t);
                }
                Put(Part.Rover,Form.Sample,new Transform3D(pose.Basis,can),true);
            }
        }
    }

    private static float Span(Part id)=>id switch
    {
        Part.Mother=>18,Part.Probe=>6.7f,Part.Lander=>5,Part.Rover=>2.4f,Part.Capsule=>1.62f,_=>Radius*2
    };
}
