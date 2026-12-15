namespace Cosmos.Core;

// Local addresses in one station's catchment. An address never changes when
// a settlement elects a council, changes occupation or loses its supplier.
// 0 = home port, 1 = station, 2 = moon, 3 = ice field. Negative locations
// indicate a passenger in transit (-1) or a closed life record (-2).
public enum HavenControl { Supply, Life, Water, Freight, Representation, Signal, Parts, Power, Prospect, Protection }
public enum HavenRole { Mother, Mine, Farm, Research, Transfer, Remote }
public enum HavenRoute { Home, Colony, Habitat, Automation, Energy, DeepSpace, Ecology }
public enum HavenTrip { Move, Commute, Freight, Evacuate, Return }
public enum HavenLeg { Reserved, Loading, Cruise, Queue, Approach, Locked, Unload, Arrived, Cancelled }
public enum HavenStage { Frame, Connecting, Trial, Online, Sealed }
public enum HavenPact { Appeal, Charter, Reconnect }
public sealed record HavenEntry(int Id,int Previous,long At,int Site,int Person,int Flight,string Kind,string Text);
public sealed record HavenScore(HavenRoute Route,int Score,string Reason);
public sealed record HavenChoice(long At,HavenRoute Route,int Wait,IReadOnlyList<HavenScore> Candidates,string Reason);
public sealed record HavenBalance(long At,int Opening,int Departures,int Births,int Deaths,int Returns,int Present,int InTransit);
public sealed record HavenRequest(long At,int Site,int Food,int Parts,int Available,int Freight,int Flight,string Reason);
public sealed record HavenLetter(int Id,HavenPact Pact,int From,int To,long Sent,long Due,int Contracts,
    string Text,long Received=0,long Adopted=0,string Failure="");
public sealed class HavenSite
{
    internal HavenSite(int id,int body,string name,int style,HavenRole role)
    {Id=id;Body=body;Name=name;Style=style;Role=role;}
    public int Id {get;}
    public int Body {get;}
    public string Name {get;}
    public int Style {get;}
    public HavenRole Role {get;internal set;}
    public int Population {get;internal set;}
    public int Residents {get;internal set;}
    public int Workers {get;internal set;}
    public int Food {get;internal set;}
    public int Parts {get;internal set;}
    public int Stores {get;internal set;}
    public bool Active=>Stores>0;
    public bool Mine {get;internal set;}
    public bool Farm {get;internal set;}
    public bool Lab {get;internal set;}
    public int Ore {get;internal set;}
    public int Samples {get;internal set;}
    public int Research {get;internal set;}
    public int Harvest {get;internal set;}
    public int Mined {get;internal set;}
    public int Consumed {get;internal set;}
    public int UsedParts {get;internal set;}
    public int Rations {get;internal set;}
    public int Shortage {get;internal set;}
    public int NeedFood {get;internal set;}
    public int NeedParts {get;internal set;}
    public int Waiting {get;internal set;}
    public string Reason {get;internal set;}="";
}

public sealed class HavenPerson
{
    internal HavenPerson(Resident p,int generation,int birthplace,long born)
    {
        Id=p.Id;Name=p.Name;Worker=p.Worker;Generation=generation;Father=p.Father;Mother=p.Mother;
        Partner=p.Partner;Home=Location=Birthplace=birthplace;Born=born;Origin=p.FirstHome;Lifetime=p.ExpectedLife;
    }
    public int Id {get;}
    public int Worker {get;}
    public string Name {get;}
    public int Origin {get;}
    public int Generation {get;}
    public int Father {get;}
    public int Mother {get;}
    public int Partner {get;internal set;}
    public int Birthplace {get;}
    public long Born {get;}
    public int Lifetime {get;}
    public long Died {get;internal set;}
    public bool Alive=>Died==0;
    public int Home {get;internal set;}
    public int Location {get;internal set;}
    public int Module {get;internal set;}
    public int Ticket {get;internal set;}
    public int PreviousHome {get;internal set;}
    public string Job {get;internal set;}="等候登船";
    public bool OnDuty {get;internal set;}
    public bool Waiting {get;internal set;}
    public int Meals {get;internal set;}
    public int Shifts {get;internal set;}
    public int Age(long now)=>(int)Math.Max(0,((Alive?now:Died)-Born)/World.YearSeconds);
}

