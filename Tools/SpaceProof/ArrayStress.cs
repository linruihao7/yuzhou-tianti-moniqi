// Added to a private copy only. Exercise the same camera, batcher, models, shader,
// transforms, depth buffer and LOD code with a much larger fixed address set.
using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading.Tasks;

internal partial class HelioGallery
{
    private void PopulateTest(int count)
    {
        foreach(var orbit in _orbits){_assembly.RemoveChild(orbit.Node);orbit.Node.QueueFree();}
        _sectors.Clear();_orbits.Clear();
        Instances=_vacancies=0;
        _hud.Hide();
        _extent=65;
        var addresses=new HashSet<int>();
        int remaining=count;
        for(int b=0;b<10&&remaining>0;b++)
        {
            float r=65-3.2f*b;
            int around=(int)(Mathf.Tau*r/2.28f);
            var orbit=AddOrbit(new Basis(Vector3.Back,b*.42f)*new Basis(Vector3.Right,.33f+b*.08f),
                .037f*Mathf.Pow(65/r,1.5f));
            for(int start=0;start<around && remaining>0;start+=10)
            {
                var plates=new List<Transform3D>();
                for(int i=start;i<Math.Min(start+10,around) && remaining>0;i++)
                for(int j=0;j<9 && remaining>0;j++)
                {
                    // Stable skipped addresses imitate maintenance apertures.
                    int slot=b*10000+10*i+j;
                    if(slot%19 is 5 or 6){_vacancies++;continue;}
                    if(!addresses.Add(slot))throw new InvalidDataException("duplicate address");
                    int row=(j%2==0?1:-1)*((j+1)/2);
                    var local=new Basis(Vector3.Up,i*Mathf.Tau/around)*new Basis(Vector3.Right,row*1.42f/r);
                    plates.Add(new(local,local.Z*r));
                    remaining--;
                }
                Submit(orbit,"HCollector",plates,b==0&&start==0);
            }
        }
        if(remaining!=0||addresses.Count!=count||Instances!=count||!addresses.Contains(0)||addresses.Contains(5))
            throw new InvalidDataException("address audit failed");
        Select(4,1);
    }
    internal async Task ArrayStress(string dest)
    {
        using var process=Process.GetCurrentProcess();
        foreach(var (size,close) in new[]{(1,false),(100,false),(1000,false),(10000,false),(10000,true)})
        {
            PopulateTest(size);
            if(close)Inspect(true);
            string key=close?"10000-near":size.ToString();
            for(int i=0;i<80;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if(_view.Size!=new Vector2I(3840,2160))throw new InvalidDataException("native");
            if(close && (Lod!=2 || Instances!=size))throw new InvalidDataException("near surface not active");
            var samples=new List<double>(7400);
            ulong t=Time.GetTicksUsec(),last=t;
            while(last-t<30_000_000)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();samples.Add((now-last)*.001);last=now;
            }
            process.Refresh();
            File.WriteAllLines(Path.Combine(dest,$"stress-{key}.csv"),samples.Select(s=>s.ToString("F3")));
            samples.Sort();
            GD.Print($"ARRAY_SAMPLE size={size} close={close} frames={samples.Count} fps={1000/samples.Average():F2} p95={samples[(int)(samples.Count*.95)]:F3} p99={samples[(int)(samples.Count*.99)]:F3} max={samples[^1]:F3} slow={samples.Count(s=>s>33)} processPeakMB={process.PeakWorkingSet64/1048576} "+Stats);
            using var image=_view.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(dest,$"stress-{key}.png"))!=Error.Ok)throw new IOException("evidence");
        }
    }
}
public partial class Main
{
    private async Task SpaceArrayBench(string dest)
    {
        var digest=_world.Digest();
        await DockHit("helio");
        await _helio!.ArrayStress(dest);
        CloseHelio();await DockFrame();
        Check(digest==_world.Digest(),"stress affected world");
        GD.Print("ARRAY_STRESS_OK groups=5 addresses=1,100,1000,10000,10000-near");
    }
}
