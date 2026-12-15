using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task FrontierChecks(string folder)
    {
        Check(_testing && _world.Frontier && _world.Settings.Cooperation && AudioServer.GetDriverName()=="Dummy","private frontier start");
        _archivePath=Path.Combine(_archivePath,"拓荒检查",Guid.NewGuid().ToString("N"));_store=null;
        async Task Painted()
        {
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Shot(string title)
        {
            _pointer=new(-1,-1);
            await Painted();
            Check(_zones.All(z=>z.Rect.Position.X>=0 && z.Rect.Position.Y>=0 &&
                z.Rect.End.X<=Size.X && z.Rect.End.Y<=Size.Y),"frontier bounds "+title);
            foreach(var z in _zones.Where(z=>z.Id.StartsWith("front")||z.Id.StartsWith("fork")))
                Check(VistaHit(z.Rect.GetCenter())==z.Id,"blocked "+z.Id+" "+title);
            await Capture(Path.Combine(folder,title+".png"));
        }
        async Task Both(string title)
        {
            ChangeAccessSize(false);await Shot(title+"-100");
            ChangeAccessSize(true);await Shot(title+"-125");
            ChangeAccessSize(false);
        }
        async Task Hit(string key)
        {
            await Painted();
            Check(_zones.Any(z=>z.Id==key),"missing "+key+" in "+_lens);
            var point=Spot(key);
            Check(VistaHit(point)==key,"covered "+key);
            Click(point);
            Flow(42);
        }
        void SetTime()
        {
            _simTime=2;_lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
            _bulletinLife=0;_pointer=new(-1,-1);_world.Paused=true;
            Flow(43);
        }
        async Task SelectMarker(long id)
        {
            var at=_towns.FrontierPoint(id)??throw new InvalidOperationException("no map anchor "+id);
            var pos=MapPoint(at);
            Check(_towns.FrontierHit(at,4)==id,"pick at "+id+" "+at);
            await Painted();
            Check(new Rect2(Vector2.Zero,Size).HasPoint(pos) && VistaHit(pos)=="","unobstructed map anchor "+id);
            Click(pos);Flow(41);
            Check(_lens==Lens.Frontier && _frontierId==id,"map pick "+id);
        }

        Flow(7);
        await Hit("land");
        Check(Landed,"planet descent");
        _world.Paused=true;
        _world.Step(FrontierStory.Start().Seconds-_world.Seconds);
        SetTime();
        await Hit("eco");await Hit("ecoPin");await Hit("close");await Hit("center");
        await Painted();
        foreach(string key in new[]{"eco","front","ecoReturn","watch","past","nature","fields","center"})
            Check(VistaHit(Spot(key))==key,"ground control "+key);
        await Shot("01-拓荒入口");
        VistaKey(new InputEventKey{Keycode=Key.T,Pressed=true});
        Check(_lens==Lens.Frontier && _pinned!=null,"frontier key and bookmark");
        VistaKey(new InputEventKey{Keycode=Key.Escape,Pressed=true});
        var origin=_world.Digest();
        await Hit("front");
        var source=_world.Place(FrontierStory.Civ,FrontierStory.Region)!;
        Check(_frontierId==source.Id && _lens==Lens.Frontier,"selected mother town");
        await Both("02-矿镇");
        await Hit("frontSurvey");
        await Both("03-勘察");
        if(_zones.Any(z=>z.Id=="frontCandidate"))
        {
            await Hit("frontCandidate");await Shot("04-其他落点");
        }
        await Hit("frontHistory");await Shot("05-沿革");
        await Hit("frontStatus");
        await Hit("frontStory");
        var story=_forks??throw new InvalidOperationException("no second choice");
        GD.Print($"FRONTIER_TRIAL_START split={story.Split} depart={story.Departure} arrival={story.Arrival} founded={story.Founded} team={story.Team} to={story.Target}");
        Check(story.Origin.Digest()==origin && story.Split>=0 && story.Departure>=0 &&
            story.Arrival>story.Departure && story.Founded>story.Arrival,"real events for both routes");
        await Both("06-矿镇的第二次选择");
        await Hit("forkSplit");
        Check(story.Day==story.Split,"first decision");
        await Shot("07-首次分歧");
        await Hit("forkArrival");
        Check(story.Trip(story.A)?.Stage==TrailStage.Tents,"natural branch tents");
        await Both("08-扎营");
        var locked=_where;
        await Hit("forkB");
        Check(locked==_where && story.OnB,"same camp camera");
        await Shot("09-未派队");
        await Hit("forkA");await Hit("forkFound");
        Check(story.Destination(story.A)!=null && story.Destination(story.B)==null,"settled only on A");
        await Both("10-A建城");
        await Hit("forkB");await Shot("11-B同日");
        await Hit("forkEnd");
        Check(story.B.Digest()==story.Closed.Digest() && story.A.Digest()==story.Open.Digest(),"two terminal histories");
        await Both("12-B结局");
        await Hit("forkA");await Both("13-A结局");
        await Hit("forkHome");await Shot("14-回看母城");
        await Hit("forkArchive");
        var branches=Store.List().Where(s=>s.Kind=="Branch" && s.Valid && !s.IsBackup).ToArray();
        var digests=branches.Select(s=>Store.Load(s).Digest()).ToArray();
        Check(story.Archived && branches.Length==2 && branches[0].ParentRevisionId==branches[1].ParentRevisionId &&
            digests.Contains(story.Open.Digest()) && digests.Contains(story.Closed.Digest()),"two independent save files");
        await Hit("close");
        Check(_world.Digest()==origin && _lens==Lens.Frontier && _frontierId==source.Id && _pinned!=null,"live world preserved");
        GD.Print($"FRONTIER_TRIAL_OK split={story.Split} depart={story.Departure} arrival={story.Arrival} founded={story.Founded} mother={story.Mother} destination={story.Target} A={story.Open.Digest()} B={story.Closed.Digest()}");

        await Hit("frontFast");
        for(int k=0;k<3 && SelectedTrip==null;k++)await Hit("frontFast");
        var team=SelectedTrip??throw new InvalidOperationException("no expedition");
        Check(team.ParentId==source.Id && team.Stage==TrailStage.Travel && team.Tools>0 && team.Food>0,"depart supplies");
        _world.Step((team.Arrival-team.Departed)/2);SetTime();
        await SelectMarker(-team.Id);
        await Both("15-随队");
        var first=_where;
        _world.Step(7*World.DaySeconds);SetTime();
        Check(_where!=first,"travelling camera");
        await Hit("frontFollow");Check(!_trailLock,"release team");
        await Hit("frontFollow");Check(_trailLock,"follow team");
        foreach(var stage in new[]{TrailStage.Tents,TrailStage.Store,TrailStage.Water,TrailStage.Road,TrailStage.Homes})
        {
            await Hit("frontFast");SetTime();
            Check(SelectedTrip?.Stage==stage && _world.Place(team.CivId,team.Target)==null,"pre-settlement "+stage);
            Check(_towns.FrontierDry(-team.Id),"dry ground for "+stage);
            await SelectMarker(-team.Id);
            await Shot((15+(int)stage)+"-"+stage.Label());
            GD.Print($"FRONTIER_CAMP stage={stage} year={_world.Year} day={_world.Day} people={team.People} food={SelectedTrip!.Food} tools={SelectedTrip.Tools} pos={_towns.FrontierPoint(-team.Id)}");
        }
        await Hit("frontFast");SetTime();
        var town=_world.Place(team.CivId,team.Target)??throw new InvalidOperationException("no settlement");
        Check(town.ParentId==source.Id && town.Id==_frontierId && town.Population==team.People &&
            _world.Reports[^1].Rows.Single(r=>r.CivId==team.CivId && r.RegionId==team.Target).Harvest==0,
            "real new registration, first year no harvest");
        await Shot("21-第一年");
        _simTime=20;await Shot("22-夜间");
        _targetLand=_scaleLand=.86f;_simTime=2;
        await Shot("23-远景");
        Check(Timeline.Copy(_world).Digest()==_world.Digest(),"camera neutral");
        _world.FinishYear();SetTime();
        await Hit("frontParent");Check(_frontierId==source.Id,"mother link");
        await Shot("24-母城近况");
        var found=new HashSet<TownTrade>();
        for(int i=0;i<24 && found.Count<3;i++)
        {
            foreach(var p in _world.Places.Where(p=>p.Active&&p.PlanetId==Planet&&p.Trade!=TownTrade.Mixed))
            {
                if(!found.Add(p.Trade))continue;
                OpenFrontier(p.Id);SetTime();
                await Shot("25-"+p.Trade.Label());
            }
            _world.FinishYear();
        }
        GD.Print($"FRONTIER_TRADES {string.Join(',',found)}");
        await FrontierRuins(Shot,SelectMarker,SetTime);
        if(GetWindow().Size.X==1280)await FrontierClip(folder,story);
        GD.Print($"FRONTIER_CHECK_OK resolution={GetWindow().Size} fonts=100+125 mother={source.Id} team={team.Id} founded={town.Id} people={team.People} stages=5");
    }

    private async Task FrontierRuins(Func<string,Task> shot,Func<long,Task> pick,Action update)
    {
        StartTide(20261212,CivSettings.FarTide with { BayStock=0,ValleyCapacity=3000,BayPreference=1 });
        CloseBoard();_surface=true;_world.Paused=true;SelectSite(0);
        _lens=Lens.None;_hideHud=false;
        int old=_world.Place(0,0)!.Id;
        for(int i=0;i<15 && _world.Resources(2,0).Ore>0;i++)_world.FinishYear();
        OpenFrontier(old);update();await shot("26-旧城");
        Check(_world.SetRoadClosed(0,0,2,true) && _world.Confirm(_world.PreviewLight(.7001)),"dry season");
        for(int i=0;i<80 && _world.Place(0,0)!=null&&!_world.Geological;i++)_world.FinishYear();
        var past=TrailPlace(old);
        Check(past is {Active:false} && _world.Place(0,0)==null && !_world.Geological,"abandonment");
        OpenFrontier(old);update();
        await pick(old);
        Check(_frontierTab==2,"history on ruins");
        await shot("27-旧址");
        Check(_world.Confirm(_world.PreviewLight(1.375)),"warmer valley");
        for(int i=0;i<60 && _world.Place(0,0)==null && !_world.Geological;i++)_world.FinishYear();
        var now=_world.Place(0,0)??throw new InvalidOperationException("revival");
        Check(now.Id!=old && _world.Resources(2,0).Ore==0,"old ore preserved");
        OpenFrontier(now.Id,2);update();
        await shot("28-复兴");
        FrontierAction("frontOld");update();
        Check(_frontierId==old,"previous settlement at same address");
        await shot("29-历次居民");
        GD.Print($"FRONTIER_RUINS_OK old={old} revived={now.Id} last={past!.Population} ore=0");
    }

    private async Task FrontierClip(string folder,ForkHistory scenario)
    {
        var dir=Path.Combine(folder,"film");Directory.CreateDirectory(dir);
        _world=Timeline.Copy(scenario.Origin);_world.Paused=true;
        _body=2;_surface=true;_region[2]=FrontierStory.Region;_focus=FrontierStory.Civ;_lens=Lens.None;
        SyncVista();OpenFrontier(scenario.Mother);Flow(40);
        int start=scenario.Departure,arrival=scenario.Arrival,end=scenario.Founded;
        for(int frame=0;frame<288;frame++)
        {
            _campFrame=frame;
            // Accelerate the normal clock along the verified natural history.
            double Day(int from,int to,int f0,int f1)=>from+(to-from)*Math.Clamp((frame-f0)/(double)(f1-f0),0,1);
            double day=frame switch
            {
                <30=>Day(start-60,start,0,30),
                <132=>Day(start,arrival,30,132),
                <245=>Day(arrival,end,132,245),
                _=>Day(end,end+135,245,287)
            };
            long at=scenario.Origin.Seconds+(long)(day*World.DaySeconds);
            _world.Step(at-_world.Seconds);
            if(frame==30)OpenFrontier(-scenario.Team);
            if(frame==132)ZoomFrontier();
            _simTime=1+frame*.015f;_bulletinLife=0;
            _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
            _pointer=new(-1,-1);
            AdvanceVista(1f/12);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            Check(image.SaveJpg(Path.Combine(dir,$"camp-{frame:000}.jpg"),.96f)==Error.Ok,"camp movie write");
        }
        _campFrame=-1;
        Check(scenario.Destination(_world)!=null,"settlement at movie end");
        GD.Print("FRONTIER_CLIP_OK frames=288 fps=12 seconds=24");
    }

    private int _campFrame=-1;
    private void DrawCampClip(float w,float h)
    {
        var trip=SelectedTrip;
        var p=TrailOrigin;
        if(p==null)return;
        var newTown=p.ParentId!=0;
        string title=trip!=null?$"{Place(trip.Origin)}   →   {Place(trip.Target)}":Place(p.RegionId)+"   ·   "+p.Trade.Label();
        string state=trip?.Stage.Label()??(newTown?"新城登记":"出发之前");
        string text=trip==null?newTown?$"登记为聚落 {p.Id}，{p.Population} 位居民在这里开始新生活。":
            $"矿层还剩 {_world.Resources(Planet,p.RegionId).Ore} 份。居民正在考虑下一处落点。":
            trip.Stage==TrailStage.Travel?$"队伍带着母城拨出的口粮和工具，已走过全程的 {trip.Progress:P0}。":trip.Reason;
        Shade(new(0,0,w,111),false);
        Caption("矿镇的第二次选择",28,42,22,VPaper,244,false,true);
        Caption(title,287,43,17,VSea,315,false,true);
        Caption(When(_world)+"　·　变速观察",w-178,43,16,VPale,312,true,true);
        var band=new Rect2(28,h-114,728,88);
        Plate(band,VGlass,VBorder,12);
        Caption(state,49,h-87,18,VGold,169);
        string bill=trip!=null?$"随队 {trip.People} 人　·　口粮 {trip.Food}　·　工具 {trip.Tools}":
            $"人口 {p.Population}　·　存粮 {p.Stock} 份";
        Caption(bill,219,h-87,16,VSea,500);
        Caption(text,49,h-54,16,VPale,680);
        _hud.DrawRect(new(50,h-29,684*(_campFrame+1)/288f,3),VSea);
    }
}