// A component lot always points to the flight that actually unloaded it.
public sealed record HavenLot(int Flight,int Units);
public sealed class HavenModule
{
    internal HavenModule(int level,int style,long at,IReadOnlyList<HavenLot> lots)
    {Level=level;Style=style;StartedAt=Since=at;Lots=lots;}
    public long StartedAt {get;}
    public long OnlineAt {get;internal set;}
    public IReadOnlyList<HavenLot> Lots {get;}
    public int Id=>Level;
    public int Level {get;}
    public int Style {get;}
    public int Flight=>Lots[0].Flight;
    public int Units=>Lots.Sum(l=>l.Units);
    public long Since {get;internal set;}
    public long InstalledAt {get;internal set;}
    public HavenStage Stage {get;internal set;}
    public bool Active=>Stage==HavenStage.Online;
    public int Capacity=>Active?Level==4?5:Level==5?3:6:0;
    public int Occupants {get;internal set;}
    public int Repairs {get;internal set;}
}

public sealed class HavenCarrier
{
    internal HavenCarrier(int id,OrbitalId vessel,int port,int cost)
    {Id=id;Vessel=vessel;Port=port;Cost=cost;}
    public int Id {get;}
    public OrbitalId Vessel {get;}
    public int Cost {get;}
    public int Port {get;internal set;}
    public int Sorties {get;internal set;}
    public int Flight {get;internal set;}
}

public sealed class HavenFlight
{
    internal HavenFlight(int id,int ship,Manifest manifest,int from,int to,HavenTrip type,int person,int food,int parts,int price)
    {
        Id=id;Ship=ship;Manifest=manifest;From=from;To=to;Type=type;Person=person;Food=food;Parts=parts;
        Since=manifest.Ordered;Due=Since+World.DaySeconds;Freight=price;
    }
    public int Id {get;}
    public int Ship {get;}
    public Manifest Manifest {get;}
    public OrbitalId Vessel=>Manifest.Vessel;
    public int From {get;}
    public int To {get;}
    public int Person {get;}
    public int Food {get;}
    public int Parts {get;}
    public int Freight {get;}
    public IReadOnlyList<HavenLot> Lots {get;internal set;}=[];
    public HavenTrip Type {get;}
    public HavenLeg Leg {get;internal set;}
    public int Berth {get;internal set;}=-1;
    public long Ordered=>Manifest.Ordered;
    public long Since {get;internal set;}
    public long Due {get;internal set;}
    public long Departed {get;internal set;}
    public long Queued {get;internal set;}
    public long Locked {get;internal set;}
    public long Arrived {get;internal set;}
    public bool Active=>Leg is not (HavenLeg.Arrived or HavenLeg.Cancelled);
    public bool Loaded=>Active&&Leg>=HavenLeg.Loading;
    public double Progress(long now)=>Due<=Since||Due==long.MaxValue?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
}

