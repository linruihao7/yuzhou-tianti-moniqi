using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

public partial class Main
{
    private async Task StationMovie(string folder)
    {
        string dir=Path.Combine(folder,"film");Directory.CreateDirectory(dir);
        _harbourBranches=PrepareStationHistory();
        _stationHome=Park();
        SwapHarbour(3,true);
        for(int i=0;i<1152;i++)
        {
            double t=i/24d;
            if(i==120)SwapHarbour(1);
            if(i==192)VisitBuilder(false);
            if(i==264)EnterStation(6);
            if(i==348)SelectHardware(StationKit.ShipId(PartFlight!.Id));
            if(i==840)
            {
                _harbourBranches=PrepareStationHistory();
                SwapHarbour(0,true);ToDay(55);
            }
            if(i==912)SwapHarbour(1);
            if(i==984)SwapHarbour(2);
            _hideHud=t<5||t>=11;
            if(t<5)ToDay(4+t*1.85);
            else if(t<8){_telescope=new(.55f+(float)(t-5)*.145f,-.43f);}
            else if(t>=11&&t<35)
            {
                double day=t<15?59+(t-11):t<23?63+(t-15)*.25:65+(t-23)*.415;
                ToDay(day);
                _telescope=t<15?new(.48f+(float)(t-11)*.13f,-.81f):t<23?
                    new(.86f+(float)(t-15)*.055f,-.49f):new(1.87f+(float)(t-23)*.06f,-.65f);
                _magnify=t>=23?1.24f:1.03f;
            }
            else if(t>=35)
            {
                if(t>=41)ToDay(72+(t-41)*41);
                _telescope=new(.48f+(float)(t%3)*.04f,-.88f);
            }
            await DockFrame();
            using var shot=GetViewport().GetTexture().GetImage();
            Check(shot.SaveJpg(Path.Combine(dir,$"flight-{i:0000}.jpg"),.97f)==Error.Ok,"movie write");
        }
        GD.Print("STATION_FILM_OK frames=1152");
    }
    private async Task StationPerformance(string folder)
    {
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        ToDay(62);
        for(int i=0;i<90;i++)await DockFrame();
        var compare=Timeline.Copy(_world);
        var trace=new List<double>();
        long start=_world.Seconds;
        ulong clock=Time.GetTicksUsec(),last=clock;
        while(last-clock<30_000_000)
        {
            double time=(last-clock)*1e-6;
            _world.RunTo(start+(long)(time*DockDay*.26666));
            _telescope=new(.33f+(float)time*.067f,-.395f);
            await DockFrame();
            ulong now=Time.GetTicksUsec();
            trace.Add((now-last)*.001);last=now;
        }
        compare.RunTo(_world.Seconds);
        Check(Port.OpenedAt>0 && compare.Digest()==_world.Digest(),"30s independent replay");
        File.WriteAllLines(Path.Combine(folder,"施工.csv"),new[]{"ms"}.Concat(trace.Select(d=>d.ToString("F3",System.Globalization.CultureInfo.InvariantCulture))));
        trace.Sort();
        await Capture(Path.Combine(folder,"综合站.png"));
        GD.Print($"STATION_FPS samples={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(x=>x>33)} replay=True");
        GD.Print($"STATION_OK version={World.BuildVersion} pixels={GetWindow().Size} speed=True");
    }
}
