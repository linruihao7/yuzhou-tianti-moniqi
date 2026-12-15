namespace Cosmos.Core;

public enum StationSupply { Normal, Delayed, Stopped }
public enum StationPart { Core, Habitat, Laboratory, Telescope, Antenna, Dock, Greenhouse }
public enum StationStage { Empty, Stored, Extending, Aligning, Fastening, Testing, Online, Offline, Sealed }
public enum StationCargo { Module, Crew, Supply, Repair, Evacuation }
public enum StationPhase { Reserved, Loading, Outbound, Queued, Approach, Aligning, Locked, Unloading, Departing, Returning, Home, Cancelled }
public enum StationLocation { Home, Outbound, OnDuty, Returning }

public sealed record StationRelay(OrbitalId Id,RelayState Relay);
public sealed record StationBid(long At,int Town,int Score,int Wait,bool Approved,string Reason);
public sealed record StationEntry(int Id,int Previous,long At,StationPart Part,int TripId,string Text);
public sealed record StationOrder(int Id,PortAddress Source,int Office,long At,int Units,int Sections);
public sealed record StationService(int Id,long At,StationPart Part,int Worker,int Target,int Units);
public sealed record StationReport(int Number,PortAddress Receiver,int Target,double Range,bool Observed,bool Certified,
    long Measured,long Sent=0,long Due=0,long Received=0,long Decoded=0,string Failure="")
{
    public bool InTransit=>Sent>0&&Received==0&&Failure.Length==0;
}

public sealed class StationModule
{
    internal StationModule(StationPart part) { Part=part; }
    public StationPart Part {get;}
    public string Name=>Part switch
    {
        StationPart.Core=>"核心舱",StationPart.Habitat=>"生活舱",StationPart.Laboratory=>"实验室",
        StationPart.Telescope=>"望远镜",StationPart.Antenna=>"通信舱",StationPart.Dock=>"中转港",_=>"温室"
    };
    // Port 0 is the forward launch collar. The two +X taps have different Z offsets.
    public int Socket=>(int)Part;
    public string Axis=>Part switch
    {
        StationPart.Core=>"+Z",StationPart.Habitat=>"-X",StationPart.Telescope=>"+Y",
        StationPart.Antenna=>"-Y",StationPart.Dock=>"-Z",_=>"+X"
    };
    public int PressureZone=>(int)Part;
    public int OrderId {get;internal set;}
    public int TripId {get;internal set;}
    public StationStage Stage {get;internal set;}
    public long Since {get;internal set;}
    public long Due {get;internal set;}=long.MaxValue;
    public long InstalledAt {get;internal set;}
    public long OnlineAt {get;internal set;}
    public bool Installed=>InstalledAt>0;
    public bool Powered {get;internal set;}
    public bool Active=>Powered&&Stage==StationStage.Online&&!Damaged;
    public bool Disconnected {get;internal set;}
    public bool Damaged {get;internal set;}
    public int RepairCount {get;internal set;}
    public int Material {get;internal set;}
    public int Draw=>Active?Part==StationPart.Core?2:1:0;
    public int Heat=>Draw;
    public int Capacity=>!Active?0:Part switch {StationPart.Habitat=>2,StationPart.Dock=>6,_=>1};
    public int Output {get;internal set;}
    public double Progress(long now)=>Due<=Since||Due==long.MaxValue?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
}

public sealed class StationTrip
{
    internal StationTrip(int id,Manifest order,int orderId,StationCargo kind,StationPart part,int carry,int boards,int tools,int food,long window)
    {
        Id=id;Manifest=order;OrderId=orderId;Kind=kind;Part=part;Carry=carry;Boards=boards;Tools=tools;Food=food;
        Window=window;Since=order.Ordered;Due=order.Ordered+World.DaySeconds;
    }
    public int Id {get;}
    public Manifest Manifest {get;}
    public PortAddress Source=>Manifest.Source;
    public OrbitalId Vessel=>Manifest.Vessel;
    public int OrderId {get;}
    public StationCargo Kind {get;}
    public StationPart Part {get;}
    public int Carry {get;}
    public int Boards {get;}
    public int Tools {get;}
    public int Food {get;}
    public int Units=>Carry+Boards+Tools;
    public int Reserved=>Phase==StationPhase.Reserved?Units+Food:0;
    public int Cargo=>Phase is >=StationPhase.Loading and <=StationPhase.Unloading?Units+Food:0;
    public int Aboard {get;internal set;}
    public int PassengerId {get;internal set;}
    public long Window {get;internal set;}
    public long Since {get;internal set;}
    public long Due {get;internal set;}
    public long Launched {get;internal set;}
    public long LockedAt {get;internal set;}
    public long Delivered {get;internal set;}
    public long Returned {get;internal set;}
    public int Missed {get;internal set;}
    public int Berth {get;internal set;}=-1;
    public int LastBerth {get;internal set;}=-1;
    public StationPhase Phase {get;internal set;}
    public bool Active=>Phase is not (StationPhase.Home or StationPhase.Cancelled);
    public double Progress(long now)=>Due<=Since||Due==long.MaxValue?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
}

