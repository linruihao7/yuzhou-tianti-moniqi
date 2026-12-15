using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Kind=OrbitalModels.SurveyKind;

public partial class Main
{
    private async Task CheckSurvey(string folder,bool film,bool speed)
    {
        _archivePath=Path.Combine(_archivePath,"survey",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;
        string initial=_world.Digest();
        async Task Frame()
        {
            RefreshScene();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Hit(string id)
        {
            await Frame();
            Check(_zones.Any(z=>z.Id==id),"missing "+id+" "+_lens+" "+_world.Seconds);
            var p=Spot(id);Check(VistaHit(p)==id,"overlap "+id+" "+p);
            Click(p);_pointer=new(-1,-1);
        }
        async Task Snap(string name)
        {
            await Frame();await Frame();await Capture(Path.Combine(folder,name+".png"));
        }
        async Task Inspect(string name)
        {
            if(size.X!=1280)return;
            var spin=_telescope;
            _hideHud=true;
            for(int i=0;i<10;i++)
            {
                _telescope=i<8?new(i*Mathf.Pi/4,-.12f):new(0,i==8?-1.548f:1.548f);
                await Snap($"{name}-环绕{i:00}");
            }
            _telescope=spin;
            _sky.WeatherDiagnostic(1);await Snap("深度-"+name);
            _sky.WeatherDiagnostic(2);await Snap("线框-"+name);
            _sky.WeatherDiagnostic(0);_hideHud=false;
        }
        async Task Begin()
        {
            await Hit("sv:start");
            while(_preparingSurvey is {IsCompleted:false})await Frame();
            ReadySurvey();await Frame();
            Check(SurveyOpen && _contacts.Count==3 && _sky.GlobePixels==size,
                $"survey opening count={_contacts.Count} msg={_bulletin} size={size}");
        }
        await Snap("00-入口");await Begin();
        if(speed)
        {
            await SurveyFrames(folder);
            GD.Print($"SURVEY_OK version={World.BuildVersion} pixels={size} speed=true");
            return;
        }
        long origin=_world.WeatherSatellite!.Orbit;
        void DayAt(double day)=>_world.RunTo(origin+(long)Math.Round(day*World.DaySeconds));
        string Find(Kind type)=>_contacts.Single(c=>c.Type==type).Key;
        GD.Print($"SURVEY_START contacts={_contacts.Count} {string.Join(" ",_contacts.Select(c=>c.Key+"="+_sky.ContactPoint(c.Key)))}");
        await Snap("01-三颗卫星");
        var phase=_world.Digest();
        foreach(var kind in new[]{Kind.Weather,Kind.Communication,Kind.Mapping})
        {
            var key=Find(kind);
            Vector2 at=_sky.ContactPoint(key);
            bool found=false;
            for(int ring=0;ring<=18 && !found;ring++)for(int j=0;j<24 && !found;j++)
            {
                var point=at+Vector2.Right.Rotated(Mathf.Tau*j/24f)*ring;
                if(_sky.PickContact(point)!=key||VistaHit(point)!="")continue;
                Click(point);found=true;
            }
            Check(found && _contactKey==key && !_wideSurvey,"pick "+key+" at "+at);
            await Snap("02-"+kind);
            if(kind!=Kind.Weather)await Inspect(kind.ToString());
            await Hit("sv:wide");await Frame();
            Check(_sky.ContactPoint(key).DistanceTo(at)<2 && _world.Digest()==phase,"paused camera drift");
        }
        ChangeAccessSize(true);await Snap("03-大字");
        foreach(var z in _zones.Where(z=>z.Id.StartsWith("sv:")))
            Check(z.Rect.End.X<=Size.X&&z.Rect.End.Y<=Size.Y&&VistaHit(z.Rect.GetCenter())==z.Id,"large label "+z.Id);
        ChangeAccessSize(false);
        await Hit("sv:event");await Snap("04-探路船");
        Check(_world.Survey(OrbitalPart.Scout) is {Visible:true} && _contactKey==Find(Kind.Scout),"departure");
        await Inspect("Scout");
        await Hit("sv:event");await Snap("05-日暴");
        Check(_world.SolarStorm&&_world.WeatherOffline&&_world.Survey(OrbitalPart.Radio)!.Offline,"solar");
        await Hit("sv:event");await Snap("06-复机");
        Check(!_world.SolarStorm && _world.Survey(OrbitalPart.Radio)!.Active,"repair");
        await Hit("sv:"+Find(Kind.Scout));DayAt(299.99);await Snap("07-释放前");
        await Hit("sv:event");await Snap("08-独立跟随");
        string probe=Find(Kind.Probe);
        Check(_contactKey==probe && _contacts.Count==5,"independent probe");
        DayAt(338);await Snap("09-绕飞探测器");await Inspect("Probe");
        string atSave=_world.Digest();
        await Hit("save");await Hit("quick");await Hit("close");
        Check(_activeSlot!=null&&Store.Load(_activeSlot).Digest()==atSave,"saved separated craft");
        await Hit("sv:event");await Snap("10-抵达");
        Check(_world.Seconds==_world.Survey(OrbitalPart.Probe)!.Arrival && _contactKey==probe,"arrival");
        await Hit("sv:event");await Snap("11-退役");
        Check(_world.Survey(OrbitalPart.Radio) is {RetiredAt:>0,Visible:true},"retired");
        await Inspect("Retired");
        DayAt(871);await Frame();await Hit("sv:"+Find(Kind.Cleaner));await Snap("12-清理船");await Inspect("Cleaner");
        DayAt(880);await Snap("13-已回收");
        Check(_world.Survey(OrbitalPart.Cleaner)!.InHold>0 && _world.Salvaged==0 &&
            _contacts.All(c=>c.Type!=Kind.Communication),"salvage in hold");
        DayAt(890);await Snap("14-签收");Check(_world.Salvaged==2,"returned once");
        GD.Print($"SURVEY_RECEIPT sent={_world.SurveySent} received={_world.SurveyReceived} maps={_world.ChartedRegions} returned={_world.Salvaged}");
        await Hit("sv:system");await Snap("15-普通星系");
        Check(!SurveyOpen && _sky.SkyModels>0 && !Landed,"ordinary chart");
        await Hit("sv:home");await Frame();
        Check(_choosingStart && _world.Digest()==initial,"home untouched");
        await Hit("save");await Hit("read0");await Hit("loadConfirmed");await Frame();
        Check(_world.Digest()==atSave && SurveyOpen && _contactKey==probe,"reload "+_contactKey);
        var unseen=Timeline.Copy(_world);long end=_world.Seconds+World.YearSeconds*100;
        unseen.RunTo(end);
        for(int i=0;i<100;i++)
        {
            _world.Step(World.YearSeconds);ResetTelescope(i%2==0);await Frame();
        }
        Check(_world.Digest()==unseen.Digest()&&_world.AnnualDigests.SequenceEqual(unseen.AnnualDigests),"camera history");
        GD.Print($"SURVEY_CENTURY_OK switches=100 sha={unseen.Digest()}");
        CloseSurvey();
        var passage=new World(20261212,CivSettings.Passage);
        for(int i=0;i<50 && !passage.Fleet.Any(f=>f.Airborne);i++)passage.Step(World.DaySeconds*5);
        Check(passage.Fleet.Any(f=>f.Airborne),"old ship in flight");
        passage.Paused=true;
        SetChapterWorld(passage,new("旧航程",1,passage.Settings),null,null);
        _body=2;_surface=false;SyncVista();FocusPlanet(2,true);_zoomSky=1;
        await Snap("16-中继与远航船");
        for(int i=0;i<6;i++)
        {
            FocusPlanet(3,true);await Frame();FocusPlanet(2,true);await Frame();
        }
        SkyContact.Collect(passage,_contacts);
        Check(_contacts.Count(c=>c.Type==Kind.Relay&&c.Body==2)==1 && _contacts.Any(c=>c.Type==Kind.Ship),"registry uniqueness");
        OpenSurvey(Find(Kind.Relay));await Snap("17-中继");await Inspect("Relay");
        await Hit("sv:"+Find(Kind.Ship));await Snap("18-旧船");await Inspect("Ship");
        Check(_sky.GlobePixels==size,"native");
        GD.Print($"SURVEY_OK version={World.BuildVersion} pixels={size} fonts=100,125 triple_pick=3 relay=1 reload={probe} legacy_ship=1");
        if(film)await SurveyMovie(folder);
    }

    private async Task SurveyMovie(string folder)
    {
        string dir=Path.Combine(folder,"film");Directory.CreateDirectory(dir);
        var sample=PrepareSurvey();
        SetChapterWorld(sample,new("三颗卫星与探路船",1,sample.Settings),null,null);
        _body=2;_surface=false;SyncVista();OpenSurvey();
        long start=sample.WeatherSatellite!.Orbit;
        for(int i=0;i<960;i++)
        {
            double t=i/24d;
            double day=t<5?164:t<8?169:t<11?172:t<14?195:t<16?211:t<18?231:
                t<26?295+(t-18)*2.4:t<29?331:t<32?360.4:t<34?851:t<37?870+(t-34)*4:t<39?884:890;
            sample.RunTo(start+(long)(day*World.DaySeconds));RefreshScene();
            Kind? target=i switch {120=>Kind.Communication,192=>Kind.Mapping,264=>Kind.Scout,336=>Kind.Communication,
                432=>Kind.Scout,624=>Kind.Probe,768=>Kind.Communication,816=>Kind.Cleaner,_=>null};
            if(target!=null)FollowContact(_contacts.Single(c=>c.Type==target).Key);
            if(i==72)SurveyAction("system");
            if(i==120)OpenSurvey(_contactKey);
            _hideHud=t>=18&&t<26;
            if(_hideHud)_telescope=new Vector2((float)(-.82+(t-18)*.21),-.26f);
            else if(!_wideSurvey)_telescope.X+=.0028f;
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var shot=GetViewport().GetTexture().GetImage();
            Check(shot.SaveJpg(Path.Combine(dir,$"flight-{i:0000}.jpg"),.98f)==Error.Ok,"movie");
        }
        GD.Print("SURVEY_FILM_OK frames=960 fps=24");
    }
    private async Task SurveyFrames(string folder)
    {
        Engine.MaxFps=240;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        string before=_world.Digest();
        foreach(string mode in new[]{"近轨","轻载"})
        {
            bool light=mode=="轻载";
            _sky.SurveyLoadCopies=light?9:0;
            ResetTelescope(light);
            for(int i=0;i<45;i++){RefreshScene();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
            var trace=new List<double>();
            ulong start=Time.GetTicksUsec(),last=start;
            while(last-start<30000000)
            {
                _telescope.X+=.0012f;
                RefreshScene();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();trace.Add((now-last)/1000d);last=now;
            }
            File.WriteAllLines(Path.Combine(folder,mode+".csv"),new[]{"ms"}.Concat(trace.Select(d=>d.ToString("F3",System.Globalization.CultureInfo.InvariantCulture))));
            trace.Sort();
            await Capture(Path.Combine(folder,mode+".png"));
            GD.Print($"SURVEY_FPS mode={mode} frames={trace.Count} fps={1000/trace.Average():F2} p95={trace[(int)(trace.Count*.95)]:F3} p99={trace[(int)(trace.Count*.99)]:F3} max={trace[^1]:F3} slow={trace.Count(x=>x>33)}");
        }
        Check(before==_world.Digest(),"load changed history");
        _sky.SurveyLoadCopies=0;
    }
}
