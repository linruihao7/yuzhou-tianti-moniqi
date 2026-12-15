using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // --verify --pathscheck without a render folder. The profile and all
    // snapshots are private to this run. Input only goes to this scene.
    private async Task CheckCorrections()
    {
        Check(_testing && !_playerWindow && DisplayServer.GetName()=="headless" &&
            AudioServer.GetDriverName()=="Dummy" && _archivePath.Contains("test-runs"),"isolated corrections check");
        StartVista();
        Check(_world.HasCorrections && PathOpening,"corrected opening");
        CheckStartChoice();
        CheckStoryJump();
        CheckAreaChoice();
        CheckRescueWeather();
        CheckThawJump();
        await CheckNatureBranch();
        CheckAssemblyEstimate();
        GD.Print("CORRECTIONS_VIEW_OK W02 W05 W06 W09 W10 W11 W17 W18 W19 headless Dummy");
    }

    private void CheckStartChoice()
    {
        string StartVillage(string entry)
        {
            Check(PathOpening,"opening lost before "+entry);
            VistaAct(entry);
            _world.Paused=true;
            Flow(2);
            Check(Landed && _world.Primordial && !_world.Geological && !_world.Settings.Cooperation &&
                _world.Seed==TribeSeed && _world.HasCorrections && !PathOpening,"village by "+entry);
            return _world.Digest();
        }
        string original=StartVillage("land");
        long epoch=_world.SocialEpoch;
        _world.Step(2*World.YearSeconds+World.DaySeconds+3660);
        Check(epoch>0 && FlightDate(epoch)=="1 年 1 日" && FlightDate(_world.Seconds)=="3 年 2 日  01:01" &&
            FlightDate(epoch-1).StartsWith("地质") && TradeDate(_world.Seconds)=="3 年 2 日" &&
            TradeDate(_world.Seconds+World.YearSeconds)=="4 年 2 日","W09 settlement and planned arrival");
        GD.Print($"W09_OK epoch={epoch} actual={FlightDate(_world.Seconds)} projected={TradeDate(_world.Seconds+World.YearSeconds)}");
        BeginWinter(Partnership);ShowOpeningSky();
        ZoomAt(false,Size/2);Flow(40);VistaAct("planet2");Flow(40);
        Check(StartVillage("tribe")==original,"W19 zoom and return");
        BeginWinter(Partnership);ShowOpeningSky();
        string parked=_world.Digest();
        VistaAct("system");VistaAct("pause");Flow(8);VistaAct("rate2");Flow(40);
        Check(_world.Seconds==0 && _world.Paused && _world.Digest()==parked &&
            StartVillage("land")==original,"W19 pause on chart");
        BeginWinter(Partnership);ShowOpeningSky();
        VistaAct("system");VistaAct("planet3");VistaAct("playBay");Flow(10);
        Check(_world.Seconds>0 && !_choosingStart && Planet==3,"W19 explicit orbit playback");
        VistaAct("planet2");Check(!PathOpening,"W19 preserve chosen orbit campaign");
        BeginWinter(Partnership);ShowOpeningSky();
        VistaAct("system");Flow(40);VistaAct("planet2");Flow(40);VistaAct("quickBay");Flow(64);
        _world.Paused=true;
        Check(Landed && !_world.Primordial && _world.Settings.Cooperation && !PathOpening,"W19 explicit quick start");
        GD.Print($"W19_OK village={original} zoom=True pause=True quick=dual");
    }

    private void CheckStoryJump()
    {
        var original=_world;
        Check(_world.Confirm(_world.PreviewLight(1.03)),"W02 unsaved edit");
        string digest=original.Digest();
        BeginEpisode(0);
        Check(FlightDate(0)=="1 年 1 日","W09 story calendar");
        for(int side=0;side<2;side++)
        {
            if(side==1)SwitchEpisode(1);
            if(_lens==Lens.Journal)VistaBack();
            _watch.Clear();_watch.Add(side); // Current cold, then the future thaw.
            var active=_world;
            VistaAct("skip");
            Check(_board==Board.Archive && _shelf==Shelf.Jump,"W02 event menu");
            JumpToEvent();Flow(3);
            if(!InVista)ReturnToVista();
            Check(_board==Board.None && _world.Paused && _world!=active && Episode?.Index(_world)==side &&
                Episode?.Original.World==original && (side==0?_world.Seconds==0:_world.Seconds>0),
                "W02 rebound story side "+side);
        }
        long reached=_world.Seconds;
        string alternate=_world.Digest();
        SwitchEpisode(0);
        Check(Episode?.A==_world && _world.Seconds==reached,"W02 align A");
        SwitchEpisode(1);
        Check(Episode?.B==_world && _world.Digest()==alternate,"W02 return to B");
        LeaveEpisode();Flow(2);
        Check(_world==original && _world.Digest()==digest && Episode==null,"W02 restore unsaved world");
        _watch.Clear();_watch.Add(0);
        GD.Print($"W02_OK A=0 B={reached} original={digest}");
    }

    private void CheckAreaChoice()
    {
        int person=_towns.PickResident(0);
        Tour(person,true);Flow(3);
        Check(person>=0 && _follow==person && Area==0,"W06 resident");
        PathAction("tab0");PathAction("townNext");Flow(3);
        Check(_lens==Lens.Paths && Area==1,"W06 stable town while following");
        string before=_world.Digest();
        PathAction("tab1");PathAction("aim");
        void PickOnMap(int region)
        {
            var at=MapPoint(VistaLand.Site(region));
            foreach(bool down in new[]{true,false})
                VistaInput(new InputEventMouseButton { Position=at,ButtonIndex=MouseButton.Left,Pressed=down });
            Flow(3);
            Check(_pathBrush && Area==region && SelectedPower()?.RegionId==region,"W06 brush selection "+region);
        }
        PickOnMap(0);PickOnMap(1);
        VistaBack();Flow(3);
        Check(Area==0 && _follow==person && _world.Digest()==before,"W06 cancel and resume follow");
        PathAction("tab1");PathAction("townNext");PathAction("aim");Flow(3);
        PathAction("accept");
        Check(_world.Events[^1] is {Kind:"Influence",RegionId:1} && _bulletin.StartsWith(Place(1)) &&
            _world.IsAffected(2,1,Influence.Rain) && !_world.IsAffected(2,0,Influence.Rain),"W06 confirm exact town");
        GD.Print($"W06_OK follow={person} selected=1 cancel=True committed={_world.Events[^1].RegionId}");
    }

    private void CheckRescueWeather()
    {
        NewJourney(0);_world.Paused=true;
        int natural=_world.RiskAt(2,0).Rain;
        PathAction("tab1");PathAction("range1");PathAction("dose2");PathAction("accept");
        PathAction("tab4");PathAction("weather");
        Check(_world.RiskAt(2,0).Rain==36 && RescueWeather(0,Influence.Clear)!=null,"W11 K rain");
        RescueAction("stop");
        Check(_world.RiskAt(2,0).Rain==natural && !_world.IsAffected(2,0,Influence.Rain),"W11 rescue cancel");
        RescueAction("sun");
        Check(_world.RiskAt(2,0).Rain==-36 && _world.IsAffected(2,0,Influence.Dry),"W11 rescue dry");
        PathAction("tab3");PathAction("tool"+(int)Influence.Clear);PathAction("accept");
        Check(_world.RiskAt(2,0).Rain==natural && RescueWeather(0,Influence.Clear)==null &&
            _world.Events.Count(e=>e.Kind=="Influence")==4 && Timeline.Copy(_world).Digest()==_world.Digest(),
            "W11 K cancel and replay");
        BeginEpisode(3);RescueAction("rain");
        Check(_world.LocalRain(2,0)==36 && _world.Events[^1].Kind=="Rain","W11 original disaster story");
        RescueAction("stop");Check(_world.LocalRain(2,0)==0,"W11 original cancel");
        LeaveEpisode();
        GD.Print("W11_OK rain=36 dry=-36 reset=both legacy=Rain");
    }

    private async Task CheckNatureBranch()
    {
        NewJourney(5);_world.Paused=true;
        long Use(Influence kind,int span=1)
        {
            var p=_world.PreviewInfluence(2,0,kind,1,span);
            Check(p!=null && _world.Confirm(p),"W05 fixture "+kind);
            return p!.Id;
        }
        long mine=Use(Influence.Vein),hold=Use(Influence.Hold);
        PathAction("tab1");PathAction("tool"+(int)Influence.Vein);PathAction("range2");
        Check(SelectedPower()==null && BlockedPower().Contains("今年"),"W18 overlapping mine");
        PathAction("accept");
        Check(_world.NextCommandId==hold+1,"W18 blocked duplicate");
        _world.FinishYear();
        Check(_world.PathLog.Any(e=>e.Command==mine && e.Kind=="年结") && LastLocalAction()==hold &&
            SelectedPower()!=null,"W05 year-end receipt / W18 renewed");
        string digest=_world.Digest();
        CompareNature();
        var result=await _compareTask!;
        Check(_compareKey.Command==hold && result.StartsWith("自然") && digest==_world.Digest(),"W05 background branch");
        long weather=Use(Influence.Rain,3);
        int neighbour=_world.AffectedRegions(2,0,3)[1];
        SelectSite(neighbour);Check(LastLocalAction()==weather,"W05 neighbouring weather");
        SelectSite(0);
        long crates=Use(Influence.Crates),latest=Use(Influence.Hold);
        _world.Step(26*World.DaySeconds);
        Check(_world.PathLog.Any(e=>e.Command==crates && e.Kind=="送达") && LastLocalAction()==latest,
            "W05 delayed supply receipt");
        PathAction("tab2");PathAction("range1");Use(Influence.Woods);
        Check(SelectedPower()==null && BlockedPower().Contains("今年"),"W18 duplicate planting");
        VistaBack();
        GD.Print($"W05_W18_OK mine={mine} hold={hold} neighbour={neighbour} crates={crates} latest={latest}");
    }

    private void CheckThawJump()
    {
        NewJourney(0);_world.Paused=true;
        _world.Step(2*World.YearSeconds+1);
        long expiry=_world.Seconds+30*World.DaySeconds;
        PathAction("tab3");PathAction("tool"+(int)Influence.Frost);PathAction("dose1");PathAction("accept");
        Check(_world.Climate(2,0).Cold,"W10 frost");
        _watch.Clear();_watch.Add(1);
        VistaAct("skip");JumpToEvent();
        Check(_board==Board.None && _world.Seconds==expiry && _world.Paused && Area==0 &&
            !_world.Climate(2,0).Cold,"W10 stop at local thaw");
        _watch.Clear();_watch.Add(0);
        GD.Print($"W10_VIEW_OK thaw={expiry} region={Area}");
    }

    private void CheckAssemblyEstimate()
    {
        var oldStore=new SaveStore(Path.Combine(_archivePath,"relay-history"));
        foreach(bool primitive in new[]{false,true})
        {
            var settings=primitive?new CivSettings(Primordial:true):CivSettings.Partnership;
            var old=new World(DefaultTribeSeed,settings.Extend(7));
            if(primitive)old.Step(30*World.MillionYears);
            while(!old.Geological && old.Station(2).Status=="None" && old.Year<150)old.FinishYear();
            Check(old.Station(2).Status=="Building","W17 historic proposal "+primitive);
            var source=oldStore.Save(old,"旧中继"+old.Year);
            var branch=Store.ImportNamed(oldStore,source,"新中继"+old.Year);
            Adopt(Store.Load(branch),branch);
            Check(_world.HasPaths && FlightDate(_world.Seconds)==$"{_world.Year} 年 1 日","W09 migrated calendar");
            var state=_world.Station(2);
            var home=_world.Settlements.First(t=>t.CivId==state.OwnerId);
            void ToggleHold()
            {
                var p=_world.PreviewInfluence(2,home.RegionId,Influence.Hold,civ:home.CivId);
                Check(p!=null && _world.Confirm(p),"W17 toggle construction");
            }
            ToggleHold();
            Check(AssemblyEstimate(state).Contains("预计投入 0"),"W17 frozen");
            ToggleHold();
            Check(state.Joint!=primitive,"W17 independent and joint fixtures");
            int total=0;
            for(int attempt=0;attempt<20 && total==0;attempt++)
            {
                state=_world.Station(2);
                _world.RunTo(_world.SocialEpoch+_world.Year*World.YearSeconds-1);
                string digest=_world.Digest();
                var estimate=_world.RelayEstimate(2);
                string shown=AssemblyEstimate(state);
                total=estimate.Owner+estimate.Partner;
                Check(digest==_world.Digest() && total is >=0 and <=3 && shown.Contains("预计投入 "+total) &&
                    estimate.Partner==(state.Joint?total/2:0),"W17 stock and split");
                _world.Step(1);
                var final=_world.Station(2);
                Check(final.OwnerPaid-state.OwnerPaid==estimate.Owner && final.PartnerPaid-state.PartnerPaid==estimate.Partner,
                    $"W17 estimate {shown} actual {final.Invested-state.Invested}");
                GD.Print($"W09_W17_OK epoch={old.SocialEpoch} year={_world.Year-1} joint={state.Joint} forecast={shown} paid={final.Invested-state.Invested}");
            }
            Check(total>0,"W17 actual payment for "+(primitive?"solo":"joint"));
        }
    }
}
