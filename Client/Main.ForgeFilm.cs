using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;
using FP=ForgeKit.Part;
using FV=ForgeKit.View;

public partial class Main
{
    private async Task ForgeFilm(string folder)
    {
        string frames=Path.Combine(folder,"film");Directory.CreateDirectory(frames);
        _forgeTracks=ForgeHistories();_pointer=new(-1,-1);
        // (independent history, opening second, simulation days, camera, initial angle, final angle)
        (int Side,int At,double From,double To,FP Part,float A,float B)[] cuts=[
            (0,0,0,1,FP.Rock,-.3f,.3f),(0,3,7.86,8.27,FP.Mine,-.68f,.22f),
            (0,6,15.02,19.4,FP.Mine,.22f,.97f),(0,11,21,22.98,FP.Ferry,-.25f,.45f),
            (0,14,23,34.9,FP.Ferry,.45f,1.6f),(0,18,35,37.5,FP.Depot,-.65f,.06f),
            (0,21,37.5,39.95,FP.Ferry,.07f,-.42f),(0,24,40,44.97,FP.Refinery,-.58f,.64f),
            (0,29,45,49.99,FP.Yard,-.75f,.52f),(0,36,50,54.99,FP.Hull,-.2f,1.25f),
            (0,41,55,55.5,FP.Hull,1.25f,1.35f),(0,44,55.5,56,FP.Mine,-.68f,.22f),
            (1,46,97,97.1,FP.Yard,.18f,.8f),(3,49,19,23,FP.Lift,-.23f,.57f),
            (4,53,35,45,FP.Port,-.23f,.38f),(4,57,45,48,FP.Port,.38f,.58f)];
        int segment=-1;
        for(int frame=0;frame<1440;frame++)
        {
            double t=frame/24d;
            if(segment+1<cuts.Length&&cuts[segment+1].At<=t)
            {
                segment++;
                var shot=cuts[segment];
                if(segment==0||cuts[segment-1].Side!=shot.Side)SwitchForge(shot.Side,true);
                ForgeDay(shot.From);
                ForgeCamera(shot.Part);_forgePage=ForgePage.Watch;
                if(shot.At==41)TracePiece(1);
            }
            var s=cuts[segment];
            double d=(t-s.At)/((segment==cuts.Length-1?60:cuts[segment+1].At)-s.At);
            ForgeDay(s.From+(s.To-s.From)*d);
            _hideHud=t>=3&&t<41||t>=44&&t<46||t>=49&&t<57;
            _forgeTurn=new(Mathf.Lerp(s.A,s.B,(float)d),s.Part==FP.Mine?.35f:(float)Math.Cos(t*.38)*.11f);
            await DockFrame();
            using var picture=GetViewport().GetTexture().GetImage();
            Check(picture.SaveJpg(Path.Combine(frames,$"flight-{frame:0000}.jpg"),.97f)==Error.Ok,"forge film");
        }
        GD.Print("FORGE_FILM_OK frames=1440");
    }
    private async Task ForgePerformance(string folder)
    {
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        var k=_forgeKit!;
        var register=new List<string>{"模拟秒,船号,船籍,航次,批号,阶段,泊位,实载,屏幕X,屏幕Y,几何在场"};
        foreach(bool busy in new[]{false,true})
        {
            if(busy)SwitchForge(4,true);
            string scene=busy?"繁忙港":"造船厂";
            double from=busy?35.05:45,to=busy?50.95:55.1;
            ForgeDay(from);
            ForgeCamera(busy?FP.Port:FP.Yard);
            for(int i=0;i<70;i++)await DockFrame();
            var source=Timeline.Copy(_world);
            var trace=new List<double>(7800);
            ulong clock=Time.GetTicksUsec(),last=clock,stepCost=0,maximum=0;
            int marks=0,peak=0,full=0;
            while(last-clock<30_000_000)
            {
                double t=(last-clock)*.000001;
                var begin=Time.GetTicksUsec();
                ForgeDay(from+t*(to-from)/30);
                var cost=Time.GetTicksUsec()-begin;stepCost+=cost;maximum=Math.Max(maximum,cost);
                _forgeTurn=new(-.6f+(float)t*.041f,.13f);
                await DockFrame();
                if(busy&&t>=marks*.5)
                {
                    marks++;peak=Math.Max(peak,Works.Queue);
                    full=Math.Max(full,Works.Ships.Count(s=>s.Leg==ForgeLeg.Unload));
                    for(int i=0;i<Works.Ships.Count;i++)
                    {
                        var s=Works.Ships[i];var pixel=k.Screen(FP.Ship,i);
                        Check(k.Has(FP.Ship,i)&&pixel.IsFinite(),"missing ship "+s.Id);
                        register.Add($"{_world.Seconds},{s.Id},{s.Vessel.Code},{s.Trips},{s.Batch},{s.Leg},{s.Berth+1},{s.Cargo},{pixel.X:F2},{pixel.Y:F2},1");
                    }
                }
                ulong now=Time.GetTicksUsec();trace.Add((now-last)*.001);last=now;
            }
            source.RunTo(_world.Seconds);
            Check(source.Digest()==_world.Digest()&&(busy?peak==24&&full==8:Works.Build==6),"forge 30s "+scene);
            File.WriteAllLines(Path.Combine(folder,scene+".csv"),new[]{"ms"}.Concat(trace.Select(t=>t.ToString("F3",CultureInfo.InvariantCulture))));
            await Capture(Path.Combine(folder,scene+".png"));
            trace.Sort();
            GD.Print($"FORGE_FPS scene={scene} samples={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(t=>t>33)} peakQueue={peak} unloading={full} simTotalUs={stepCost} simPeakUs={maximum} replay=True");
        }
        File.WriteAllLines(Path.Combine(folder,"进港抽查.csv"),register,new System.Text.UTF8Encoding(true));
        GD.Print($"FORGE_OK version={World.BuildVersion} pixels={GetWindow().Size} speed=True");
    }
}
