using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Reproduce the default surplus opening through the normal social clock.
    private void EcoDay(int day)
    {
        const long start=2*World.YearSeconds;
        long until=start+day*World.DaySeconds;
        Check(_world.Seconds<=until,"monotone observation");
        _world.Paused=true;
        _world.Step(until-_world.Seconds);
        _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
        _bulletinLife=0;
        RefreshScene();
    }

    private async Task EcologyChecks(string folder)
    {
        async Task Painted()
        {
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Shot(string name)
        {
            await Painted();
            await Capture(Path.Combine(folder,name+".png"));
        }
        async Task Hit(string id)
        {
            await Painted();
            Check(_zones.Any(z=>z.Id==id),"resource control "+id+" present on "+_lens);
            var p=Spot(id);
            Check(VistaHit(p)==id && new Rect2(Vector2.Zero,Size).HasPoint(p),"unobstructed control "+id);
            Click(p);Flow(38);
        }
        void Day(int n)
        {
            EcoDay(n);
            _simTime=2;
            _pointer=new(-1,-1);
            Flow(3);
        }
        async Task Both(string name)
        {
            foreach(bool large in new[]{false,true})
            {
                ChangeAccessSize(large);
                await Shot(name+(large?"-125":"-100"));
                Check(_zones.All(z=>z.Rect.Position.X>=0 && z.Rect.Position.Y>=0 &&
                    z.Rect.End.X<=Size.X && z.Rect.End.Y<=Size.Y),"resource control bounds "+name);
            }
            ChangeAccessSize(false);
        }
        _archivePath=Path.Combine(_archivePath,"生态检查");_store=null;
        Check(_world.Ecological && _world.Settings.Cooperation,"ecological preset");
        Flow(7);
        await Hit("land");
        Check(Landed,"eco planet entry");
        Day(0);
        var start=_world.Digest();
        (int Trees,int Young,int Stumps,Vector2 Edge) Grove()
        {
            var f=_towns.FieldAt(0,0,0)!.Value;
            var v=_towns.ForestProfile(f);
            Check(v.Edge!=Vector2.Zero && _land.Terrain!.At(v.Edge)==0,"dry work edge");
            GD.Print($"ECO_GROVE year={_world.Year} day={_world.Day} samples={v} point={_where} zoom={_targetLand}");
            return v;
        }
        var wood=Grove();
        Check(wood.Trees>0,"mature forest initially visible");
        await Hit("eco");
        Check(_lens==Lens.Ecology && Area==0 && EcoSite is { State.Kind:0 },"forest HUD");
        await Hit("ecoPin");
        Check(IsPinned,"bookmark");
        await Hit("close");
        await Hit("center");
        await Hit("ecoReturn");
        Check(IsPinned && _targetLand>2,"restore view");
        await Both("01-林缘");
        var woodView=_where;
        float woodZoom=_targetLand;
        await Hit("ecoTrial");
        var trial=_trial??throw new InvalidOperationException("missing trial");
        Check(trial.Full>=0 && trial.Split>0 && trial.Release==trial.Full+90 &&
            trial.End==trial.Release+365 && trial.Arrival>trial.Release,"full, reopen and unload");
        Check(trial.Origin.Digest()==start,"same live start");
        var camera=_where;
        await Shot("02-封路起点");
        await Hit("ecoSplit");
        Check(trial.Day==trial.Split,"first different freight");
        await Shot("03-首次货差");
        await Hit("ecoFull");await Shot("04-满仓");
        await Hit("ecoRelease");await Shot("05-复通");
        await Hit("ecoEnd");
        var terminal=trial.Record[^1];
        Check(terminal.B.FullDays>0 && terminal.A.Received>terminal.B.Received &&
            trial.Display.Digest()==trial.Blocked.Digest(),"replay B");
        await Both("06-B结局");
        await Hit("ecoA");
        Check(_where==camera && trial.Display.Digest()==trial.Open.Digest(),"fixed camera A");
        await Both("07-A结局");
        await Hit("ecoArchive");
        var slots=Store.List().Where(s=>!s.IsBackup && s.Kind=="Branch").ToArray();
        var results=slots.Select(s=>Store.Load(s).Digest()).ToArray();
        Check(trial.Archived && slots.Length>=2 && results.Contains(trial.Open.Digest()) &&
            results.Contains(trial.Blocked.Digest()),"branches independently load");
        await Hit("close");
        Check(_world.Digest()==start && IsPinned,"unmodified live history");
        GD.Print($"ECO_TRIAL_OK first={trial.Split} full={trial.Full} release={trial.Release} unload={trial.Arrival} end={trial.End} A={terminal.A} B={terminal.B}");
        await Hit("ecoSite");
        var field=SelectedField!.Value;
        var worker=_towns.FirstWorker(field)!.Value;
        Click(MapPoint(worker.Position));Flow(40);
        Check(_watchWorker==worker.Worker.Id,"real cutter picked");
        await Both("08-伐木工");
        await Hit("watchWorker");
        var r0=_world.Resources(2,0);
        for(int i=1;i<365;i++)
        {
            Day(i);
            if(SelectedField is { Work.Load:>0,Work.Moving:true, Work.Returning:false })break;
        }
        var carrier=SelectedField!.Value;
        Check(carrier.Work.Load>0 && carrier.Work.BatchNumber>0 &&
            _world.Resources(2,0).Forest<r0.Forest,"real timber batch");
        await Hit("ride");
        Check(_ride,"ride first load");
        await Shot("09-运木车");
        for(int i=0;i<120 && SelectedField!.Value.Work.Delivered==carrier.Work.Delivered;i++)
            Day(_world.Day);
        Check(SelectedField!.Value.Work.Delivered-carrier.Work.Delivered==carrier.Work.Load,"exact unload");
        await Shot("10-卸货");
        await Hit("ecoField");
        await Shot("11-树桩");
        await Hit("eco1");await Both("12-矿层");
        await Hit("eco2");await Both("13-春水");
        await Hit("eco3");
        await Hit("ecoNext");
        for(int k=0;k<5 && _world.Resources(2,0).AtSea==0;k++)await Hit("ecoNext");
        var sea=_world.Resources(2,0);
        Check(sea.AtSea>0 && sea.LocalCatch>sea.LocalLanded,"separate catch and landing");
        await Both("14-渔船");
        await Hit("ecoNext");
        Check(_world.Resources(2,0) is {AtSea:0} delivered && delivered.LocalLanded==sea.LocalCatch,"fish landed");
        await Shot("15-靠岸");
        await Hit("eco2");
        await Hit("ecoNext");
        await Shot("16-渠井");
        await Hit("eco0");
        Check(_where==woodView && _targetLand==woodZoom,"same forest framing");
        Day(340);
        var felled=Grove();
        Check(felled.Trees<wood.Trees && felled.Stumps>0 && felled.Edge!=wood.Edge,"logged stand and shifted edge");
        await Shot("16a-采伐面");
        Day(365);
        Check(Grove().Young>0,"next year's saplings");
        await Shot("16b-新林");
        Day(2*365);
        await Shot("17-幼林");
        Day(3*365);
        await Shot("18-再生");
        var grown=_world.Resources(2,0);
        Check(grown.TotalRegrown>r0.TotalRegrown && grown.TotalFelled>r0.TotalFelled,"regrowth");
        await Hit("eco1");
        for(int y=4;y<=30 && _world.Resources(2,0).Ore>0;y++)Day(y*365);
        Check(_world.Resources(2,0).Ore==0,"mine depleted");
        await Shot("19-矿脉采尽");
        _simTime=21;await Shot("20-深夜");
        _targetLand=_scaleLand=.79f;_simTime=2;
        await Shot("21-远景");
        Check(Timeline.Copy(_world).Digest()==_world.Digest(),"view-independent ecology");
        NewJourney(0);
        Day(0);
        OpenEcology(3);Flow(52);
        int waterlines=0;
        for(int day=0;day<365;day++)
        {
            Day(day);
            for(int r=0;r<2;r++)
            {
                var boat=_land.FishingBoat(r);
                Check(boat!=Vector2.Zero && _land.FisheryAt(boat)==r,$"working berth {day}/{r} at {boat}");
                for(int x=-17;x<=17;x++)
                for(int y=-4;y<=4;y++)
                    Check(_land.Terrain!.At(boat+new Vector2(x,y)) is VistaLand.Survey.Solid or VistaLand.Survey.Freshwater,
                        $"waterline {day}/{r} at {boat}+{x},{y}");
                waterlines++;
            }
            if(day is 0 or 33 or 59 or 305)
            {
                var info=_world.Resources(2,0);
                GD.Print($"ECO_BOATS day={day+1} A={_land.FishingBoat(0)} B={_land.FishingBoat(1)} atSea={info.AtSea} landed={info.LocalLanded}");
                await Shot($"22-双港-{day+1:000}");
            }
        }
        GD.Print($"ECO_WATER_OK hulls={waterlines} width=35 height=9");
        // Follow a real mine through relocation and re-founding. Hold the
        // original camera even when the town and its workforce have gone.
        StartTide(20261212,CivSettings.FarTide with { BayStock=0,ValleyCapacity=3000,BayPreference=1 });
        CloseBoard();_surface=true;_world.Paused=true;SelectSite(0);
        _lens=Lens.None;_simTime=2;_bulletinLife=0;_hideHud=true;
        for(int i=0;i<15 && _world.Resources(2,0).Ore>0;i++)_world.FinishYear();
        await Painted();
        var original=_towns.FieldAt(0,0,2)!.Value.Plot;
        _scaleLand=_targetLand=4.4f;
        _where=_look=ClampLook(original.Center);
        await Shot("23-旧矿镇");
        Check(_world.SetRoadClosed(0,0,2,true)&&_world.Confirm(_world.PreviewLight(.7001)),"leave mine");
        for(int i=0;i<80&&!_world.Ruins.Any(r=>r.PlanetId==2&&r.RegionId==0);i++)_world.FinishYear();
        Check(_world.Industry(0,0,2)==null && _world.Resources(2,0).Ore==0,"no active quarry");
        await Shot("24-迁走后");
        Check(_world.Confirm(_world.PreviewLight(1.375)),"warmer valley");
        for(int i=0;i<60&&!_world.Settlements.Any(s=>s.CivId==0&&s.RegionId==0);i++)_world.FinishYear();
        _world.Step(200*World.DaySeconds);
        await Shot("25-返回后");
        var retired=_towns.FieldAt(0,0,2)!.Value;
        Check(retired.Plot.Center==original.Center && _world.Resources(2,0).Ore==0 &&
            retired.Work.Workers.Length==0 && !retired.Work.Closed,"retired seam after resettlement");
        _hideHud=false;
        GD.Print($"ECO_RUIN_OK same_site={original.Center} ore=0 crew=0 year={_world.Year}");
        GD.Print($"ECO_CHECK_OK resolution={GetWindow().Size} fonts=100+125 worker={worker.Worker.Id} timber={carrier.Work.Load} atsea={sea.AtSea} regrown={grown.TotalRegrown} ore=0 day+night+far=ok");
    }
}
