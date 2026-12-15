using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

public partial class Main
{
    private async Task CheckPaths(string folder)
    {
        Check(_testing && !_playerWindow && _world.HasPaths && AudioServer.GetDriverName()=="Dummy","path launch");
        _archivePath=Path.Combine(_archivePath,"paths",Guid.NewGuid().ToString("N"));_store=null;
        async Task Paint()
        {
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Hit(string key)
        {
            await Paint();
            Check(_zones.Any(z=>z.Id==key),"missing "+key+" at "+_lens+" "+_pathTab);
            var point=Spot(key);
            Check(VistaHit(point)==key,"covered "+key+" by "+VistaHit(point));
            Click(point);_pointer=new(-1,-1);
            Flow(32);
        }
        async Task Shot(string name)
        {
            await Paint();await Paint();
            foreach(var z in _zones.Where(z=>z.Id.StartsWith("path:")))
                Check(z.Rect.Position.X>=0 && z.Rect.Position.Y>=0 && z.Rect.End.X<=Size.X && z.Rect.End.Y<=Size.Y &&
                    VistaHit(z.Rect.GetCenter())==z.Id,"bounds "+z.Id+" at "+name);
            await Capture(Path.Combine(folder,name+".png"));
        }
        ChangeAccessSize(false);await Shot("01-从部落开始");
        Check(_sky.GlobePixels==GetWindow().Size,"native planet");
        await Hit("tribe");
        Check(Landed && _world.Primordial && !_world.Geological && _world.HasPaths,"tribe");
        _world.Paused=true;_world.Step(6*World.YearSeconds);Flow(3);
        await Shot("02-村落");await Hit("path:tab0");await Shot("03-科技");
        await Hit("path:tab5");await Hit("path:tool15");await Shot("04-线索");
        int before=_world.Development(0).Progress;
        await Hit("path:accept");
        Check(_world.Development(0).Progress==before && _world.PathLog.Last().Kind=="干涉","clue");
        await Hit("path:tab1");await Hit("path:range2");await Hit("path:dose3");
        string origin=_world.Digest();
        await Hit("path:aim");await Shot("05-选区");
        await Hit("path:close");Check(origin==_world.Digest(),"cancel changed world");
        await Hit("path:tab1");await Hit("path:aim");await Hit("path:accept");
        Check(_world.IsAffected(2,Area,Influence.Rain) && _world.LandscapeChanges.Count==2,"weather commit");
        await Shot("06-局地雨");
        await Hit("path:tab0");await Hit("path:tab4");await Hit("path:tool13");await Hit("path:accept");
        _world.Step(4*World.DaySeconds);Flow(2);
        Check(_world.FoodDrops is [{Moving:true}],"supply trip");
        await Shot("07-取粮");_world.Step(25*World.DaySeconds);Flow(2);
        await Hit("path:tab0");await Hit("path:tab6");await Hit("path:compare");
        if(_compareTask!=null)await _compareTask;
        Check(_compareTask?.Result.StartsWith("自然")==true,"branch comparison");
        await Shot("08-干涉对照");
        await Hit("path:tab0");await Hit("path:close");
        _world.Step(465*World.YearSeconds);Flow(8);
        Check(_world.Schools.Any(s=>s.Level>=3),"adoption");
        await Hit("path:tab0");await Shot("09-发展");
        ChangeAccessSize(true);await Shot("10-大字");
        await Hit("path:tab5");await Shot("11-大字线索");await Hit("path:close");
        await Hit("jour:journal");await Shot("12-观察");VistaBack();
        ChangeAccessSize(false);
        if(GetWindow().Size.X==1280)
        {
            NewJourney(5);_world.Paused=true;Flow(4);
            _hideHud=true;
            int[] markers=[1,23,45,52,103,159,167,205,249,257,291,333,340,375,416,423,458,499,506,518,535,537];
            foreach(int year in markers)
            {
                _world.RunTo(_world.SocialEpoch+year*World.YearSeconds);
                Flow(3);
                _look=_where=VistaLand.Site(0)+new Vector2(0,-24);
                _targetLand=_scaleLand=2.1f;
                await Shot($"白湾-{year:000}-{CityAges.Title(_world,CityAges.At(_world,0))}");
            }
            Check(_world.Station(2).LaunchYear>0 && CityAges.At(_world,0)==7,"first orbit");
            _hideHud=false;
            _world.Step(11*World.YearSeconds);Flow(2);
            await Hit("path:tab0");await Shot("13-飞升");
            GD.Print($"PATH_PERIODS_OK orbit={_world.Station(2).LaunchYear} shots={markers.Length} ships={_world.Fleet.Count}");
            await CheckLineages(folder);
        }
        if(GetWindow().Size.X>=3840)
        {
            _playerWindow=true;
            Shortcut(Key.F1);await Paint();Press("screenPage");Press("screenFree");
            foreach(int cap in FrameCaps.Where(v=>v>0))
            {
                Press("screenHz"+cap);
                Check(_access.FrameLimit==cap && ReadAccess()==_access,"cap "+cap);
            }
            Press("screenHz240");Shortcut(Key.Escape);await Paint();
            Check(Engine.MaxFps==240,"free 240");
            await Hit("rate2");
            var times=new List<double>();
            ulong last=Time.GetTicksUsec(),start=last;
            while(last-start<4_000_000)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();double elapsed=(now-last)/1000000.0;
                times.Add(elapsed*1000);AdvanceVista(elapsed);last=now;
            }
            times.Sort();
            GD.Print($"PATH_PERF cap={Engine.MaxFps} refresh={_hertz} speed={Pace[_lensSpeed]} samples={times.Count} fps={1000/times.Average():F2} p95={times[(int)(times.Count*.95)]:F2}");
            _world.Paused=true;_playerWindow=false;
            _hideHud=true;
            _look=_where=VistaLand.Site(0)+Vector2.Up*24;
            _targetLand=_scaleLand=2.4f;
            await Shot("4K-飞升实景");
            _hideHud=false;
        }
        GD.Print($"PATH_VIEW_OK pixels={GetWindow().Size} tools=22 adoption={_world.Schools.Count(s=>s.Level>=3)} archive={_world.NextCommandId} audio=Dummy");
    }
}
