using System.Text.Json.Serialization;

namespace Cosmos.Core;

// Policy 0 is the unprompted council. 1/2/3/4 request energy / migration / both / neither.
// Legacy 0 delegates to the return party. 1/2/3 protect / dismantle / repair.
public enum EmberControl { Policy, Shipping, Maintenance, Receiver, Partner, Signal, Recycling, Sunset, Blackout, Legacy }
public enum EmberLeg { Idle, Reserved, Loading, Launch, Cruise, Approach, Lock, Unload, Assemble, Trial, Return, Complete, Failed }
public enum EmberTrip { Scout, Relay, Ark, Freight, Return, Evacuate, Supply }
public enum EmberPlace { Dock, Ark, Colony, Return, Home, Lost }
public enum EmberPost { Survey, Charter, News, Contract, Order, Farewell, Receipt }
public sealed record EmberEntry(int Id,int Previous,long At,string Kind,string Text,int Asset=0,int Flight=0,int Person=0);
public sealed record EmberScore(int Policy,int Score,bool Eligible,string Reason);
public sealed record EmberChoice(long At,int Policy,int Decision,int Gap,int Capacity,int Ships,int Risk,int Cooperation,
    IReadOnlyList<EmberScore> Candidates,string Reason);
public sealed record EmberLot(int Id,long At,int Owner,PortAddress Source,int Units,string Kind,int Target,int Ship);
public sealed record EmberRepair(long At,int Index,int OldId,int NewId,int Batch,int Ship,int Recovered,int Waste)
{
    public int Owner {get;init;}
    public int Builder {get;init;}
    public int OriginalBatch {get;init;}
    public long Built {get;init;}
    public long Failed {get;init;}
}
public sealed record EmberAssembly(int Batch,int Unit,int Slot,int Ship,int Owner,int Trip,long Ordered,long Loaded,
    long Departed,long Locked,long Delivered,long Connected,long Returned);
public sealed record EmberMessage(int Id,EmberPost Kind,int From,int To,long Sent,long Due,long Expires,int Sender,
    string Text,long Arrived=0,long Received=0,long Decoded=0,long Adopted=0,string Failure="");
public sealed record EmberTrade(int Id,int Contract,int Flight,long Sent,long Received,int From,int To,int Units);
public sealed record EmberRecord(long At,int Year,int System,int Population,int Born,int Died,int Food,int Produced,
    int Use,int Stock,int Extraction,bool Signal,string Decision);
public sealed record EmberPower(long At,int Light,int Direction,int Shade,int Panels,int Online,int Input,int Conversion,
    int Opening,int Sent,int Stored,int Dumped,int Incoming,int Loss,int Used,int Rejected,int Heat);
public sealed record EmberEra(int Year,long At,int Light,int Shade,int Harvest,int Count,int Online,int Output,
    int Home,int Travellers,int Colony,int Births,int Deaths,int Reserve,int Received,string Reason);
public sealed record EmberTransfer(long At,int From,int To,int Person,int Flight,string Cause);
public sealed record EmberOperator(long At,int Dock,int Before,int After,string Reason);

