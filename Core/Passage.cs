using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cosmos.Core;

// All three numbers below are local to a star. A town that closes keeps
// its address forever, even if someone later settles the same region.
public readonly record struct PortAddress(int System,int Planet,int Region,int Town)
{
    public string Code=>$"S{System+1} · P{Planet} · R{Region}"+(Town>0?$" · #{Town}":"");
}
public enum FlightKind { Founding, Supply, Passage }
public enum FlightStage { Building, Window, Ascent, Orbit, Docked, Survey, Cruise, Approach, Descent, Camp, Unloading, Received, Cancelled }
public enum PortControl { Freight, Receiver, Weather }
public sealed class Flight
{
    public int Id {get;init;}
    public FlightKind Kind {get;init;}
    public PortAddress From {get;init;}
    public PortAddress To {get;internal set;}
    public int Leader {get;init;}
    public int Permission {get;init;}
    public string CallSign => Kind switch { FlightKind.Founding=>"晨帆",FlightKind.Supply=>"补给船",_=>"渡星" }+" "+Id+" 号";
    public FlightStage Stage {get;internal set;}
    public long Ordered {get;init;}
    public long Since {get;internal set;}
    public long Due {get;internal set;}
    public long Departed {get;internal set;}
    // R1.1 fixes this at liftoff. Omitting the zero value preserves the
    // exact V1.0 / R1.0 flight snapshots and annual digests.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long CruiseSeconds {get;internal set;}
    public long CoastAt {get;internal set;}
    public long CoastEnd {get;internal set;}
    public long Touched {get;internal set;}
    public long End {get;internal set;}
    public long NextMeal {get;internal set;}=long.MaxValue;
    public int Passengers {get;internal set;}
    public int LoadedFood {get;internal set;}
    public int LoadedParts {get;internal set;}
    public int SpentFood {get;internal set;}
    public int PortParts {get;internal set;}
    public int UsedParts {get;internal set;}
    public int StationParts {get;internal set;}
    public int SurveyParts {get;internal set;}
    public int BuiltParts {get;internal set;}
    public int DeliveredPeople {get;internal set;}
    public int DeliveredFood {get;internal set;}
    public int DeliveredParts {get;internal set;}
    public int LostFood {get;internal set;}
    public int Missed {get;internal set;}
    public int Deliveries {get;internal set;}
    public long ProbeAt {get;internal set;}
    public int LocalYield {get;internal set;}
    public int GroundCrew {get;internal set;}
    public string Why {get;internal set;}="";
    public string Leg=>Stage switch
    {
        FlightStage.Building=>"建发射场",FlightStage.Window=>"等待窗口",FlightStage.Ascent=>"升空",
        FlightStage.Orbit=>"近轨交会",FlightStage.Docked=>"空间站补给",FlightStage.Survey=>"前哨探测",
        FlightStage.Cruise=>Kind==FlightKind.Passage?"星际航行":"行星间飞行",
        FlightStage.Approach=>"进入轨道",FlightStage.Descent=>"着陆中",FlightStage.Camp=>"搭建营地",
        FlightStage.Unloading=>Kind==FlightKind.Founding?"营地过冬":"等待卸货",
        FlightStage.Received=>Kind==FlightKind.Founding?"建城":"已抵达",_=>"取消"
    };
    public int OnBoard=>Passengers-DeliveredPeople;
    public int Food=>LoadedFood-SpentFood-DeliveredFood-LostFood;
    public int Parts=>LoadedParts-UsedParts-StationParts-SurveyParts-BuiltParts-DeliveredParts;
    public bool Active=>Stage is not (FlightStage.Received or FlightStage.Cancelled);
    public bool Airborne=>Active && Departed>0 && Touched==0;
    public double Progress(long now)=>Due<=Since?1:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
    public double PassageAt(long now)=>CoastEnd<=CoastAt?0:Math.Clamp((now-CoastAt)/(double)(CoastEnd-CoastAt),0,1);
}

public sealed record FlightEntry(int Number,int Task,long At,FlightStage Stage,PortAddress AtPlace,
    int People,int Grain,int Parts,string Text);
public sealed record LaunchSite(PortAddress Base,long Started,long Ready,int Builders,int Cost)
{
    public bool Available(long now)=>now>=Ready;
    public double Progress(long now)=>Math.Clamp((now-Started)/(double)(Ready-Started),0,1);
}
public sealed record Landing(PortAddress Port,int Charter,int FirstShip,long Arrived,long Founded,
    long LastDelivery,int Supplies,int Food,int Parts,bool Independent=false,long LocalRule=0);

