using Godot;
using Cosmos.Core;
using System;
using System.Collections.Generic;

internal sealed partial class ForgeKit
{
    internal enum Part {None,Rock,Mine,Silver,Base,Depot,Refinery,Solar,Fuel,Yard,Hull,Ferry,Lift,Climber,Port,Ship,Module,Berth}
    internal enum View {Close,Orbit,Wide}
    private static readonly Basis Reverse=new(Vector3.Up,Mathf.Pi);
    private static Transform3D At(float x,float y,float z)=>new(Basis.Identity,new(x,y,z));
    private static Transform3D Scale(Transform3D p,float unit)=>new(p.Basis.Scaled(Vector3.One*unit),p.Origin);
    private static Transform3D Rod(Vector3 a,Vector3 b)
    {
        Vector3 v=b-a;
        var z=(Mathf.Abs(v.Normalized().X)>.9f?Vector3.Back:Vector3.Right).Cross(v).Normalized();
        return new(new Basis(v.Cross(z).Normalized(),v,z),a);
    }
    private static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    private static float Span(Part p)=>p switch
    {
        Part.Silver=>118,Part.Rock=>69,Part.Mine=>18,Part.Lift=>52,Part.Climber=>4,
        Part.Solar=>32,Part.Fuel=>11,Part.Refinery=>18,Part.Yard=>26,Part.Depot=>17,
        Part.Port=>54,Part.Module=>3.5f,Part.Berth=>5,_=>14
    };
    internal readonly record struct Tag(Part Id,int Index=0)
    {
        internal int Slot=>Id switch{Part.Ship=>24+Index,Part.Berth=>56+Index,Part.Module=>64+Index,_=>(int)Id};
    }
    // A physical item always keeps its identity, even if the GPU can draw
    // dozens of them with one instanced mesh. Hits use the instance transform.
    internal sealed partial class Rig
    {
        internal readonly Node3D Root=new(){Name="FoundryFleet"};
        internal struct Body
        {
            internal bool Present,Shadow;
            internal Transform3D Pose;
            internal int Lod;
            internal Tag Tag;
            internal Vector3 Centre;
        }
        internal readonly Body[] Bodies=new Body[192];
        internal readonly record struct Piece(Tag Tag,Form Form,Transform3D Pose,ArrayMesh Mesh,MultiMeshInstance3D Node,int Instance);
        internal readonly List<Piece> Items=new(320);
        private readonly Dictionary<(Form,int,int),ArrayMesh> _meshes=[];
        private readonly Dictionary<ArrayMesh,ArrayMesh> _wires=[];
        private readonly Dictionary<(ArrayMesh,int),Group> _groups=[];
        private readonly ShaderMaterial[] _paint=new ShaderMaterial[6];
        private int _mode;
        internal int Batches {get;private set;}
        internal ForgeProgram Program=null!;
        internal long Time;
        internal Tag Solo,Selected;
        internal bool Chart;
        internal Strata Rock;
        internal Transform3D Planet,Port,Ground,Tip;
        internal Vector3 PlanetCenter,Light;
        internal float PlanetRadius;
        private int _style;
        private sealed class Group
        {
            internal readonly MultiMesh Instances=new(){TransformFormat=MultiMesh.TransformFormatEnum.Transform3D};
            internal readonly MultiMeshInstance3D Node;
            internal readonly List<Transform3D> Poses=new(8);
            internal Group(Node3D parent,ArrayMesh m,ShaderMaterial shader,bool shade)
            {
                Instances.Mesh=m;
                Node=new(){Multimesh=Instances,MaterialOverride=shader,Layers=shade?2u:1u,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.On};
                parent.AddChild(Node);
            }
            internal void Submit()
            {
                int n=Poses.Count;
                if(Node.Visible!=(n>0))Node.Visible=n>0;
                if(n==0)return;
                if(Instances.InstanceCount<n)Instances.InstanceCount=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n);
                if(Instances.VisibleInstanceCount!=n)Instances.VisibleInstanceCount=n;
                for(int i=0;i<n;i++)Instances.SetInstanceTransform(i,Poses[i]);
            }
        }
        internal Rig(Node3D parent)
        {
            parent.AddChild(Root);
            var sun=new Shader{Code=Hardware};
            var eclipse=new Shader{Code=Hardware+Umbra};
            string stone=Hardware.Replace("void fragment()",Regolith+"\nvoid fragment()")
                .Replace("vec3 tint=COLOR.rgb;",RockColour);
            var rock=new Shader{Code=stone};
            var darkRock=new Shader{Code=stone+Umbra};
            for(int i=0;i<6;i++)
            {
                _paint[i]=new ShaderMaterial{Shader=i switch{4=>rock,5=>darkRock,_=>i>=2?eclipse:sun}};
                SpaceFinish.Bind(_paint[i]).SetShaderParameter("powered",(i&1)!=0);
            }
        }
        internal void Diagnostics(int mode)
        {
            _mode=mode;
            foreach(var p in _paint)p.SetShaderParameter("inspection",mode);
        }
        internal bool Has(Tag tag)=>tag.Slot>=0&&tag.Slot<Bodies.Length&&Bodies[tag.Slot].Present&&Bodies[tag.Slot].Tag==tag;
        private void Set(Tag tag,Transform3D pose,Vector3 offset=default)
        {
            ref var item=ref Bodies[tag.Slot];
            item.Tag=tag;item.Present=true;item.Pose=pose;item.Centre=pose*offset;
        }
        private void Put(Tag tag,Form shape,Transform3D pose,bool power=false,int style=0)
        {
            if(Solo.Id!=Part.None&&tag!=Solo)return;
            ref var b=ref Bodies[tag.Slot];
            bool terrain=shape==Form.Terrain;
            var key=(shape,terrain?0:b.Lod,style);
            if(!_meshes.TryGetValue(key,out var source))_meshes.Add(key,source=OrbitalModels.ForgeMesh(shape,key.Item2,style));
            var mesh=source;
            if(_mode==2&&!_wires.TryGetValue(source,out mesh))_wires.Add(source,mesh=OrbitalModels.StationWire(source));
            int mat=terrain?4+(b.Shadow?1:0):(b.Shadow?2:0)+(power?1:0);
            var batch=(mesh,mat);
            if(!_groups.TryGetValue(batch,out var group))_groups.Add(batch,group=new Group(Root,mesh!,_paint[mat],b.Shadow));
            Items.Add(new(tag,shape,pose,source,group.Node,group.Poses.Count));
            group.Poses.Add(pose);
        }
        internal float Pick(Vector3 o,Vector3 d,out Tag tag)
        {
            float best=float.PositiveInfinity;
            tag=default;
            foreach(var item in Items)
            {
                var local=item.Pose.AffineInverse();
                float t=OrbitalModels.StationHit(item.Mesh,local*o,local.Basis*d);
                if(t>=best)continue;
                best=t;tag=item.Tag;
                if(item.Form==Form.Terrain)
                {
                    var hit=local*(o+t*d);
                    if(hit.Y>Rock.Radius-8&&Mathf.Abs(hit.X)<10.5f&&Mathf.Abs(hit.Z)<5.8f)tag=new(Part.Mine);
                }
            }
            return best;
        }
        internal void Render(Vector3 eye,float focal,Vector3 sun)
        {
            Light=sun;
            Items.Clear();Batches=0;
            foreach(var g in _groups.Values)g.Poses.Clear();
            for(int i=1;i<Bodies.Length;i++)
            {
                ref var body=ref Bodies[i];
                if(!body.Present)continue;
                var id=body.Tag.Id;
                float diameter=Span(id)*body.Pose.Basis.X.Length()*focal/Mathf.Max(.01f,eye.DistanceTo(body.Centre));
                body.Lod=IceKit.Carrier.Level(body.Lod,diameter);
                if(body.Tag==Selected)body.Lod=2;
                bool exposed=Solo.Id==Part.None&&Blocked(body.Centre,sun,PlanetCenter,PlanetRadius)<float.PositiveInfinity;
                body.Shadow=exposed||Program.Shadow&&id is Part.Solar or Part.Fuel or Part.Yard or Part.Depot or Part.Refinery or Part.Port or Part.Berth or Part.Module;
                if(!body.Shadow&&id is not (Part.Rock or Part.Silver)&&Solo.Id==Part.None)
                    body.Shadow=Blocked(body.Centre,sun,Planet.Origin,Rock.Radius*Planet.Basis.X.Length()*.9f)<float.PositiveInfinity;
            }
            Surface();Industry();Traffic();
            foreach(var g in _groups.Values){g.Submit();if(g.Poses.Count>0)Batches++;}
        }
    }
    private static float Blocked(Vector3 o,Vector3 d,Vector3 centre,float r)
    {
        var delta=centre-o;
        float t=delta.Dot(d);
        float h=r*r-(delta-d*t).LengthSquared();
        return h>0&&t>0?t-Mathf.Sqrt(h):float.PositiveInfinity;
    }
    private const string Hardware="""
        shader_type spatial;
        render_mode cull_back;
        uniform bool powered;
        uniform int inspection;
        varying vec3 site;
        """+SpaceFinish.Surface+"""
        void vertex(){site=VERTEX;coat_point=VERTEX;coat_axis=NORMAL;}
        void fragment(){
            vec3 tint=COLOR.rgb;
            bool lamp=COLOR.a<0.3;
            bool metal=COLOR.a>0.6 && COLOR.a<0.9;
            if(lamp&&!powered)tint=vec3(0.058,0.086,0.112);
            if(!OUTPUT_IS_SRGB)tint=pow(tint,vec3(2.2));
            ALBEDO=inspection==3?vec3(.59):tint*.92;
            METALLIC=metal?.49:.036;
            ROUGHNESS=metal?.34:(COLOR.a<.6?.22:.59);
            if(inspection==0)coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
            if(inspection==0&&lamp&&powered)EMISSION=tint*1.23;
            if(inspection==1||inspection==2){
                METALLIC=0.0;SPECULAR=0.0;ALBEDO=vec3(0.0);
                if(inspection==1)EMISSION=vec3(1.0/(1.0+max(0.0,-VERTEX.z)*.029));
                else{
                    vec3 bary=smoothstep(vec3(0.0),max(vec3(.00001),fwidth(COLOR.rgb)*.81),COLOR.rgb);
                    EMISSION=mix(vec3(.68,.92,1.0),vec3(.007,.017,.041),min(bary.x,min(bary.y,bary.z)));
                }
            }
        }
        """;
    private const string Umbra="""
        void light(){
            if(LIGHT_COLOR.b>LIGHT_COLOR.r)
                DIFFUSE_LIGHT+=max(0.0,dot(NORMAL,LIGHT))*ATTENUATION*LIGHT_COLOR/PI;
        }
        """;
    private const string RockColour="""
        float ridge=stone(site*.52)+stone(site*1.93)*.54;
        float strata=stone(site*vec3(.68,3.7,.56)+ridge*3.24);
        float grit=stone(site*14.95)*.18+stone(site*36.87)*.11;
        float vein=abs(fract(strata*.46+ridge*1.24)-.5);
        vec3 tint=COLOR.rgb*(.46+grit+.31*ridge+.39*strata);
        tint+=vec3(.16,.097,.048)*(1.-smoothstep(.0,.041,vein));
        """;
    private const string Regolith="""
        float fleck(vec3 v){
            v=fract(v*vec3(.1031,.1030,.0973));
            v+=dot(v,v.yzx+33.33);
            return fract((v.x+v.y)*v.z);
        }
        float stone(vec3 p){
            vec3 b=floor(p);vec3 f=fract(p);f=f*f*(3.0-2.0*f);
            vec3 x=vec3(1.,0.,0.),y=x.yxz,z=x.yzx;
            return mix(mix(mix(fleck(b),fleck(b+x),f.x),mix(fleck(b+y),fleck(b+x+y),f.x),f.y),
                       mix(mix(fleck(b+z),fleck(b+x+z),f.x),mix(fleck(b+y+z),fleck(b+x+y+z),f.x),f.y),f.z);
        }
        """;
}