public sealed class HavenProgram
{
    internal HavenProgram(OrbitalStation station,int style,string home,string moon,string ice,long start)
    {
        Id=station.Id;Owner=station.Owner;Style=style;Start=start;
        Sites=Array.AsReadOnly<HavenSite>([new(0,Source.Planet,home,station.Style,HavenRole.Mother){Stores=1},
            new(1,Source.Planet,"旋转城",station.Style,HavenRole.Transfer){Stores=1},
            new(2,4,moon,0,HavenRole.Remote),new(3,3,ice,2,HavenRole.Remote)]);
        People=Roster.AsReadOnly();Modules=Sections.AsReadOnly();Flights=Trips.AsReadOnly();
        History=Log.AsReadOnly();Choices=Council.AsReadOnly();Letters=Mail.AsReadOnly();Requests=Orders.AsReadOnly();
        Balances=Books.AsReadOnly();Traffic=Current.AsReadOnly();Ships=Fleet.AsReadOnly();
        Stock=Bin.AsReadOnly();Maintenance=Spent.AsReadOnly();
    }
    public OrbitalId Id {get;}
    public PortAddress Source=>Id.Builder;
    public int Owner {get;}
    public int Style {get;internal set;}
    public long Start {get;}
    public int Founder {get;internal set;}
    public int Mate {get;internal set;}
    public int Technician {get;internal set;}
    public int Farmer {get;internal set;}
    public long Established {get;internal set;}
    public int Repairs {get;internal set;}
    public int SuspendedFlight {get;internal set;}
    public int Installed {get;internal set;}
    public int ReserveFood=>Current.Where(t=>t.Leg==HavenLeg.Reserved).Sum(t=>t.Food);
    public int ReserveParts=>Current.Where(t=>t.Leg==HavenLeg.Reserved).Sum(t=>t.Parts);
    public int TotalRiders=>Roster.Count(p=>p.Alive&&p.Location!=0);
    public int Child {get;internal set;}
    public int Grandchild {get;internal set;}
    public int Level {get;internal set;}=3;
    public int Berths=>Level>=6?4:Level>=5?3:2;
    public int Population=>Sites[1].Population;
    public int Capacity=>Sections.Sum(m=>m.Capacity);
    public int OnDuty=>Sites[1].Workers;
    public int Parts=>Sites[1].Parts;
    public int Food=>Sites[1].Food;
    public int Active=>Current.Count;
    public bool Supply {get;internal set;}=true;
    public bool Life {get;internal set;}=true;
    public bool Water {get;internal set;}=true;
    public int Freight {get;internal set;}=2;
    public bool Representation {get;internal set;}
    public bool Signal {get;internal set;}=true;
    public bool SpareSupply {get;internal set;}=true;
    public bool Power {get;internal set;}=true;
    public bool Prospect {get;internal set;}
    public bool Protection {get;internal set;}
    public bool Autonomous {get;internal set;}
    public bool Cooperation {get;internal set;}=true;
    public bool DockActive=>Power&&Life&&Supply&&!MaintenanceDue&&OnDuty>0;
    public bool ExpansionPaused {get;internal set;}
    public bool MaintenanceDue {get;internal set;}
    public int Interruptions {get;internal set;}
    public int Unrepaired {get;internal set;}
    public int Waiting=>Roster.Count(p=>p.Waiting);
    public int InTransit=>Roster.Count(p=>p.Location==-1);
    public int Present=>Sites.Skip(1).Sum(s=>s.Population);
    public int Departures {get;internal set;}
    public int Returns {get;internal set;}
    public int Births {get;internal set;}
    public int Deaths {get;internal set;}
    public int ImportedFood {get;internal set;}
    public int ImportedParts {get;internal set;}
    public int Harvest=>Sites.Sum(s=>s.Harvest);
    public int Consumed=>Sites.Sum(s=>s.Consumed);
    public int UsedParts=>Sites.Sum(s=>s.UsedParts);
    public int FoodAccounted=>Sites.Sum(s=>s.Food)+Current.Where(t=>t.Loaded).Sum(t=>t.Food)+Consumed;
    public int PartsAccounted=>Sites.Sum(s=>s.Parts)+Current.Where(t=>t.Loaded).Sum(t=>t.Parts)+UsedParts;
    public int LocalParts=>Sites.Sum(s=>s.Mined);
    public int Generated {get;internal set;}
    public int Draw {get;internal set;}
    public int Battery {get;internal set;}
    public int Curtailed {get;internal set;}
    public HavenRoute Route {get;internal set;}
    public string Reason {get;internal set;}="";
    public long Review {get;internal set;}
    public int Cycle {get;internal set;}
    public IReadOnlyList<HavenSite> Sites {get;}
    public IReadOnlyList<HavenCarrier> Ships {get;}
    public IReadOnlyList<HavenLot> Stock {get;}
    public IReadOnlyList<HavenLot> Maintenance {get;}
    internal readonly List<HavenLot> Bin=[],Spent=[];
    internal readonly List<HavenCarrier> Fleet=[];
    public IReadOnlyList<HavenPerson> People {get;}
    public IReadOnlyList<HavenModule> Modules {get;}
    public IReadOnlyList<HavenFlight> Flights {get;}
    public IReadOnlyList<HavenFlight> Traffic {get;}
    public IReadOnlyList<HavenEntry> History {get;}
    public IReadOnlyList<HavenChoice> Choices {get;}
    public IReadOnlyList<HavenRequest> Requests {get;}
    public IReadOnlyList<HavenLetter> Letters {get;}
    public IReadOnlyList<HavenBalance> Balances {get;}
    public HavenPerson? Person(int id)=>Roster.FirstOrDefault(p=>p.Id==id);
    public HavenFlight? Flight(int id)=>id>0&&id<=Trips.Count?Trips[id-1]:null;
    internal readonly List<HavenPerson> Roster=[];
    internal readonly List<HavenModule> Sections=[];
    internal readonly List<HavenFlight> Trips=[],Current=[];
    internal readonly List<HavenEntry> Log=[];
    internal readonly List<HavenChoice> Council=[];
    internal readonly List<HavenLetter> Mail=[];
    internal readonly List<HavenRequest> Orders=[];
    internal readonly List<HavenBalance> Books=[];
}

public sealed partial class World
{
    public HavenProgram? Haven {get;private set;}
    public long NextHavenEvent {get;private set;}=long.MaxValue;
    public string HavenReason {get;private set;}="等待探冰档案和锻星补给船交付";
}
