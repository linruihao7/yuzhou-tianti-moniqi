using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using LP=LakeKit.Part;
using LV=LakeKit.View;

public partial class Main
{
    private async Task LakeFilm(string folder)
    {
        string frames=Path.Combine(folder,"film");Directory.CreateDirectory(frames);
        _lakePark=Park();_lakeTracks=LakeHistories();_pointer=new(-1,-1);
        Array.Clear(_lakeChanged);Array.Clear(_lakeSlots);SwitchLake(1,true);
        // Start time, simulation days, view, selected object, panel and orbit.
        (int Sec,double From,double To,LV Eye,LP Focus,int Page,float Left,float Right)[] cuts=[
            (0,0,0,LV.Shore,LP.Lake,0,-.12f,.05f),
            (3,81,82,LV.Close,LP.Mirror,-1,-.6f,.44f),
            (6,155,156,LV.Close,LP.Mirror,1,.28f,-.3f),
            (9,336,353,LV.Orbit,LP.Belt,-1,.06f,.35f),
            (12,416,418,LV.Close,LP.Coil,-1,-.35f,.32f),
            (14,728,731,LV.Descent,LP.Lake,0,-.23f,.08f),
            (17,1459,1461,LV.Shore,LP.Lake,3,-.1f,.14f),
            (20,1473,1476,LV.Close,LP.OldPort,2,-.12f,.14f),
            (23,1552,1553,LV.Close,LP.NewPort,3,.22f,-.24f),
            (26,3649,3650,LV.Orbit,LP.Lake,-1,-.4f,.18f),
            (29,3650,3650,LV.Shore,LP.Lake,-1,-.3f,.21f),
            (32,3650,3650,LV.Shore,LP.Lake,0,0,0),
            (34,3650,3650,LV.Shore,LP.Lake,0,0,0),
            (36,3650,5475,LV.Shore,LP.Lake,0,0,0),
            (38,5475,5475,LV.Shore,LP.Lake,0,0,0)];
        for(int frame=0;frame<960;frame++)
        {
            if(frame==32*24)SwitchLake(0);
            if(frame==34*24)SwitchLake(2);
            if(frame==38*24)SwitchLake(1);
            int index=Array.FindLastIndex(cuts,c=>frame>=c.Sec*24);
            var c=cuts[index];int end=index==cuts.Length-1?40:cuts[index+1].Sec;
            float t=(frame-c.Sec*24)/(float)((end-c.Sec)*24-1);
            float u=t*t*(3-2*t);
            LakeDay(c.From+u*(c.To-c.From));
            _hideHud=c.Page<0;_lakePage=(LakePage)Math.Max(0,c.Page);
            LakeCamera(c.Eye,c.Focus,c.Focus==LP.Belt?1:0);
            _lakeTurn.X=Mathf.Lerp(c.Left,c.Right,u);
            if(frame==c.Sec*24)await DockFrame();
            await DockFrame();
            Check(_lakeKit!.Has(c.Focus,_lakeIndex),"film target "+frame);
            using var picture=GetViewport().GetTexture().GetImage();
            Check(picture.SaveJpg(Path.Combine(frames,$"lake-{frame:0000}.jpg"),.97f)==Error.Ok,"lake film");
        }
        GD.Print("LAKE_FILM_OK frames=960");
    }

    private async Task LakePerformance(string folder)
    {
        Engine.MaxFps=240;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        foreach(bool ground in new[]{false,true})
        {
            string label=ground?"新港湖岸":"行星镜";
            double from=ground?3650:416;
            LakeDay(from);LakeCamera(ground?LV.Shore:LV.Close,ground?LP.Lake:LP.Mirror);
            _lakePage=ground?LakePage.Basin:LakePage.Orbit;
            for(int i=0;i<90;i++)await DockFrame();
            var w=Timeline.Copy(_world);
            var trace=new List<double>(7800);
            ulong start=Time.GetTicksUsec(),last=start,pause=0;
            while(last-start<30_000_000)
            {
                double t=(last-start)*.000001;
                LakeDay(from+t*.5);
                _lakeTurn=new(-.48f+(float)t*.032f,.11f);
                await DockFrame();
                ulong now=Time.GetTicksUsec();trace.Add((now-last)*.001);last=now;
            }
            Click(Spot("pause"));await DockFrame();
            Check(!_world.Paused,"lake continue");
            var click=Time.GetTicksUsec();Click(Spot("pause"));await DockFrame();
            pause=Time.GetTicksUsec()-click;
            Check(_world.Paused,"lake pause");
            w.RunTo(_world.Seconds);
            Check(w.Digest()==_world.Digest()&&_lakeViewport!.Size==new Vector2I(3840,2160),"4K replay");
            File.WriteAllLines(Path.Combine(folder,label+".csv"),new[]{"ms"}.Concat(trace.Select(t=>t.ToString("F3",System.Globalization.CultureInfo.InvariantCulture))));
            await Capture(Path.Combine(folder,label+".png"));
            trace.Sort();
            GD.Print($"LAKE_FPS scene={label} samples={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(v=>v>33)} pauseUs={pause} replay=True "+_lakeKit!.Check());
        }
        GD.Print($"LAKE_OK version={World.BuildVersion} pixels={GetWindow().Size} speed=True");
    }
}
