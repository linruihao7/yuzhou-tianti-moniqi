using System;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private async Task CheckSavedPassage(Func<string,Task> hit,Func<string,Task> both)
    {
        await hit("jour:gallery");await hit("jour:card5");await hit("jour:enter");
        int count=0;
        while(TrackedShip?.Stage!=FlightStage.Survey && count++<14)await hit("jour:step");
        Check(TrackedShip is {Stage:FlightStage.Survey,Id:1} && !Landed,"in-flight quick save");
        string at=_world.Digest();
        await hit("save");await hit("quick");await hit("close");
        await hit("jour:flight:stop");
        Check(Landed && Planet==2 && !_followFlight && _world.Digest()==at,"mother city off camera");
        await hit("save");await hit("read0");await hit("loadConfirmed");
        Check(Episode==null && _world.Digest()==at && _world.Paused && InSpaceTour &&
            TrackedShip is {Stage:FlightStage.Survey,Id:1} && _followFlight,"read slot, resume same flight");
        await both("91-从存档回到飞船");
        count=0;
        while(_world.Colony==null && count++<24)await hit("jour:step");
        var live=Observation.Library[5].Create(false);live.RunTo(_world.Seconds);
        Check(_world.Colony!=null && _world.Mission(1)?.Deliveries==1 &&
            _world.Digest()==live.Digest() && Landed && Planet==3,"saved ship settles once");
        await both("92-读档后建城");
        await hit("jour:flight:free");await hit("up");
        Check(!Landed && Planet==3 && !Tracking,"ordinary portrait");
        await hit("jour:flight:lights");await hit("jour:flight:harbour");
        Check(Landed && Area==0 && Planet==3 && _world.Digest()==live.Digest(),"free orbit return");
        GD.Print($"PASSAGE_LOAD_OK exact={at} arrivals={_world.Mission(1)!.Deliveries} end={_world.Digest()}");
    }

    private void CheckFlightTiming()
    {
        Check(_testing && Episode==null,"private clock checks");
        string? first=null;
        foreach(double hz in new[]{60d,90,120,144,159.98,165,180,240,360})
        {
            BeginEpisode(5);
            _world.Paused=false;
            double elapsed=0;
            int frame=0;
            const double total=47.583;
            // Advance the exact same interval in differently-sized steps, including
            // a frame that spans multiple events. No display mode is changed.
            while(elapsed<total)
            {
                double next=Math.Min(total,++frame/hz);
                AdvanceFlight(next-elapsed,1);
                elapsed=next;
            }
            _world.Paused=true;
            string trace=_world.Seconds+" "+_world.Digest();
            first??=trace;
            Check(first==trace && _world.Mission(1)?.Stage==FlightStage.Camp,
                "flight timing at "+hz+" Hz "+trace+" first="+first+" leg="+TrackedShip?.Stage);
            GD.Print($"FLIGHT_CLOCK_OK hz={hz:0.##} frames={frame} exact={trace}");
        }
        BeginEpisode(5);_world.Paused=false;
        AdvanceFlight(47.583/12,12);_world.Paused=true;
        Check(first==_world.Seconds+" "+_world.Digest(),"single 12x frame crossing multiple events");
        LeaveEpisode();
    }

    private async Task CheckVoyage(Observation story,string key,Func<string,Task> hit,
        Func<string,Task> both,Func<string,Task> shot,Func<Task> paint)
    {
        async Task AdvanceUntil(Func<bool> ready,string name,int limit=60)
        {
            int count=0;
            while(!ready() && count++<limit)await hit("jour:step");
            Check(ready(),name+" at "+_world.Seconds);
        }
        var current=_world;
        if(!_world.IsDistant)
        {
            var mission=_world.Mission(1)!;
            Check(Tracking && _followFlight && _shipId==1 && Landed,"armed follow");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Window,"finished pad");
            await both(key+"-待发");
            await hit("jour:flight:stop");await paint();
            var vessel=MapPoint(_towns.LaunchPoint(mission));
            Check(VistaHit(vessel)=="" && _towns.PickFlight(Unproject(vessel))==mission,"hull picking "+vessel);
            Click(vessel);Flow(3);
            Check(_followFlight && _shipId==mission.Id,"select physical transport");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Ascent && mission.Progress(_world.Seconds)>.3,"ascent");
            Check(_world.InFlightPopulation==160 && _shipId==1,"same boarding");
            await both(key+"-升空");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Orbit && mission.Progress(_world.Seconds)>.3,"orbit");
            Check(_voyageLens==OrbitLens.Flight && !Landed && _shipId==1,"flight camera");
            await both(key+"-近轨");
            await hit("jour:step");
            Check(mission.Stage==FlightStage.Docked && mission.StationParts==2,"docked");
            await both(key+"-交会");
            await paint();Click(_sky.VesselPoint);Flow(5);
            Check(_shipId==1 && _followFlight && _journalPage==0,"orbit selection");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Survey && mission.Progress(_world.Seconds)>.2,"scout");
            await both(key+"-探测");
            await hit("jour:page1");await both(key+"-载荷");
            await hit("jour:page0");
            var snapshot=_world.Digest();
            var mid=Store.Save(_world,"飞行中");
            await hit("jour:flight:stop");
            Check(Landed && Planet==2 && !_followFlight && _world.Digest()==snapshot,"unpin to port");
            await hit("jour:flight:coast");Check(Planet==3 && _world.Digest()==snapshot,"look ahead");
            await hit("jour:flight:home");await hit("jour:flight:track");
            Check(!Landed && _followFlight && _world.Digest()==snapshot,"resume by id");
            var reloaded=Store.Load(mid);
            Check(reloaded.Digest()==snapshot && reloaded.Mission(1)?.Stage==FlightStage.Survey,"disk during transfer");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Cruise,"cruise");
            await shot(key+"-航行");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Descent && mission.Progress(_world.Seconds)>.3,"descent");
            await both(key+"-降落");
            await hit("jour:step");Check(Landed && mission.Stage==FlightStage.Camp,"temporary camp");
            await both(key+"-着陆");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Unloading,"commission facilities");
            await both(key+"-营地");
            await AdvanceUntil(()=>mission.Stage==FlightStage.Received,"registration");
            Check(_world.Colony?.Port.Town==3 && mission.Deliveries==1 &&
                _world.ResolvePort(mission.To)?.Population==160,"arrival and registration");
            await both(key+"-建城");
            reloaded.RunTo(_world.Seconds);
            Check(_world.Digest()==reloaded.Digest() && reloaded.Mission(1)?.Deliveries==1,"one delivery after load");
            await hit("jour:page2");await hit("jour:flight:lights");
            await both(key+"-灯光");
            Check(_sky.HarbourPixel(mission.To,out var lamp) && VistaHit(lamp)=="jour:flight:harbour","lamp click "+lamp);
            Click(lamp);Flow(3);
            Check(Landed && Planet==3 && Area==mission.To.Region && _shipId==1 && _world.Digest()==reloaded.Digest(),"return to the very same pier");
            await AdvanceUntil(()=>_world.Seconds>=575*World.DaySeconds,"supply");
            await hit("jour:page0");await hit("jour:flight:ship");
            Check(_shipId==2 && _followFlight && TrackedShip?.Kind==FlightKind.Supply,"follow supply");
            await AdvanceUntil(()=>TrackedShip!.Stage==FlightStage.Docked,"second docking");
            await shot(key+"-补给船");
            await AdvanceUntil(()=>TrackedShip!.Stage==FlightStage.Unloading,"receiving terminal");
            await hit("jour:step");
            var receipt=_towns.ArrivalPoint(TrackedShip!)??throw new InvalidOperationException("missing freight pose");
            Check(TrackedShip!.Deliveries==0 && !receipt.Waiting &&
                receipt.Start.DistanceTo(receipt.Vehicle)>1 && _towns.PickFlight(receipt.Vehicle)==TrackedShip,
                "sealed cargo on road");
            Check(receipt.Size>0 && _land.Terrain!.At(receipt.Start)==0 &&
                !_land.Terrain.HasTree(receipt.Start) && !_land.Terrain.OnTrail(receipt.Start),
                $"landing bay clear {receipt.Start} size={receipt.Size}");
            GD.Print($"FLIGHT_YARD_OK ship={_shipId} landing={receipt.Start} ramp={receipt.Ramp} cart={receipt.Vehicle} endpoint={receipt.End} warehouse={receipt.Road}");
            await both(key+"-进城");
            await hit("jour:step");Check(TrackedShip?.Deliveries==1 && _world.Colony?.Supplies==1,"signed after transfer");
            await AdvanceUntil(()=>_world.Seconds>=10*World.YearSeconds,"ten-year comparison",60);
            await hit("jour:page2");await both(key+"-十年");
            var fed=_world.ResolvePort(mission.To)!;
            await hit("jour:B");await hit("jour:page2");await both(key+"-断供");
            var other=_world.ResolvePort(mission.To)!;
            Check(fed.Population>other.Population && fed.Stock>other.Stock && _world.Colony!.Independent,"colony alternatives");
            await hit("jour:page3");await hit("jour:flight:supply");
            Check(_world.Resupply && _world.Paused,"manual supply opening");
            await hit("jour:A");
            GD.Print($"PASSAGE_VIEW_OK ship={mission.Id} planet={mission.To.Planet} lamp={lamp} crew={mission.DeliveredPeople} receipts={mission.Deliveries} fed={fed.Population}/{fed.Stock} unfed={other.Population}/{other.Stock} loaded={reloaded.Seconds}");
        }
        else
        {
            Check(_voyageLens==OrbitLens.Signals && _world.Fleet.Count==0,"route opens before launch");
            await hit("jour:step");
            await both(key+"-在途");
            if(_world.SystemCount==3)
            {
                var remote=_sky.StellarPoint(2);
                Check(VistaHit(remote)=="jour:flight:star2","third star visible "+remote);
                Click(remote);Flow(4);
                Check(_route==2 && _journalPage==3,"alternate route");
                await both(key+"-长炬");
                await hit("jour:flight:star1");
            }
            await AdvanceUntil(()=>_world.HeardAbout(1,0)!=null,"invitation");
            Check(_world.HeardAbout(0,1)==null && _world.Fleet.Count==0,"origin cannot know clearance yet");
            await both(key+"-回信");
            await AdvanceUntil(()=>_world.Fleet.Count>=1,"permission");
            Check(_world.HeardAbout(0,1)?.Permitted==true && _world.Mission(1)?.Permission>0,"port permission");
            await hit("jour:B");
            Check(!_world.Receiving && _world.Fleet.Count==0 && _world.Transmissions.Any(b=>b.Missed),"missed");
            await both(key+"-漏收");
            await hit("jour:A");
            await AdvanceUntil(()=>_world.Fleet.Count==_world.SystemCount-1 && _world.Fleet.All(f=>f.Deliveries==1),"all arrivals",96);
            await hit("jour:flight:mail");
            if(_world.SystemCount==3)await hit("jour:flight:star2");
            await hit("jour:flight:coast");await both(key+"-对岸");
            Check(VisitingStar && _world==current && VisibleSector.SystemNumber==_world.SystemCount-1 &&
                VisibleSector.Seconds==current.Seconds,"read-only sector");
            var visiting=_world.Digest();
            await hit("jour:flight:watch");
            Check(_towns.Inspect(_farResident)!=null && _world.Digest()==visiting,"foreign resident without a command");
            await shot(key+"-当地居民");
            await hit("jour:flight:watch");
            await hit("jour:flight:lights");await both(key+"-灯火");
            Check(_sky.HarbourPixel(OtherPort,out var lamp),"foreign light");
            Click(lamp);Flow(3);
            Check(VisitingStar && _world==current,"foreign arrival");
            await hit("jour:flight:mail");
            await AdvanceUntil(()=>_world.Transmissions.All(b=>!b.InTransit),"receipts");
            await both(key+"-签收");
            Check(_world.Fleet.All(f=>_world.HeardAbout(0,f.To.System) is {} note && note.Measured==f.End),"timestamped receipt");
            GD.Print($"SIGNAL_VIEW_OK systems={_world.SystemCount} settlements={_world.Sectors.Sum(w=>w.Civilizations.Count)} stars={_world.SystemCount} ships={_world.Fleet.Count} letters={_world.Embassy.Count} clock={_world.Seconds}");
        }
        await hit("jour:flight:home");
        Check(_world==current && Landed && Planet==2 && _lens==Lens.Journal,"back to real origin");
    }
}
