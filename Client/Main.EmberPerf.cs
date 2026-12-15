using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private async Task EmberMeasure(string folder,string name,double seconds,bool stress)
    {
        var p=Beacon;
        var kit=_emberKit!;
        _emberPage=EmberPage.Overview;
        EmberLook(name switch{"镜阵内部"=>EV.Orbit,"轨道港"=>EV.Close,_=>EV.System},
            name switch{"镜阵内部"=>EP.Collector,"轨道港"=>EP.Dock,_=>EP.Star},0,false);
        var view=_emberLens;
        var start=_world.Seconds;
        var twin=stress?null:Timeline.Copy(_world);
        string before=_world.Digest();
        for(int i=0;i<90;i++)await DockFrame();
        var times=new List<double>((int)(seconds*260));
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var memory=new List<string>{"elapsed_ms,working_bytes,peak_bytes,simulation,assets,online"};
        int mark=0;
        ulong clock=Time.GetTicksUsec(),last=clock;
        while(last-clock<seconds*1_000_000)
        {
            double t=(last-clock)*.000001;
            if(!stress)_world.RunTo(start+(long)(t*World.DaySeconds));
            float yaw=(float)(t*.13),tilt=Mathf.Sin((float)t*.23f)*.34f;
            _emberLens=view with{Spin=new(yaw,tilt),Range=.92f+.12f*Mathf.Cos((float)t*.2f)};
            await DockFrame();
            if(t>=mark)
            {
                mark+=2;process.Refresh();
                memory.Add($"{(last-clock)/1000},{process.WorkingSet64},{process.PeakWorkingSet64},{_world.Seconds},{p.Collectors.Count},{p.Online}");
            }
            ulong now=Time.GetTicksUsec();times.Add((now-last)*.001);last=now;
        }
        ulong pause=0;
        if(stress)Check(before==_world.Digest(),"stress rendering changed world");
        else
        {
            Click(Spot("pause"));await DockFrame();Check(!_world.Paused,"play");
            ulong click=Time.GetTicksUsec();Click(Spot("pause"));await DockFrame();pause=Time.GetTicksUsec()-click;
            twin!.RunTo(_world.Seconds);
            Check(_world.Paused&&twin.Digest()==_world.Digest(),"orbit playback");
        }
        Check(GetWindow().Size==new Vector2I(3840,2160)&&_emberPort!.Size==GetWindow().Size,"native orbit buffer");
        await Capture(Path.Combine(folder,name+".png"));
        File.WriteAllLines(Path.Combine(folder,name+".csv"),new[]{"ms"}.Concat(times.Select(n=>n.ToString("F3",CultureInfo.InvariantCulture))));
        File.WriteAllLines(Path.Combine(folder,name+"-内存.csv"),memory);
        times.Sort();process.Refresh();
        GD.Print($"EMBER_FPS scene={name} samples={times.Count} fps={1000/times.Average():F2} p95={times[(int)(times.Count*.95)]:F3} p99={times[(int)(times.Count*.99)]:F3} max={times[^1]:F3} slow={times.Count(v=>v>33)} pauseUs={pause} replay=True peakMiB={process.PeakWorkingSet64/1048576d:F1} "+kit.Check());
    }

    private async Task EmberPerformance(string folder,string[] args)
    {
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        int longAt=Array.IndexOf(args,"--ember-long");
        bool stress=args.Contains("--ember-stress");
        if(stress)
        {
            var assets=new List<string>{"轨位数,索引,编号,批次,轨道族,失效,退役,在线,实际可见几何"};
            foreach(int count in new[]{1,100,1000,10000})
            {
                var w=World.EmberStress(count);
                SetChapterWorld(w,new("万台受控实验",2,w.Settings),null,null);
                _body=2;_surface=false;SyncVista();OpenEmber();
                var p=Beacon;var k=_emberKit!;
                var ledger=(p.Installed,p.Waste,p.Output,p.Stock,p.Power.LastOrDefault()?.Sent,p.Online,p.History.Count,p.Lots.Count);
                var digest=w.Digest();Check(p.Collectors.Count==count&&p.Stress,"stress count");
                foreach(var c in p.Collectors)
                {
                    bool present=k.Has(EP.Collector,c.Index);
                    Check(present==(c.Retired==0&&c.Scrapped==0&&c.Built!=0),"stress gap "+c.Index);
                    assets.Add($"{count},{c.Index},{c.Id},{c.Batch},{c.Plane},{c.Failed},{c.Retired},{c.Online},{present}");
                }
                foreach(int index in count==1?new[]{0}:new[]{0,7,count/2})
                {
                    var c=p.Collectors[index];
                    if(!k.Has(EP.Collector,index))continue;
                    var pivot=k.Anchor(EP.Collector,index);
                    EmberLook(EV.Close,EP.Collector,index,false);await DockFrame();await DockFrame();
                    var pixel=k.HitPixel(EP.Collector,index);
                    Check(k.Anchor(EP.Collector,index).DistanceTo(pivot)<.01f,"stress anchor");
                    if(index==0||pixel.X>=0)
                        Check(pixel.X>=0&&k.Pick(pixel)==EP.Collector&&k.LastIndex==index,"stress pick "+count+"/"+index+" "+pixel);
                    if(index==7||index==0&&count==1)await Capture(Path.Combine(folder,$"抽检-{count}-{index}.png"));
                    EmberLook(EV.System,EP.Star,0,false);await DockFrame();
                    Check(p.Collectors[index].Id==c.Id&&k.Anchor(EP.Collector,index).DistanceTo(pivot)<.01f,"archive address");
                }
                await EmberMeasure(folder,"压力"+count,10,true);
                Check(ledger==(p.Installed,p.Waste,p.Output,p.Stock,p.Power.LastOrDefault()?.Sent,p.Online,p.History.Count,p.Lots.Count)&&w.Digest()==digest,"aggregate");
                GD.Print($"EMBER_SWARM count={count} power={p.Output} mass={p.Installed} waste={p.Waste} tasks={p.History.Count} identity=True digest={digest}");
            }
            File.WriteAllLines(Path.Combine(folder,"单元核对.csv"),assets);
        }
        else
        {
            var w=World.EmberStory();w.SetEmber(EmberControl.Policy,1);
            SetChapterWorld(w,new("恒星轨道",2,w.Settings),null,null);
            _body=2;_surface=false;SyncVista();OpenEmber();
            w.RunTo(Beacon.Start+24*World.YearSeconds);
            Check(Beacon.Online>=Beacon.Slots&&Beacon.Dock.Online,"orbital population "+Beacon.Online);
            string[] labels=["戴森群","镜阵内部","轨道港"];
            if(longAt>=0)Check(longAt+1<args.Length&&labels.Contains(args[longAt+1]),"unknown long view");
            for(int i=0;i<labels.Length;i++)
            {
                string label=labels[i];
                if(longAt>=0&&args[longAt+1]!=label)continue;
                w.RunTo(Beacon.Start+24*World.YearSeconds+i*31*World.DaySeconds);
                await EmberMeasure(folder,label,longAt>=0?600:30,false);
            }
        }
        GD.Print($"EMBER_OK version={World.BuildVersion} pixels={GetWindow().Size} speed=True stress={stress}");
    }
}