public sealed partial record CivSettings
{
    public static CivSettings Passage=>Partnership.Extend(World.ReleaseChapter,StoryMap.Passage) with
        {BayStock=192,RidgeStock=147,ValleyCapacity=1500};
    public static CivSettings Crossing=>Passage with {Scene=StoryMap.Crossing};
    public static CivSettings Constellation=>Passage with {Scene=StoryMap.Constellation};
}

public sealed partial class World
{
    public bool HasPassage=>Phase>=7;
    public bool IsDistant=>Scene is StoryMap.Crossing or StoryMap.Constellation;
    public bool IsDeparture=>Scene==StoryMap.Passage || IsDistant;
    public int SystemNumber {get;}
    private readonly List<World> _distant=[];
    public int SystemCount=>1+_distant.Count;
    /// <summary>远端世界仅供查看，时钟、操作和存档由母星系统一管理。</summary>
    public World Sector(int system)=>system==SystemNumber?this:
        SystemNumber==0 && system>0 && system<=_distant.Count?_distant[system-1]:
            throw new ArgumentOutOfRangeException(nameof(system));
    public IEnumerable<World> Sectors {get{yield return this;foreach(var sector in _distant)yield return sector;}}
    public int TotalDistricts=>SystemCount*36;
    public string SunName=>Bodies[0].Name;
    public PortAddress AddressOf(int town)
    {
        if(!Frontier || town<1 || town>Places.Count)throw new ArgumentOutOfRangeException(nameof(town));
        var p=_places[town-1];
        return new(SystemNumber,p.PlanetId,p.RegionId,town);
    }
    public FrontierPlace? ResolvePort(PortAddress key)
    {
        if(key.System!=SystemNumber)
            return SystemNumber==0 && key.System>0 && key.System<=_distant.Count?
                Sector(key.System).ResolvePort(key):null;
        var p=TradePlace(key.Town);
        return p!=null && p.PlanetId==key.Planet && p.RegionId==key.Region?p:null;
    }
    public string PortName(PortAddress key)
    {
        var system=Sector(key.System);
        return system.Bodies[key.Planet].Name+" · "+system.Regions(key.Planet)[key.Region].Name;
    }
    private readonly List<Flight> _fleet=[];
    private readonly List<FlightEntry> _logbook=[];
    private LaunchSite? _pad;
    private Landing? _township;
    private long _seekPassage=long.MaxValue;
    private bool _freightOpen=true,_listening=true;
    public bool Resupply=>_freightOpen;
    public bool Receiving=>_listening;
    public LaunchSite? Spaceport=>_pad;
    public Landing? Colony=>_township;
    private IReadOnlyList<Flight>? _fleetView;
    private IReadOnlyList<FlightEntry>? _logView;
    public IReadOnlyList<Flight> Fleet=>_fleetView??=_fleet.AsReadOnly();
    public IReadOnlyList<FlightEntry> Logbook=>_logView??=_logbook.AsReadOnly();
    public Flight? Mission(int id)=>id>=1 && id<=_fleet.Count?_fleet[id-1]:null;
    public int InFlightPopulation=>_fleet.Sum(f=>f.Airborne?f.OnBoard:0);
    public int LandingPopulation=>_fleet.Sum(f=>f.Active && f.Touched>0?f.OnBoard:0);
    public int PopulationAcrossStars=>Sectors.Sum(s=>s.Civilizations.Sum(c=>c.Population)+s.InFlightPopulation+s.LandingPopulation+(s.Haven?.TotalRiders??0)+(s.Ember?.Population??0));
    public int GroundSupport(int place)=>!HasPassage?0:_fleet.Where(f=>f.Active && f.From.Town==place).Sum(f=>f.GroundCrew)+(HasOrbital?WeatherCrew(place):0);
    public int FlightDemand=>_fleet.Count(f=>f.Departed>0);
    private void PreparePassage()
    {
        // The story starts after the first engineering programme. Both
        // otherwise identical branches have the same launch opportunity.
        if(SystemNumber!=0)
        {
            _bodies[0]=_bodies[0] with{Name=SystemNumber==1?"流萤":"长炬"};
            _bodies[1]=_bodies[1] with{Name=SystemNumber==1?"杏核":"沙轮"};
            _bodies[2]=_bodies[2] with{Name=SystemNumber==1?"泊洲":"青晷",Phase=SystemNumber==1?1.77:3.02};
            _bodies[3]=_bodies[3] with{Name=SystemNumber==1?"环霜":"松月"};
        }
        var home=Regions(2).ToArray();
        home[0]=home[0] with{Capacity=174,Water=.97,Offset=4,
            Name=SystemNumber switch{1=>"栖湖",2=>"溪塔",_=>"白湾"}};
        home[1]=home[1] with{Capacity=158,Water=.96,Offset=3,
            Name=SystemNumber switch{1=>"赤岭",2=>"蒲山",_=>"石脊"}};
        _regions[1]=Array.AsReadOnly(home);
        Civilizations=Array.AsReadOnly(Civilizations.Select(c=>c with{Name=home[c.Id].Name}).ToArray());
        var land=Regions(3).ToArray();
        land[0]=land[0] with{Capacity=26,Water=.45,Offset=4};
        _regions[2]=Array.AsReadOnly(land);
        var target=_bodies[3];
        double lead=Math.PI-Math.Tau*TransferDays(2,3)/target.PeriodDays;
        double phase=_bodies[2].Phase+lead+52*Math.Tau*(1/_bodies[2].PeriodDays-1/target.PeriodDays);
        _bodies[3]=target with{Atmosphere=11,Phase=phase};
    }
    private void BeginPassage()
    {
        if(IsDeparture && Seconds==0)
        {
            _stations[1]=new(2,0,0,Status:"Online",Invested:RelayCost,OwnerPaid:RelayCost,LaunchYear:1,
                Reason:"开局前已有中继站，每年仍需维护"){OwnerName=Civilizations[0].Name};
            if(SystemNumber!=0)return;
            if(IsDistant)
            {
                int targets=Scene==StoryMap.Constellation?2:1;
                for(int i=1;i<=targets;i++)
                    _distant.Add(new World(unchecked(Seed+i*73811),Settings,i));
                BeginStarMail();
                return;
            }
            OrderFlight(FlightKind.Founding,AddressOf(1),new(0,3,0,0));
        }
        else if(SystemNumber==0 && !Settings.Interstellar && !Geological)
            _seekPassage=Seconds+90*DaySeconds;
    }
    public bool WeatherLink {get;private set;}=true;
    public Preview? PreviewPort(PortControl line,bool open)
    {
        if(!HasPassage || SystemNumber!=0 || !Enum.IsDefined(line) || Geological ||
            line==PortControl.Freight && (IsDistant || _fleet.Count==0) ||
            line==PortControl.Receiver && !IsDistant && _fleet.Count==0)return null;
        if(line==PortControl.Weather)
        {
            if(!HasOrbital || WeatherSatellite is not {Retired:false} m || WeatherLink==open)return null;
            var port=m.Order.Source;
            return new Preview(_nextCommand,Seconds,port.Planet,WeatherLink?1:0,open?1:0,open?1:0)
                {Kind="Port",RegionId=port.Region,CivId=m.Order.BuilderCiv,Owner=_identity,Facility=(int)line,Amount=open?1:0};
        }
        bool current=line==PortControl.Freight?_freightOpen:_listening;
        if(open==current)return null;
        var home=_pad?.Base??AddressOf(1);
        return new Preview(_nextCommand,Seconds,home.Planet,current?1:0,open?1:0,open?1:0)
            {Kind="Port",RegionId=home.Region,CivId=ResolvePort(home)!.CivId,Owner=_identity,Facility=(int)line,Amount=open?1:0};
    }
    private void PassageCommand(Preview p)
    {
        if(p.Facility==(int)PortControl.Weather)
            WeatherLink=p.Amount==1;
        else if(p.Facility==(int)PortControl.Freight)
        {
            _freightOpen=p.Amount==1;
            if(_freightOpen && _township!=null)_seekPassage=Math.Min(_seekPassage,Seconds+DaySeconds);
        }
        else
        {
            _listening=p.Amount==1;
            if(_listening)Reconnect();
        }
    }
    private object FlightState(bool disk)=>new
    {
        SystemNumber,Plans=_fleet,History=_logbook,Pad=_pad,Colony=_township,Next=_seekPassage,Service=_stationSupply,
        Open=_freightOpen,Receiver=_listening,Letters=_signals,Delay=_nextBroadcast,Decisions=_accords,
        Systems=_distant.Select(s=>disk?s.Capture():(object)s.Digest()).ToArray()
    };
    private void WritePassage(BinaryWriter output)=>output.Write(JsonSerializer.Serialize(FlightState(false)));
}
