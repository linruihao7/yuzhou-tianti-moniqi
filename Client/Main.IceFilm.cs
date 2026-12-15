using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

public partial class Main
{
    private async Task IceFilm(string folder)
    {
        string frames=Path.Combine(folder,"film");Directory.CreateDirectory(frames);
        _iceTracks=IceHistories();SwitchIce(0,true);
        _pointer=new(-10,-10);
        for(int frame=0;frame<1440;frame++)
        {
            double t=frame/24d;
            if(frame==0)IceAction("atlas");
            if(frame==48)IceAction("reader1");
            if(frame==96)IceAction("follow");
            if(frame==10*24)SelectIce(IceKit.Part.Mother);
            if(frame==12*24)SelectIce(IceKit.Part.Probe);
            if(frame==15*24)IceAction("orbit");
            if(frame==18*24)IceAction("follow");
            if(frame==43*24)IceAction("atlas");
            if(frame==43*24)IceAction("reader1");
            if(frame==46*24){SwitchIce(1);IceAction("atlas");IceAction("reader1");}
            if(frame==49*24){SwitchIce(0);IceAction("follow");}
            if(frame==56*24)IceAction("mission");
            if(frame==58*24)HomeIceReport();
            _hideHud=t>=4&&t<43||t>=49&&t<56;
            if(t>=4&&t<43 || t>=49&&t<58)
            {
                double day=t switch
                {
                    <6=>3+(t-4),<10=>5+(t-6)*18.75,<12=>80+(t-10)*.535,
                    <15=>81.07+(t-12)*.975,<18=>84+(t-15)*7/3,
                    <24=>91+(t-18)*.5,<28=>94+(t-24)*.50,
                    <35=>96+(t-28)*5/7,<39=>101+(t-35)*.5,<43=>103+(t-39)*.75,
                    <51=>106+(t-49)*1.5,<54=>109+(t-51),
                    <56=>112+(t-54)*41.5,<57=>195+(t-56)*2,_=>198
                };
                IceDay(day);
                if(_iceAuto)FollowIce();
                _iceTurn=new Vector2((float)Math.Sin(t*.59)*.63f,(float)Math.Cos(t*.34)*.12f);
            }
            await DockFrame();
            using var picture=GetViewport().GetTexture().GetImage();
            Check(picture.SaveJpg(Path.Combine(frames,$"flight-{frame:0000}.jpg"),.97f)==Error.Ok,"ice film");
        }
        GD.Print("ICE_FILM_OK frames=1440");
    }
    private async Task IcePerformance(string folder)
    {
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        IceDay(95);
        for(int i=0;i<90;i++)await DockFrame();
        var compare=Timeline.Copy(_world);
        var trace=new List<double>();
        long start=_world.Seconds;
        ulong clock=Time.GetTicksUsec(),last=clock;
        while(last-clock<30_000_000)
        {
            double time=(last-clock)*1e-6;
            _world.RunTo(start+(long)(time*DockDay*.43333));
            _iceTurn=new(-.9f+(float)time*.065f,.09f);
            await DockFrame();
            ulong now=Time.GetTicksUsec();
            trace.Add((now-last)*.001);last=now;
        }
        compare.RunTo(_world.Seconds);
        Check(Mission.Sampled>0 && compare.Digest()==_world.Digest(),"30s independent replay");
        File.WriteAllLines(Path.Combine(folder,"巡视.csv"),new[]{"ms"}.Concat(trace.Select(d=>d.ToString("F3",System.Globalization.CultureInfo.InvariantCulture))));
        trace.Sort();
        await Capture(Path.Combine(folder,"巡视车.png"));
        GD.Print($"ICE_FPS samples={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(x=>x>33)} replay=True");
        GD.Print($"ICE_OK version={World.BuildVersion} pixels={GetWindow().Size} speed=True");
    }
}
