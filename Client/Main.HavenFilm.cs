using Cosmos.Core;
using Godot;
using System.IO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HP=HavenKit.Part;
using HV=HavenKit.View;

public partial class Main
{
    private async Task HavenFilm(string folder)
    {
        string frames=Path.Combine(folder,"film");Directory.CreateDirectory(frames);
        _havenTracks=HavenHistories();_pointer=new(-1,-1);SwitchHaven(0,true);
        // Both alternate histories share all commands and simulation up to day 1095.
        _havenTracks![1].RunTo(CityLife.Start+1095*World.DaySeconds);
        _havenTracks[1].SetHaven(HavenControl.Parts,0);_havenForked=true;
        (int At,double From,double To,HP Part,int Index,float A,float B)[] cuts=[
            (0,0,1,HP.City,0,-.38f,.23f),(3,2,4.86,HP.Ship,0,-.57f,.85f),
            (7,5,7.87,HP.Ship,0,.7f,1.18f),(10,8,15.4,HP.Person,0,-.4f,.22f),
            (13,28,125,HP.City,0,-.64f,.45f),(18,126,140,HP.Window,0,.32f,-.04f),
            (21,144,248,HP.City,0,.6f,-.44f),(25,253,262,HP.Site,2,-.27f,.4f),
            (28,263,280,HP.Site,3,.29f,-.26f),(31,281,394,HP.City,0,-.31f,.45f),
            (36,394,401,HP.Person,-1,.13f,-.48f),(40,1095,1098,HP.City,0,-.72f,-.41f),
            (43,1381,1389,HP.City,0,-.42f,.1f),(46,1552,1568,HP.Window,0,.25f,-.41f),
            (49,1653,1692,HP.Ship,-1,-.27f,.65f),(52,8760,8777,HP.Person,-2,-.39f,.17f),
            (56,8780,8811,HP.City,0,.33f,-.52f)];
        int segment=-1;
        for(int frame=0;frame<1440;frame++)
        {
            double t=frame/24d;
            if(segment+1<cuts.Length&&cuts[segment+1].At<=t)
            {
                var c=cuts[++segment];
                if(c.At==40)SwitchHaven(1,true);
                if(c.At==52)SwitchHaven(0,true);
                HavenDay(c.From);_havenPage=HavenPage.Family;
                int index=c.Index;
                if(c.Part==HP.Person&&index<0)
                {
                    WatchHavenPerson(index==-1?CityLife.Child:CityLife.Grandchild);index=PersonIndex(Relative!);
                }
                if(c.Part==HP.Ship&&index<0)index=CityLife.Traffic.First(s=>s.Type==HavenTrip.Evacuate).Id-1;
                if(c.At==43)_havenPage=HavenPage.Council;
                HavenCamera(c.Part,index);
            }
            var s=cuts[segment];
            double d=(t-s.At)/((segment==cuts.Length-1?60:cuts[segment+1].At)-s.At);
            HavenDay(s.From+(s.To-s.From)*d);
            _hideHud=!(t<3||t>=36&&t<40||t>=43&&t<46||t>=52&&t<56);
            _havenTurn=new(Mathf.Lerp(s.A,s.B,(float)d),s.Part==HP.Site?.16f:(float)Math.Sin(t*.35)*.10f);
            await DockFrame();
            using var picture=GetViewport().GetTexture().GetImage();
            Check(picture.SaveJpg(Path.Combine(frames,$"flight-{frame:0000}.jpg"),.97f)==Error.Ok,"haven film");
        }
        GD.Print("HAVEN_FILM_OK frames=1440");
    }
    private async Task HavenPerformance(string folder)
    {
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        var k=_havenKit!;
        var roster=new List<string>{"场景,模拟秒,区段,类型,编号,卧舱,岗位或航次,投影X,投影Y"};
        foreach(bool dock in new[]{false,true})
        {
            string scene=dock?"接驳换班":"旋转城";
            double from=dock?480:360,to=dock?570:461;
            HavenDay(from);HavenCamera(dock?HP.Berth:HP.City);
            for(int i=0;i<70;i++)await DockFrame();
            var source=Timeline.Copy(_world);
            var trace=new List<double>(7800);
            ulong clock=Time.GetTicksUsec(),last=clock,stepCost=0,maximum=0;
            int marks=0,peak=0,workers=0;
            while(last-clock<30_000_000)
            {
                double t=(last-clock)*.000001;
                var begin=Time.GetTicksUsec();
                HavenDay(from+t*(to-from)/30);
                var cost=Time.GetTicksUsec()-begin;stepCost+=cost;maximum=Math.Max(maximum,cost);
                _havenTurn=new(-.5f+(float)t*.035f,.13f);
                await DockFrame();
                if(t>=marks*.5)
                {
                    marks++;peak=Math.Max(peak,CityLife.Active);workers=Math.Max(workers,CityLife.OnDuty);
                    for(int i=0;i<CityLife.People.Count;i++)
                    {
                        var p=CityLife.People[i];bool here=p.Location>0&&p.Alive;
                        Check(k.Has(HP.Person,i)==here,"resident check "+p.Id);
                        var pos=here?k.Screen(HP.Person,i):Vector2.Zero;
                        roster.Add($"{scene},{_world.Seconds},{p.Location},居民,{p.Id},{p.Module},{p.Job},{pos.X:F2},{pos.Y:F2}");
                    }
                    foreach(var ship in CityLife.Traffic.Where(s=>s.Loaded))
                    {
                        Check(k.Has(HP.Ship,ship.Id-1),"ship check");
                        var pos=k.Screen(HP.Ship,ship.Id-1);
                        roster.Add($"{scene},{_world.Seconds},{ship.To},接驳船,{ship.Vessel.Serial},{ship.Berth},{ship.Id},{pos.X:F2},{pos.Y:F2}");
                    }
                }
                ulong now=Time.GetTicksUsec();trace.Add((now-last)*.001);last=now;
            }
            source.RunTo(_world.Seconds);
            Check(source.Digest()==_world.Digest()&&CityLife.Level>=5&&workers>0,"haven 30s "+scene);
            File.WriteAllLines(Path.Combine(folder,scene+".csv"),new[]{"ms"}.Concat(trace.Select(t=>t.ToString("F3",System.Globalization.CultureInfo.InvariantCulture))));
            await Capture(Path.Combine(folder,scene+".png"));
            trace.Sort();
            GD.Print($"HAVEN_FPS scene={scene} samples={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(v=>v>33)} jobs={workers} flights={peak} simTotalUs={stepCost} simPeakUs={maximum} replay=True");
        }
        File.WriteAllLines(Path.Combine(folder,"在场抽查.csv"),roster);
        GD.Print($"HAVEN_OK version={World.BuildVersion} pixels={GetWindow().Size} speed=True");
    }
}