public sealed class EmberCollector(int index,int id,int slots,long epoch,int owner,int builder,int batch,long at)
{
    public int Index {get;}=index;
    public int Id {get;internal set;}=id;
    public int Slots {get;}=slots;
    public int Sector=>Index/12;
    public int Plane=>Index/Slots;
    public double Radius=>2.4+Plane*.16;
    public double Inclination=>(Plane%2==0?1:-1)*(.04+Plane*.036);
    public long Epoch {get;}=epoch;
    public long Period=>(36+Plane*3)*World.DaySeconds;
    public double Phase(long now)=>Math.Tau*((now-Epoch)%Period)/Period;
    public double Angle(long now)=>Math.Tau*(Index%Slots)/Slots+Phase(now);
    public int Owner {get;internal set;}=owner;
    public int Builder {get;internal set;}=builder;
    public int Batch {get;internal set;}=batch;
    public long Started {get;internal set;}=at;
    public long Built {get;internal set;}
    public long Connected {get;internal set;}
    public long Failed {get;internal set;}
    public long Retired {get;internal set;}
    public long Scrapped {get;internal set;}
    public long ServiceDue {get;internal set;}=long.MaxValue;
    public int Repairs {get;internal set;}
    public bool Online=>Connected>0&&Failed==0&&Retired==0&&Scrapped==0;
}
public sealed class EmberBuilder(int index)
{
    public int Index {get;}=index;
    public int Id {get;internal set;}
    public int Target {get;internal set;}=-1;
    public int Batch {get;internal set;}
    public int Owner {get;internal set;}
    public int Cargo {get;internal set;}
    public int Trips {get;internal set;}
    public bool Repair {get;internal set;}
    public EmberLeg Leg {get;internal set;}
    public long Since {get;internal set;}
    public long Due {get;internal set;}=long.MaxValue;
    public long Remaining {get;internal set;}
    public long Retired {get;internal set;}
    public bool Active=>Leg is not (EmberLeg.Idle or EmberLeg.Failed or EmberLeg.Complete);
    public double Progress(long now)=>Remaining>0?Math.Clamp(1-Remaining/(double)(Remaining+HeldAt-Since),0,1):
        Due==long.MaxValue||Since>=Due?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
    public long HeldAt {get;internal set;}
    public long Ordered {get;internal set;}
    public long Loaded {get;internal set;}
    public long Departed {get;internal set;}
    public long Locked {get;internal set;}
    public long Delivered {get;internal set;}
}
public sealed class EmberFlight(int id,int ship,EmberTrip kind,int from,int to,int batch,int units,long at,long duration)
{
    public int Id {get;}=id;
    public int Ship {get;}=ship;
    public int Batch {get;}=batch;
    public EmberTrip Kind {get;}=kind;
    public int From {get;}=from;
    public int To {get;}=to;
    public int Units {get;}=units;
    public long Ordered {get;}=at;
    public long Duration {get;}=duration;
    public int Cargo {get;internal set;}
    public int Delivered {get;internal set;}
    public int Used {get;internal set;}
    public int Crew {get;internal set;}
    public int Passengers {get;internal set;}
    public int DeliveredPeople {get;internal set;}
    public int Births {get;internal set;}
    public int Deaths {get;internal set;}
    public int Food {get;internal set;}
    public int Consumed {get;internal set;}
    public int Produced {get;internal set;}
    public int Fuel {get;internal set;}
    public int Contract {get;internal set;}
    public int Berth {get;internal set;}=to;
    public EmberLeg Leg {get;internal set;}=EmberLeg.Reserved;
    public long Since {get;internal set;}=at;
    public long Due {get;internal set;}=at+3*World.DaySeconds;
    public long Loaded {get;internal set;}
    public long Departed {get;internal set;}
    public long Locked {get;internal set;}
    public long Arrived {get;internal set;}
    public long Failed {get;internal set;}
    public bool Active=>Leg is not (EmberLeg.Complete or EmberLeg.Failed);
    public double Progress(long now)=>Departed==0?0:Arrived>0?1:
        Math.Clamp(((Failed>0?Failed:now)-Departed)/(double)Duration,0,1);
}
public sealed class EmberRelay(int system)
{
    public int System {get;}=system;
    public int Id {get;internal set;}
    public int Charge {get;internal set;}
    public long Built {get;internal set;}
    public long Dark {get;internal set;}
    public bool Online=>Built>0&&Dark==0&&Charge>0;
}
public sealed class EmberDock(int id,int owner)
{
    public int Id {get;}=id;
    public int Builder {get;}=owner;
    public int Operator {get;internal set;}=owner;
    public int Family {get;internal set;}
    public int Batch {get;internal set;}
    public int Charge {get;internal set;}
    public int Pressure {get;internal set;}
    public int Wear {get;internal set;}
    public long Built {get;internal set;}
    public long Dark {get;internal set;}
    public long Found {get;internal set;}
    public long Approached {get;internal set;}
    public long Surveyed {get;internal set;}
    public long Protected {get;internal set;}
    public long Relit {get;internal set;}
    public long Scrapped {get;internal set;}
    public bool Online=>Built>0&&Charge>0&&Scrapped==0&&(Dark==0||Relit>Dark);
}
public sealed class EmberPerson(Resident person,long at,EmberPlace where)
{
    public int Id {get;}=person.Id;
    public int Family {get;}=person.Family;
    public int Generation {get;}=person.Generation;
    public int Father {get;}=person.Father;
    public int Mother {get;}=person.Mother;
    public int Origin {get;}=person.FirstHome;
    public int Lifetime {get;}=person.ExpectedLife;
    public string Name {get;}=person.Name;
    public long Born {get;}=at;
    public long Died {get;internal set;}
    public int Children {get;internal set;}
    public int Ticket {get;internal set;}
    public EmberPlace LastLocation {get;internal set;}=where;
    public long LastBirth {get;internal set;}
    public EmberPlace Birthplace {get;}=where;
    public EmberPlace Location {get;internal set;}=where;
    public bool Alive=>Died==0;
    public int Age(long now)=>(int)(Math.Max(0,(Alive?now:Died)-Born)/World.YearSeconds);
}
public sealed class EmberProgram
{
    internal EmberProgram(ForgeProgram forge,HavenProgram h,long at,int slots,int reserve)
    {
        Source=h.Source;Owner=h.Owner;Style=h.Style;Mine=forge.Mine;MineBody=forge.Body;MineName=forge.BodyName;
        Start=Last=at;Review=at+10*World.DaySeconds;Anniversary=at+World.YearSeconds;
        Slots=slots;InitialOre=Ore=reserve;
        Id=1_600_000_000+Source.System*1_000_000;Dock=new(Id+1,Owner);
        Collectors=Panels.AsReadOnly();Builders=Array.AsReadOnly<EmberBuilder>([new(0),new(1)]);
        Relays=Array.AsReadOnly<EmberRelay>([new(1),new(2)]);
        Assembly=Orders.AsReadOnly();
        History=Log.AsReadOnly();Choices=Council.AsReadOnly();Flights=Trips.AsReadOnly();People=Roster.AsReadOnly();
        Messages=Mail.AsReadOnly();Trades=Sales.AsReadOnly();Transfers=Moves.AsReadOnly();Operators=Tenure.AsReadOnly();
        Years=Books.AsReadOnly();Power=Grid.AsReadOnly();Lots=Depot.AsReadOnly();Repairs=Work.AsReadOnly();Local=Records.AsReadOnly();
    }
    public int Id {get;}
    public PortAddress Source {get;}
    public int Owner {get;}
    public int Style {get;}
    public int Mine {get;}
    public int MineBody {get;}
    public string MineName {get;}
    public int Slots {get;}
    public long Start {get;}
    public long Last {get;internal set;}
    public long Review {get;internal set;}
    public long Anniversary {get;internal set;}
    public long NextPower {get;internal set;}=long.MaxValue;
    public long NextWorks {get;internal set;}=long.MaxValue;
    public long NextService {get;internal set;}=long.MaxValue;
    public long NextRuin {get;internal set;}=long.MaxValue;
    public long NextContact {get;internal set;}=long.MaxValue;
    public long Offline {get;internal set;}
    public long Reconnected {get;internal set;}
    public long Founded {get;internal set;}
    public long Extinct {get;internal set;}
    public long Evacuation {get;internal set;}
    public long Interrupted {get;internal set;}
    public long Surveyed {get;internal set;}
    public long Chartered {get;internal set;}
    public long Known {get;internal set;}
    public long FirstPower {get;internal set;}
    public long FirstFailure {get;internal set;}
    public long FirstRepair {get;internal set;}
    public long ThirdContact {get;internal set;}
    public int Policy {get;internal set;}
    public int Decision {get;internal set;}
    public int Legacy {get;internal set;}
    public int YearsElapsed=>Books.Count;
    public bool Shipping {get;internal set;}=true;
    public bool Receiver {get;internal set;}=true;
    public bool Maintenance {get;internal set;}=true;
    public bool Partner {get;internal set;}=true;
    public bool Signal {get;internal set;}=true;
    public bool Recycling {get;internal set;}=true;
    public bool Sunset {get;internal set;}
    public bool Blackout {get;internal set;}
    public bool Stress {get;internal set;}
    public bool Joint {get;internal set;}
    public int Ally {get;internal set;}=-1;
    public int InitialOre {get;}
    public int Ore {get;internal set;}
    public int Extracted=>InitialOre-Ore;
    public int Stock {get;internal set;}
    public int Imported {get;internal set;}
    public int Donated {get;internal set;}
    public int Recovered {get;internal set;}
    public int Waste {get;internal set;}
    public int Hulls {get;internal set;}
    public int Installed {get;internal set;}
    public int Reserved {get;internal set;}
    public int Online {get;internal set;}
    public int Light {get;internal set;}=1000;
    public int Shade {get;internal set;}
    public int Output {get;internal set;}
    public int InTransit {get;internal set;}
    public int Battery {get;internal set;}
    public int Harvest {get;internal set;}
    public int Received {get;internal set;}
    public int Departures {get;internal set;}
    public int Births {get;internal set;}
    public int Deaths {get;internal set;}
    public int Home=>Count(EmberPlace.Dock);
    public int Travellers=>Count(EmberPlace.Ark)+Count(EmberPlace.Return);
    public int Colony=>Count(EmberPlace.Colony);
    public int Settled=>Count(EmberPlace.Home);
    public int Population=>Departures+Births-Deaths;
    public int Count(EmberPlace place)=>Living.Count(a=>a.Location==place);
    public int Food {get;internal set;}
    public int ArkFood {get;internal set;}
    public int ArkParts {get;internal set;}
    public int ArkWear {get;internal set;}
    public int Faults {get;internal set;}
    public int ColonyFood {get;internal set;}
    public int ColonyStock {get;internal set;}
    public int ColonyOre {get;internal set;}
    public int ColonyOffice=>Id+22;
    public int CharterOffice=>Id+21;
    public int Pioneer {get;internal set;}
    public int Heir {get;internal set;}
    public int Returnee {get;internal set;}
    public int Salvage {get;internal set;}
    public int ColonyMined {get;internal set;}
    public int ColonyReserved {get;internal set;}
    public int Propellant {get;internal set;}
    public int CargoUsed {get;internal set;}
    public int ColonyFirstOre {get;internal set;}
    public int Lost=>Trips.Where(t=>t.Failed!=0).Sum(t=>t.Cargo);
    public int ReturnedCargo {get;internal set;}
    public int DockCost {get;internal set;}
    public int AllyStock {get;internal set;}
    public int NextUnit {get;internal set;}
    public int LocalCapacity {get;internal set;}
    public int ColonyHarvest {get;internal set;}
    public int LastExtraction {get;internal set;}
    public long NextMail {get;internal set;}=long.MaxValue;
    public long ReceivedFarewell {get;internal set;}
    public long Commissioned {get;internal set;}
    public int Contract {get;internal set;}
    public string DestinationName {get;internal set;}="";
    public int FirstKnownPopulation=>Known==0?-1:SurveyPopulation;
    public int RouteDays {get;internal set;}
    public long LastReport {get;internal set;}
    public int LaterHousing {get;internal set;}
    public int TotalFood {get;internal set;}
    public int Consumed {get;internal set;}
    public int SurveyPopulation {get;internal set;}
    public int LandingCapacity=>LocalCapacity+LaterHousing;
    public int ThirdPopulation {get;internal set;}
    public int JointUnits=>Panels.Count(c=>c.Owner==Ally);
    public int ReceivedMessages=>Mail.Count(m=>m.Received>0);
    public int ActiveGeneration=>Living.Select(a=>a.Generation).DefaultIfEmpty(0).Max();
    public bool Ordered {get;internal set;}
    public int MineLayer=>Mine*10+7;
    public PortAddress Destination {get;internal set;}
    public PortAddress Third {get;internal set;}
    public int MaterialInput=>Imported+Extracted+ColonyMined;
    public int MaterialAccounted=>Stock+Hulls+Installed+Waste+DockCost+CargoUsed+Propellant+ColonyStock+ReturnedCargo+
        Builders.Sum(b=>b.Cargo)+Flights.Sum(f=>f.Cargo+f.Fuel);
    public int FlightPassengers=>Travellers;
    public int ActivePanels=>Online;
    public long NextBoundary=>Math.Min(Review,Anniversary);
    public string Reason {get;internal set;}="";
    public EmberDock Dock {get;}
    public EmberFlight? Scout {get;internal set;}
    public EmberFlight? ThirdScout {get;internal set;}
    public EmberFlight? Ark {get;internal set;}
    public EmberFlight? Freighter {get;internal set;}
    public EmberFlight? Return {get;internal set;}
    public EmberFlight? Evacuees {get;internal set;}
    public IReadOnlyList<EmberBuilder> Builders {get;}
    public IReadOnlyList<EmberRelay> Relays {get;}
    [JsonIgnore] public IReadOnlyList<EmberAssembly> Assembly {get;}
    [JsonIgnore] public IReadOnlyList<EmberCollector> Collectors {get;}
    [JsonIgnore] public IReadOnlyList<EmberFlight> Flights {get;}
    [JsonIgnore] public IReadOnlyList<EmberPerson> People {get;}
    [JsonIgnore] public IReadOnlyList<EmberMessage> Messages {get;}
    [JsonIgnore] public IReadOnlyList<EmberEntry> History {get;}
    [JsonIgnore] public IReadOnlyList<EmberChoice> Choices {get;}
    [JsonIgnore] public IReadOnlyList<EmberLot> Lots {get;}
    [JsonIgnore] public IReadOnlyList<EmberRepair> Repairs {get;}
    [JsonIgnore] public IReadOnlyList<EmberPower> Power {get;}
    [JsonIgnore] public IReadOnlyList<EmberRecord> Local {get;}
    [JsonIgnore] public IReadOnlyList<EmberEra> Years {get;}
    [JsonIgnore] public IReadOnlyList<EmberTrade> Trades {get;}
    [JsonIgnore] public IReadOnlyList<EmberTransfer> Transfers {get;}
    [JsonIgnore] public IReadOnlyList<EmberOperator> Operators {get;}
    internal readonly List<EmberAssembly> Orders=[];
    internal readonly List<EmberCollector> Panels=[];
    internal readonly List<EmberPerson> Living=[];
    internal readonly List<EmberPerson> Gone=[];
    internal byte[]? CollectorHash;
    internal readonly List<EmberFlight> Trips=[],Traffic=[];
    internal readonly List<EmberPerson> Roster=[];
    internal readonly List<EmberMessage> Mail=[];
    internal readonly List<EmberEntry> Log=[];
    internal readonly List<EmberChoice> Council=[];
    internal readonly List<EmberLot> Depot=[];
    internal readonly List<EmberRepair> Work=[];
    internal readonly List<EmberPower> Grid=[];
    internal readonly List<EmberRecord> Records=[];
    internal readonly List<EmberEra> Books=[];
    internal readonly List<EmberTrade> Sales=[];
    internal readonly List<EmberTransfer> Moves=[];
    internal readonly List<EmberOperator> Tenure=[];
}
public sealed partial class World
{
    public EmberProgram? Ember {get;private set;}
    public long NextEmberEvent {get;private set;}=long.MaxValue;
    public string EmberReason {get;private set;}="等待旋城、冶炼厂和湖岸联合勘探";
}
