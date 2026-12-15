using System.Text.Json.Serialization;

namespace Cosmos.Core;

// The scenario instruction chooses a proposal before allocation. It never
// mutates an existing ore seam, flight, vessel or construction contract.
public enum ForgeScenario { Ore, Depleted, Silver, Elevator, Busy }
public enum ForgeControl { Scenario, Power, Eclipse, Shipping, Demand, Warehouse, Engine, Maintenance, Elevator, Fuel }
public enum ForgePhase
{
    Planned, Reserved, Launch, Installing, Mining, Haul, Storage, Smelting, Parts, Keel, Hull,
    Engine, Payload, Inspection, Trial, Delivery, Complete, Exhausted, Cancelled
}
public enum ForgeLeg { Idle, Loading, Climbing, Transfer, Cruise, Queue, Approach, Lock, Unload, Depart, Return, Service }
public enum ForgeLocation { Seam, Bin, Lift, Platform, Ship, Warehouse, Furnace, Metal, Parts, Hull, Descent, Ground, Cancelled }
public sealed record ForgeEntry(int Id,int Previous,long At,ForgePhase Phase,int Batch,int Ship,string Text);
public sealed record ForgeBid(long At,int Town,int Demand,int Stock,int Score,int Wait,bool Approved,string Reason);
public sealed record ForgePiece(int Id,int Batch,int Mass,int Stage,long At,OrbitalId Hull,string Name);
public sealed record ForgeFill(long At,int Ship,int Batch,int Before,int After,int TankBefore,int TankAfter);
public sealed record ForgeModule(int Id,int Berth,long InstalledAt,bool Active,int Batch=0,int Received=0);
public sealed record ForgeShift(int Id,int Rig,int Batch,long At,int Extracted,int Spoil);

public sealed class ForgeBatch
{
    internal ForgeBatch(int id,int mine,int owner,int request,int allocation,long at)
    {Id=id;Mine=mine;Owner=owner;Requested=request;Mass=allocation;Ordered=at;}
    public int Id {get;}
    public int Mine {get;}
    public int Owner {get;}
    public int Requested {get;}
    public int Mass {get;}
    public long Ordered {get;}
    public int Extracted {get;internal set;}
    public int Ship {get;internal set;}
    public int Trip {get;internal set;}
    public int Returns {get;internal set;}
    public long Mined {get;internal set;}
    public long Window {get;internal set;}
    public long Loaded {get;internal set;}
    public long Transferred {get;internal set;}
    public long Arrived {get;internal set;}
    public long Locked {get;internal set;}
    public long Delivered {get;internal set;}
    public long Refined {get;internal set;}
    public long Returned {get;internal set;}
    public int Metal {get;internal set;}
    public int Tailings {get;internal set;}
    public int Parts {get;internal set;}
    public int Installed {get;internal set;}
    public int Descent {get;internal set;}
    public int Ground {get;internal set;}
    public int Reserved {get;internal set;}
    public int Assay=>Extracted*60/100;
    public long FurnaceAt {get;internal set;}
    public int SmeltSteps {get;internal set;}
    public long DropAt {get;internal set;}
    public ForgeLocation Location {get;internal set;}
    public int Bin=>Location is ForgeLocation.Bin or ForgeLocation.Seam or ForgeLocation.Cancelled?Extracted:0;
    public int Transit=>Location is ForgeLocation.Lift or ForgeLocation.Ship?Extracted:0;
    public int Stored=>Location==ForgeLocation.Warehouse?Extracted:0;
    public int Work=>Location==ForgeLocation.Furnace?Extracted:0;
    public int Platform=>Location==ForgeLocation.Platform?Extracted:0;
    public int Accounted=>Bin+Transit+Stored+Work+Platform+Metal+Tailings+Parts+Installed+Descent+Ground;
}