public sealed class StationWorker
{
    internal StationWorker(Resident p,StationPart part)
    {
        PersonId=p.Id;Worker=p.Worker;Home=p.Home;Name=p.Name;Part=part;
    }
    public int PersonId {get;}
    public int Worker {get;}
    public int Home {get;}
    public string Name {get;}
    public StationPart Part {get;internal set;}
    public int TripId {get;internal set;}
    public StationLocation Location {get;internal set;}
    public long Departed {get;internal set;}
    public long Started {get;internal set;}
    public long Returned {get;internal set;}
}

public sealed class OrbitalStation
{
    internal OrbitalStation(OrbitalId id,PortAddress partner,int owner,int ally,long at)
    {
        Id=id;Partner=partner;Owner=owner;Ally=ally;ProposedAt=at;
        Trips=Flights.AsReadOnly();Orders=Requests.AsReadOnly();Crew=Roster.AsReadOnly();Services=Results.AsReadOnly();Reports=Letters.AsReadOnly();
    }
    public OrbitalId Id {get;}
    public PortAddress Source=>Id.Builder;
    public PortAddress Partner {get;}
    public int Owner {get;}
    public int Style {get;internal init;}
    public int Ally {get;}
    public long ProposedAt {get;}
    public IReadOnlyList<StationModule> Modules {get;}=Array.AsReadOnly(Enum.GetValues<StationPart>().Select(k=>new StationModule(k)).ToArray());
    public StationModule Part(StationPart part)=>Modules[(int)part];
    internal readonly List<StationTrip> Flights=[];
    internal readonly List<StationOrder> Requests=[];
    internal readonly List<StationWorker> Roster=[];
    internal readonly List<StationService> Results=[];
    internal readonly List<StationReport> Letters=[];
    public IReadOnlyList<StationReport> Reports {get;}
    public long LastFix {get;internal set;}
    public long LastCertificate {get;internal set;}
    public IReadOnlyList<StationTrip> Trips {get;}
    public IReadOnlyList<StationOrder> Orders {get;}
    public IReadOnlyList<StationWorker> Crew {get;}
    public IReadOnlyList<StationService> Services {get;}
    public int OnDuty=>Roster.Count(p=>p.Location==StationLocation.OnDuty);
    public int InTransit=>Roster.Count(p=>p.Location is StationLocation.Outbound or StationLocation.Returning);
    public int Berths=>Part(StationPart.Core).Active?1+(Part(StationPart.Dock).Active?1:0):0;
    public int Beds=>Part(StationPart.Habitat).Capacity;
    public int Storage=>Part(StationPart.Dock).Capacity;
    public int Power=>Modules.Sum(m=>m.Draw);
    public int Heat=>Modules.Sum(m=>m.Heat);
    // Extended residential services use their own berths and life support.
    // Keep the original lab's crew, stores and repair ledger separately.
    internal HavenProgram? Extension {get;set;}
    public int Level=>Extension is {Level:>=4} h?h.Level:Berths==0?0:Beds==0||OnDuty==0||Food==0?1:
        Berths>=2&&Storage>0&&Modules.Any(m=>m.Part is StationPart.Laboratory or StationPart.Telescope&&m.Active)?3:2;
    public StationSupply Supply {get;internal set;}
    public int Food {get;internal set;}
    public int Spares {get;internal set;}
    public int Consumed {get;internal set;}
    public int UsedParts {get;internal set;}
    public int Stored=>Modules.Where(m=>!m.Installed).Sum(m=>m.Material);
    public int Installed=>Modules.Where(m=>m.Installed).Sum(m=>m.Material);
    public int Cost {get;internal set;}
    public int FoodCost {get;internal set;}
    public int OwnerPaid {get;internal set;}
    public int PartnerPaid=>Cost-OwnerPaid;
    public bool Conserving {get;internal set;}
    public bool Abandoned {get;internal set;}
    public long AbandonedAt {get;internal set;}
    public long OpenedAt=>Part(StationPart.Greenhouse).OnlineAt;
    public int Rotations {get;internal set;}
    public int Generated {get;internal set;}
    public int UsedPower {get;internal set;}
    public int Curtailed {get;internal set;}
    public int Battery {get;internal set;}
    public int Throughput {get;internal set;}
    public int Research {get;internal set;}
    public int Observations {get;internal set;}
    public int Signals {get;internal set;}
}
