using Godot;
using Cosmos.Core;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.Json;
using HP=HavenKit.Part;
using HF=HavenKit.Form;
using HV=HavenKit.View;
using Env=System.Environment;

internal sealed partial class HavenKit
{
    internal sealed partial class Rig
    {
        internal readonly Dictionary<string,ArrayMesh> Library=new();
        internal bool Enhanced,Recording;
        internal readonly List<string> ModelIds=new();
        internal readonly Dictionary<string,ArrayMesh> References=new();
        internal static bool Revised(Form form,int style)=>form switch{
            Form.Sector or Form.Greenhouse or Form.Frame or Form.Stator or Form.Street=>true,
            Form.Signature=>style is 2 or 3,
            _=>false};
        private ArrayMesh ReviewPart(ArrayMesh original,Form form,int style,int variant)
        {
            string id=$"{form}_{style}_{variant}";
            if(Recording)ModelIds.Add(id);
            if(!Enhanced||!Revised(form,style))return original;
            if(!Library.TryGetValue(id,out var mesh))throw new InvalidDataException("missing Blender asset "+id);
            return mesh;
        }
    }
    internal void SaveAssembly(string path)
    {
        var entries=new List<object>();var refData=new Dictionary<string,object>();
        int j=0;
        foreach(var item in _rig.Items)
        {
            string key=_rig.ModelIds[j++];
            if(item.Tag.Id is not (Part.City or Part.Berth or Part.Module or Part.Window))continue;
            var t=item.Pose;var u=t.Basis;
            float[] matrix=[u.X.X,u.Y.X,u.Z.X,t.Origin.X,u.X.Y,u.Y.Y,u.Z.Y,t.Origin.Y,u.X.Z,u.Y.Z,u.Z.Z,t.Origin.Z];
            bool replace=Rig.Revised(item.Form,int.Parse(key.Split('_')[1]));
            entries.Add(new {key,matrix,replace,lit=item.Powered,tag=item.Tag.Id.ToString(),index=item.Tag.Index});
            if(replace||refData.ContainsKey(key))continue;
            using var data=item.Mesh.SurfaceGetArrays(0);
            refData.Add(key,new{
                v=data[(int)Mesh.ArrayType.Vertex].AsVector3Array().SelectMany(v=>new float[]{v.X,v.Y,v.Z}).ToArray(),
                f=data[(int)Mesh.ArrayType.Index].AsInt32Array(),
                colors=data[(int)Mesh.ArrayType.Color].AsColorArray().Select(c=>c.ToHtml()).ToArray()});
        }
        File.WriteAllText(path,JsonSerializer.Serialize(new{entries,refData,seconds=_rig.World.Seconds,world=_rig.World.Digest()}));
        GD.Print($"ARC_LAYOUT pieces={entries.Count} originals={refData.Count} recorded={j}");
    }
    internal void ReadBlender(string art)
    {
        using var input=JsonDocument.Parse(File.ReadAllText(Path.Combine(art,"Haven.json")));
        var palette=input.RootElement.GetProperty("palette");
        var parts=input.RootElement.GetProperty("parts");
        using var importer=new GltfDocument();
        using var state=new GltfState();
        if(importer.AppendFromFile(Path.Combine(art,"Haven.glb"),state)!=Error.Ok)throw new IOException("Cannot load Blender library");
        var root=importer.GenerateScene(state);
        int triangles=0;
        try
        {
            void Visit(Node node)
            {
                if(node is MeshInstance3D item)
                {
                    var src=item.Mesh;string id=item.Name.ToString();
                    if(!parts.TryGetProperty(id,out var expected))throw new InvalidDataException("unexpected part "+id);
                    if(!item.Transform.IsEqualApprox(Transform3D.Identity))throw new InvalidDataException("pivot "+id);
                    var vv=new List<Vector3>();var nn=new List<Vector3>();var cc=new List<Color>();var ii=new List<int>();
                    for(int s=0;s<src.GetSurfaceCount();s++)
                    {
                        using var data=src.SurfaceGetArrays(s);
                        var v=data[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        var n=data[(int)Mesh.ArrayType.Normal].AsVector3Array();
                        var indices=data[(int)Mesh.ArrayType.Index].AsInt32Array();
                        string name=src.SurfaceGetMaterial(s).ResourceName;
                        if(!palette.TryGetProperty(name,out var paint))throw new InvalidDataException("palette "+name);
                        var tint=new Color(paint.GetString()!);
                        if(n.Length!=v.Length||indices.Length%3!=0)throw new InvalidDataException("triangles "+id);
                        foreach(int k in indices)ii.Add(k+vv.Count);
                        vv.AddRange(v);nn.AddRange(n);
                        for(int j=0;j<v.Length;j++)cc.Add(tint);
                    }
                    if(expected.GetInt32()*3!=ii.Count)throw new InvalidDataException("count "+id+" "+ii.Count);
                    int bad=0;
                    for(int k=0;k<ii.Count;k+=3){
                        int a=ii[k],b=ii[k+1],c=ii[k+2];
                        var d=(vv[c]-vv[a]).Cross(vv[b]-vv[a]);
                        if(!d.IsFinite()||d.LengthSquared()<1e-19f||d.Dot(nn[a]+nn[b]+nn[c])<=0)bad++;
                    }
                    if(bad!=0)throw new InvalidDataException($"orientation {id} {bad}");
                    using var surface=new Godot.Collections.Array();
                    surface.Resize((int)Mesh.ArrayType.Max);
                    surface[(int)Mesh.ArrayType.Vertex]=vv.ToArray();
                    surface[(int)Mesh.ArrayType.Normal]=nn.ToArray();
                    surface[(int)Mesh.ArrayType.Color]=cc.ToArray();
                    surface[(int)Mesh.ArrayType.Index]=ii.ToArray();
                    var result=new ArrayMesh();result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,surface);
                    _rig.Library.Add(id,result);triangles+=ii.Count/3;
                }
                foreach(var child in node.GetChildren())Visit(child);
            }
            Visit(root);
        }finally{root.Free();}
        if(_rig.Library.Count!=23)throw new InvalidDataException("missing shapes");
        GD.Print($"ARC_GLB parts={_rig.Library.Count} triangles={triangles} invalid=0");
    }
    internal int Shot=-1;
    internal float Track=0;
    internal void Reframe()
    {
        if(Shot<0)return;
        // A lens attached to a ring uses the same simulation pose in both renders.
        void SetLens(Vector3 target,Vector3 v,float lens)
        {
            var eye=target+v;
            Camera.Fov=lens;
            Camera.Transform=new(Basis.LookingAt(-v.Normalized(),Vector3.Up),eye);
            Camera.Near=.062f;
            _sky.Position=eye;
            _sun.DirectionalShadowMaxDistance=129;
        }
        float x=Track;
        void Around(int i,int j,Vector3 point,Vector3 from,float lens)
        {
            var pose=_rig.Bodies[new(Part.Module,i)].Pose*Turn(j*Mathf.Tau/Sectors(i))*At(0,0,RingRadius(i));
            SetLens(pose*point,pose.Basis*from,lens);
        }
        switch(Shot)
        {
            case 0:SetLens(new(0,-9.6f,0),new Vector3(45+21*x,56+2*x,86-11*x),33);break;
            case 1:Around(0,2,new(0,.15f,3.8f),new(-7.8f+x*4,8.8f,11.1f),31);break;
            case 2:Around(2,3,new(0,.15f,4.35f),new(-7+x*4,7.2f,13.3f),32);break;
            case 3:Around(2,7,new(0,.2f,2.8f),new(7.2f+x*2,6.5f,7.4f),32);break;
            case 4:Around(1,5,new(0,.4f,.73f),new(2.7f,3.1f,7.2f),28);break;
            case 5:SetLens(new(0,-8,0),new(-42+22*x,38,85+7*x),34.0f);break;
            case 6:SetLens(new(0,-.05f,1),new(8,8,10),35);break;
            case 7:SetLens(new(0,-7.5f,0),new(25,84,41),42);break;
        }
    }
    internal Rig Assembly=>_rig;
}
public partial class Main
{
    private async Task CompareHaven(string folder,string art,string mode)
    {
        var kit=_havenKit!;var rig=kit.Assembly;
        kit.ReadBlender(art);
        if(mode=="Film"||mode=="Speed"){await TimeHaven(folder,mode);return;}
        int serial=0;
        foreach(var (day,shot,gray) in new (double,int,bool)[]{
            (390.6,0,false),(438.4,0,false),(438.4,1,false),(438.4,2,false),
            (438.4,3,false),(438.4,4,false),(438.4,5,false),(438.4,6,false),
            (438.4,7,false),(438.4,0,true),(438.4,1,true),(438.4,3,true)})
        {
            HavenDay(day);kit.Shot=shot;kit.Diagnostics(gray?3:0);
            string key=(++serial).ToString("00");
            var digest=_world.Digest();
            Transform3D lens=default;
            Vector3 light=default;
            string poses="";
            for(int side=0;side<=1;side++)
            {
                rig.Enhanced=side==1;
                await DockFrame();await DockFrame();
                string signature=string.Join("|",rig.Items.Select(p=>$"{p.Tag} {p.Form} {p.Powered} {p.Pose}"));
                if(side==0){lens=kit.Camera.Transform;light=rig.Sun;poses=signature;}
                Check(_world.Digest()==digest&&kit.Camera.Transform.IsEqualApprox(lens)&&light.IsEqualApprox(rig.Sun)&&signature==poses,"comparison changed state");
                var id=key+(side==0?"A":"B");
                if(shot is >=1 and <=4 && !gray){
                    int wheel=shot switch{1=>0,4=>1,_=>2};
                    var pixel=kit.HitPixel(HP.Module,wheel);
                    Check(pixel.X>=0&&kit.Pick(pixel)==HP.Module&&kit.LastIndex==wheel,"select "+id);
                    GD.Print($"ARC_PICK id={id} wheel={wheel} pixel={pixel} exact=True");
                }
                var focus=kit.Pick((Vector2)_havenViewport!.Size*.5f);
                GD.Print($"ARC_SHOT {id} day={day} shot={shot} camera={lens.Origin} sun={rig.Sun} pick={focus}/{kit.LastIndex} same=True "+kit.Check());
                using var view=_havenViewport.GetTexture().GetImage();
                Check(view.SavePng(Path.Combine(folder,id+".png"))==Error.Ok,"save shot");
                if(serial==12&&side==1){
                    kit.Diagnostics(0);kit.Shot=4;await DockFrame();
                    int Powered()=>rig.Items.Count(p=>(p.Form is HF.Greenhouse or HF.Sector or HF.Gallery)&&p.Powered);
                    int lit=Powered();
                    Check(lit>0&&_world.CanSetHaven(HavenControl.Power,0),"power before");
                    _world.SetHaven(HavenControl.Power,0);await DockFrame();await DockFrame();
                    Check(Powered()==0,"power down");
                    using var unlit=_havenViewport.GetTexture().GetImage();
                    Check(unlit.SavePng(Path.Combine(folder,"offline.png"))==Error.Ok,"power-off capture");
                    _world.SetHaven(HavenControl.Power,1);await DockFrame();
                    Check(CityLife.Power&&Powered()==0&&CityLife.Modules.All(m=>!m.Active),"sealed until recommissioned");
                    int repairs=CityLife.Repairs, days=0;
                    while(days<750&&!CityLife.Modules.All(m=>m.Active)){
                        days++;
                        HavenDay(day+days);
                        if(days%30==0){
                            await DockFrame();
                            GD.Print($"ARC_REPAIR d={days} powered={Powered()} stages={string.Join("/",CityLife.Modules.Select(m=>m.Stage))}");
                        }
                    }
                    await DockFrame();
                    var b=rig.Items.Select(p=>p.Powered).ToArray();
                    rig.Enhanced=false;await DockFrame();
                    Check(b.SequenceEqual(rig.Items.Select(p=>p.Powered))&&Powered()>0&&CityLife.Repairs>=repairs+3&&CityLife.Modules.All(m=>m.Active),"power after repair");
                    GD.Print($"ARC_POWER online={lit} offline=0 restored={Powered()} days={days} repairs={CityLife.Repairs-repairs} match=True");
                }
            }
        }
    }
    private async Task TimeHaven(string folder,string mode)
    {
        var kit=_havenKit!;var rig=kit.Assembly;
        if(mode=="Film")
        {
            // Each live history is advanced once per output tick. Both draw paths
            // then consume that identical state, including the real moving wheels.
            for(int frame=0;frame<384;frame++)
            {
                int segment=frame/96;float u=(frame%96)/95f;
                kit.Shot=segment switch{0=>0,1=>1,2=>2,_=>5};
                kit.Track=segment==1?u-.5f:u;
                double day=segment switch{0=>433.6+4.3*u,1=>437.9+1.0*u,2=>438.9+1.1*u,_=>440+4.4*u};
                HavenDay(day);
                rig.Enhanced=false;await DockFrame();
                var pose=kit.Camera.Transform;
                long t=_world.Seconds;
                var first=rig.Items.First(p=>p.Form==HF.Frame);
                Save("A",frame);
                rig.Enhanced=true;await DockFrame();
                var second=rig.Items.First(p=>p.Form==HF.Frame);
                Check(first.Mesh!=second.Mesh&&t==_world.Seconds&&first.Pose.IsEqualApprox(second.Pose)&&pose.IsEqualApprox(kit.Camera.Transform),"cut "+frame);
                Save("B",frame);
                if(frame%48==0||frame%96==95)GD.Print($"ARC_FILM frame={frame} t={t} shot={kit.Shot} eye={pose.Origin}");
            }
            GD.Print("ARC_FILM_OK frames=384 pairs=384 seconds=16 fps=24");
            return;
        }
        void Save(string letter,int index)
        {
            using var image=_havenViewport!.GetTexture().GetImage();
            Check(image.SaveJpg(Path.Combine(folder,letter+index.ToString("000")+".jpg"),.987f)==Error.Ok,"save film");
        }
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        string expected="";
        var initial=Timeline.Copy(_world);
        foreach(bool improved in new[]{false,true})
        {
            if(improved){
                _havenTracks=HavenHistories();SwitchHaven(0,true);
                HavenDay(390.6);HavenCamera(HP.City);_hideHud=true;
            }
            kit=_havenKit!;rig=kit.Assembly;
            Check(initial.Digest()==_world.Digest()&&rig.Library.Count==23,"measurement start");
            kit.Shot=0;kit.Track=0;rig.Enhanced=improved;
            HavenDay(433.6);
            for(int j=0;j<85;j++)await DockFrame();
            var list=new List<double>(8000);var start=Time.GetTicksUsec();var last=start;
            while(last-start<30000000)
            {
                double t=(last-start)/30000000d;
                kit.Track=(float)t;HavenDay(433.6+10.8*t);await DockFrame();
                var now=Time.GetTicksUsec();list.Add((now-last)/1000d);last=now;
            }
            string side=improved?"B":"A";
            HavenDay(444.4);await DockFrame();
            if(!improved)expected=_world.Digest();
            Check(expected==_world.Digest(),"end history");
            File.WriteAllLines(Path.Combine(folder,side+".csv"),new[]{"ms"}.Concat(list.Select(t=>t.ToString("F3",System.Globalization.CultureInfo.InvariantCulture))));
            list.Sort();
            GD.Print($"ARC_FPS mode={side} t={_world.Seconds} digest={expected} ms={list.Sum():F3} frames={list.Count} fps={1000/list.Average():F2} p95={list[(int)(list.Count*.95)]:F3} p99={list[(int)(list.Count*.99)]:F3} max={list[^1]:F3} slow={list.Count(n=>n>33)} "+kit.Check());
        }
    }
    private async Task HavenReview(string folder)
    {
        string mode=Env.GetEnvironmentVariable("COSMOS_REVIEW_MODE")!;
        string art=Env.GetEnvironmentVariable("COSMOS_REVIEW_ART")!;
        var size=GetWindow().Size;
        _archivePath=Path.Combine(_archivePath,"study",Guid.NewGuid().ToString("N"));_store=null;
        _havenTracks=HavenHistories();_pointer=new(-1,-1);SwitchHaven(0,true);
        HavenDay(390.6);HavenCamera(HP.City);_hideHud=true;
        await DockFrame();await DockFrame();
        var kit=_havenKit!;var rig=kit.Assembly;
        if(mode=="Layout"){
            rig.Recording=true;
            rig.ModelIds.Clear();
            kit.Sync(_world,HV.Close,HP.City);
            kit.SaveAssembly(Path.Combine(folder,"assembly.json"));
            rig.Recording=false;
        }
        else await CompareHaven(folder,art,mode);
        GD.Print($"ARC_OK {mode} {size.X}x{size.Y}");
    }
}