public sealed class ForgeShip
{
    internal ForgeShip(int id,OrbitalId vessel,long at){Id=id;Vessel=vessel;Since=at;}
    public int Id {get;}
    public OrbitalId Vessel {get;}
    public int Berth {get;internal set;}=-1;
    public int LastBerth {get;internal set;}=-1;
    public int Batch {get;internal set;}
    public int Cargo {get;internal set;}
    public int Fuel {get;internal set;}
    public int Used {get;internal set;}
    public int Trips {get;internal set;}
    public int Repairs {get;internal set;}
    public ForgeLeg Leg {get;internal set;}
    public long Since {get;internal set;}
    public long Due {get;internal set;}=long.MaxValue;
    public long Queued {get;internal set;}
    public long RejectedAt {get;internal set;}
    public long HeldAt {get;internal set;}
    public long Remaining {get;internal set;}
    public double Frozen {get;internal set;}
    public bool Active=>Leg is not (ForgeLeg.Idle or ForgeLeg.Service);
    public double Progress(long now)=>HeldAt>0?Frozen:Due==long.MaxValue||Due<=Since?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
}

public sealed class ForgeProgram
{
    internal ForgeProgram(Manifest order,int style,int seam,int demand)
    {
        Order=order;Style=style;RichSeam=seam;Need=demand;Since=Start;Due=Start+World.DaySeconds;
        History=Log.AsReadOnly();Ships=Fleet.AsReadOnly();Modules=Sections.AsReadOnly();
        Batches=Lots.AsReadOnly();Pieces=Fittings.AsReadOnly();Fills=Services.AsReadOnly();
        Excavation=ShiftsLog.AsReadOnly();
    }
    public Manifest Order {get;}
    public PortAddress Source=>Order.Source;
    public int Owner=>Order.BuilderCiv;
    public int Style {get;}
    public int Need {get;}
    public int RichSeam {get;}
    public OrbitalId Hull=>Order.Vessel;
    public ForgeScenario Scenario {get;internal set;}
    public bool Silver=>Scenario is ForgeScenario.Silver or ForgeScenario.Elevator;
    public bool Busy=>Scenario==ForgeScenario.Busy;
    public int Body=>Silver?4:5;
    public string BodyName=>Silver?"碎银":"灰帆";
    public int Mine=>Body*100+(Scenario==ForgeScenario.Depleted?2:Busy?3:1);
    public string Composition=>"铁镍矿 · 金属品位 60%";
    public int Survey {get;internal set;}
    public int Deposit=>Scenario==ForgeScenario.Depleted?10:Busy?340:RichSeam;
    public int Ore=>Deposit-Extracted;
    public int Pit=>Extracted==0?0:Math.Min(4,1+Extracted*4/Deposit);
    public int Extracted {get;internal set;}
    public int Shifts {get;internal set;}
    public int Spoil {get;internal set;}
    public int Cover=>InitialCover-Spoil;
    public int InitialCover=>(Deposit+1)/2;
    public int Bin=>Lots.Sum(b=>b.Bin);
    public int BinCapacity=>Busy?320:10;
    public int Platform=>Lots.Sum(b=>b.Platform);
    public int Transit=>Lots.Sum(b=>b.Transit);
    public int Stored=>Lots.Sum(b=>b.Stored);
    public int Reserved=>Lots.Sum(b=>b.Reserved);
    public int Capacity=>Busy?320:10;
    public int Work=>Lots.Sum(b=>b.Work);
    public int Tailings=>Lots.Sum(b=>b.Tailings);
    public int Metal=>Lots.Sum(b=>b.Metal);
    public int Parts=>Lots.Sum(b=>b.Parts);
    public int Product=>Lots.Sum(b=>b.Installed);
    public int Descent=>Lots.Sum(b=>b.Descent);
    public int Ground=>Lots.Sum(b=>b.Ground);
    public int Accounted=>Ore+Lots.Sum(b=>b.Accounted);
    public int Installed {get;internal set;}
    public int Cost {get;internal set;}
    public int Kits=>Cost==0?0:Cost-FeedLots-1;
    public int FeedLots=>(Busy?8:1)+ExtraDrums;
    // Keep exceptional replenishment out of snapshots of unaffected runs.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int ExtraDrums {get;internal set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int IncomingDrums {get;internal set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int FeedManifest {get;internal set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long FeedDue {get;internal set;}
    public int LaunchCost=>Cost==0||Phase<ForgePhase.Launch?0:1;
    public int ConstructionReserve=>Phase==ForgePhase.Reserved?Cost:0;
    public int ConstructionTransit=>Phase==ForgePhase.Launch?Cost-LaunchCost:IncomingDrums;
    public int InstalledKits=>Installed*Kits/4;
    public int AssemblyStore=>Phase>=ForgePhase.Installing?Kits-InstalledKits:0;
    public int FuelStock=>Cost>0&&Phase>=ForgePhase.Installing?FeedLots-IncomingDrums:0;
    public int Trials {get;internal set;}
    public int Fabrication {get;internal set;}
    public bool Shadow {get;internal set;}
    public bool Reordered {get;internal set;}
    public long RegisteredAt {get;internal set;}
    public int Carry {get;internal set;}
    public int Boards {get;internal set;}
    public int Tools=>Cost-Carry-Boards;
    public int Build {get;internal set;}
    public bool Trial=>Phase==ForgePhase.Trial;
    public bool Finished=>Phase>=ForgePhase.Complete;
    public int Berths=>Busy?8:1;
    public int Queue=>Fleet.Count(s=>s.Leg==ForgeLeg.Queue);
    public int Active=>Fleet.Count(s=>s.Active);
    public bool Mining {get;internal set;}
    public bool Evacuated {get;internal set;}
    public long ClosedAt {get;internal set;}
    public bool Power {get;internal set;}=true;
    public bool Eclipse {get;internal set;}
    public bool Powered {get;internal set;}
    public bool Shipping {get;internal set;}=true;
    public bool Demand {get;internal set;}=true;
    public bool Warehouse {get;internal set;}=true;
    public bool Engine {get;internal set;}=true;
    public bool Maintenance {get;internal set;}
    public bool Fuel {get;internal set;}=true;
    public bool ElevatorRequested {get;internal set;}
    public bool Elevator {get;internal set;}
    public string LiftReason {get;internal set;}="";
    public double Climber=>LiftSteps/4.0;
    public int LiftSteps {get;internal set;}
    public ForgeLiftSite Site {get;internal set;}=new(0,0,false,false);
    public int LiftCargo=>Lots.Where(b=>b.Location==ForgeLocation.Lift).Sum(b=>b.Extracted);
    public int Feed {get;internal set;}
    public int InitialFeed {get;internal set;}
    public int Produced {get;internal set;}
    public int Tank {get;internal set;}
    public int FuelUsed=>Fleet.Sum(s=>s.Used);
    public int Generated {get;internal set;}
    public int Draw {get;internal set;}
    public int Curtailed {get;internal set;}
    public int Battery {get;internal set;}
    public int Heat {get;internal set;}
    public int HeatOutput {get;internal set;}
    public int Radiated {get;internal set;}
    public long Start=>Order.Ordered;
    public long Since {get;internal set;}
    public long Due {get;internal set;}
    public long TrialAt {get;internal set;}
    public long CompletedAt {get;internal set;}
    public ForgePhase Phase {get;internal set;}
    public string Reason {get;internal set;}="";
    public double Progress(long now)=>Due==long.MaxValue||Due<=Since?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
    public IReadOnlyList<ForgeEntry> History {get;}
    public IReadOnlyList<ForgeBatch> Batches {get;}
    public IReadOnlyList<ForgePiece> Pieces {get;}
    public IReadOnlyList<ForgeFill> Fills {get;}
    public IReadOnlyList<ForgeShip> Ships {get;}
    public IReadOnlyList<ForgeModule> Modules {get;}
    public IReadOnlyList<ForgeShift> Excavation {get;}
    internal readonly List<ForgeShift> ShiftsLog=[];
    public ForgeBatch? Trace(int id)=>Lots.FirstOrDefault(b=>b.Id==id);
    internal readonly List<ForgeEntry> Log=[];
    internal readonly List<ForgeBatch> Lots=[];
    internal readonly List<ForgePiece> Fittings=[];
    internal readonly List<ForgeFill> Services=[];
    internal readonly List<ForgeShip> Fleet=[];
    internal readonly List<ForgeModule> Sections=[];
}

public sealed partial class World
{
    public ForgeProgram? Forge {get;private set;}
    public long NextForgeEvent {get;private set;}=long.MaxValue;
    public string ForgeReason {get;private set;}="等待探冰报告、地表订单和合港站交接";
    private readonly List<ForgeBid> _forgeBids=[];
    public IReadOnlyList<ForgeBid> ForgeBids=>_forgeBids.AsReadOnly();
}
