using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

public partial class Main
{
    // The engineering gallery has no World reference. It is only offered before
    // starting an opening scenario, never during an autosave or a pending choice.
    private HelioGallery? _helio;
    private void OpenHelio()
    {
        if(_helio!=null||!PathOpening||!InVista||_transit>0||_stage==null||
           _preparingWeather!=null||_preparingSurvey!=null||_buildingStation!=null||
           _icePreparing!=null||_forgePreparing!=null||_havenPreparing!=null||_lakePreparing!=null||_emberPreparing!=null)return;
        _draggingWorld=false;
        _pressedVista="";
        _stage.Hide();
        var viewer=new HelioGallery{Name="DysonModels",Closed=CloseHelio};
        _helio=viewer;
        AddChild(viewer);
        viewer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
    private void CloseHelio()
    {
        if(_helio==null)return;
        var viewer=_helio;
        _helio=null;
        viewer.Hide();
        viewer.QueueFree();
        _stage!.Show();
        _pointer=new(-1,-1);
        SyncVista();
        RefreshScene();
    }
    private async Task CheckOrbitFrame(SubViewport view,string file)
    {
        for(int i=0;i<2;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var frame=view.GetTexture().GetImage();
        int w=frame.GetWidth(),h=frame.GetHeight(),samples=0,visible=0;
        // All three orbit cameras are aimed at the planet. Sample the final colour
        // buffer, not the scene graph: a foreground star sphere hid all geometry.
        for(int i=-28;i<=28;i++)
        for(int j=-28;j<=28;j++)
        {
            if(i*i+j*j>784)continue;
            var c=frame.GetPixel(w/2+i*h/320,h/2+j*h/320);
            samples++;
            if(Math.Max(c.R,Math.Max(c.G,c.B))>.11f)visible++;
        }
        Check(frame.SavePng(file)==Error.Ok,"orbit proof");
        GD.Print($"SPACE_ORBIT {Path.GetFileName(file)} visible={visible} total={samples}");
        Check(visible>samples/10,"star sphere occluding planet "+file);
    }
    private async Task SpaceReview(string folder,bool speed)
    {
        var size=GetWindow().Size;
        string digest=_world.Digest();
        async Task Present(int frames)
        {
            for(int i=0;i<frames;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        await DockFrame();await DockFrame();
        if(!speed)await Capture(Path.Combine(folder,"00-入口.png"));
        await DockHit("helio");
        var gallery=_helio??throw new InvalidDataException("Gallery not opened");
        Check(!(_stage!.Visible)&&gallery.Size==Size,"gallery bounds");
        if(!speed)
        {
            foreach(int s in new[]{0,1,2,3,4,5})
            {
                gallery.Select(s,1);await Present(6);
                Check(gallery.Stage==s&&gallery.Instances>0&&gallery.Batches>0,"assembly "+s);
                GD.Print($"SPACE_SHOT {s} "+gallery.Stats);
                await Capture(Path.Combine(folder,$"0{s+1}-构型{s}.png"));
            }
            foreach(bool front in new[]{true,false})
            {
                gallery.Inspect(front);await Present(5);
                GD.Print($"SPACE_INSPECT inner={front} "+gallery.Stats);
                await Capture(Path.Combine(folder,front?"07-受光面.png":"08-背架.png"));
            }
            gallery.Select(4,.55f);await Present(4);
            GD.Print("SPACE_FAR "+gallery.Stats);
            gallery.Select(4,1.6f);await Present(4);
            GD.Print("SPACE_MID "+gallery.Stats);
            gallery.Inspect(true);await Present(4);
            GD.Print("SPACE_NEAR "+gallery.Stats);
            await Capture(Path.Combine(folder,"09-集光板.png"));
        }
        else
        {
            foreach(int stage in new[]{4,5})
            {
                gallery.Select(stage,1);
                await Present(75);
                var trace=new List<double>(7600);
                ulong start=Time.GetTicksUsec(),last=start;
                while(last-start<30_000_000)
                {
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    ulong now=Time.GetTicksUsec();
                    trace.Add((now-last)*.001);last=now;
                }
                File.WriteAllLines(Path.Combine(folder,$"helio{stage}.csv"),trace.Select(v=>v.ToString("F3")));
                trace.Sort();
                GD.Print($"SPACE_PERF stage={stage} frames={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(n=>n>33)} "+gallery.Stats);
            }
        }
        gallery.Closed!.Invoke();await Present(3);await DockFrame();
        Check(_helio==null&&_stage.Visible&&_world.Digest()==digest&&PathOpening,"return from gallery");
        if(!speed)
        {
            await DockHit("helio");await Present(2);CloseHelio();await Present(3);await DockFrame();
            Check(_world.Digest()==digest&&PathOpening,"gallery reopen");
            _archivePath=Path.Combine(_archivePath,"art",Guid.NewGuid().ToString("N"));_store=null;
            await DockHit("hv:start");
            while(_havenPreparing is {IsCompleted:false})await DockFrame();
            ReadyHaven();await DockFrame();
            HavenDay(438.4);
            var k=_havenKit!;
            string city=_world.Digest();
            int first=0;
            _hideHud=true;
            foreach(var (title,view,zoom) in new[]{
                ("10-旋转城",HavenKit.View.Close,1f),("11-环带",HavenKit.View.Close,.56f),
                ("12-远眺",HavenKit.View.Wide,1f),("13-轨道",HavenKit.View.Orbit,3.2f),
                ("14-返回",HavenKit.View.Close,1f)})
            {
                HavenCamera(HavenKit.Part.City,0,view);_havenZoom=zoom;
                await DockFrame();await DockFrame();
                int count=k.ArtTriangles();
                if(title.StartsWith("10-"))first=count;
                if(title.StartsWith("13-"))
                {
                    Check(count*4<first,"distant city mesh budget");
                    await CheckOrbitFrame(_havenViewport!,Path.Combine(folder,"orbit-haven.png"));
                }
                if(title.StartsWith("14-"))Check(count==first,"return from orbit");
                GD.Print("SPACE_CITY "+title+" modelTriangles="+count+" "+k.ArtProfile()+" "+k.Check());
                await Capture(Path.Combine(folder,title+".png"));
            }
            if(SpaceFinish.Comparing)
            {
                foreach(var (label,ring,sector) in new[]{("15-住区",0,2),("16-栈桥",2,7),("17-舱壁",1,5)})
                {
                    k.InspectSurface(ring,sector);
                    await Capture(Path.Combine(folder,label+".png"));
                }
            }
            Check(city==_world.Digest(),"LOD changed simulation");
            SpaceArt.Verify();
        }
        GD.Print($"SPACE_OK {size} gallery=closed world={digest} speed={speed}");
    }
}
internal sealed partial class HavenKit
{
    internal int ArtTriangles()=>_rig.Items.Where(i=>i.Mesh.ResourceName.StartsWith("C",StringComparison.Ordinal))
        .Sum(i=>i.Mesh.SurfaceGetArrayIndexLen(0)/3);
    internal string ArtProfile()
    {
        int[] tiers=new int[3];
        foreach(var piece in _rig.Items)
        {
            string id=piece.Mesh.ResourceName;
            if(id.StartsWith("C",StringComparison.Ordinal)&&id.Length>3&&id[^2]=='L')tiers[id[^1]-'0']++;
        }
        if(tiers.Sum()<90)throw new InvalidDataException("missing city geometry");
        return $"far={tiers[0]} medium={tiers[1]} near={tiers[2]}";
    }
}
