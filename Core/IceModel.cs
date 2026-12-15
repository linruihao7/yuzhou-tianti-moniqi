namespace Cosmos.Core;

// Commands are recorded in the root timeline. Mission, fuel, window, risk and life
// belong to the proposal. Landing and rover policies are read by the lander.
public enum IceControl { Relay, Share, Power, Landing, Mission, Fuel, Window, Risk, Life, Rover }
public enum IceKind { Flyby, Orbit, Landing, Sample, Crew }
public enum IcePhase
{
    Planned, Reserved, Loading, Outbound, Capture, Mapping, Release, Descent, Landed, Deploy,
    Traverse, Sampling, Retrace, Unload, Ascent, Dock, ReturnWindow, Returning, Lab, Complete,
    Wreck, Stranded, Cancelled
}
public enum IceSource { Flyby, Orbiter, Relay, Lander, Rover, Core }
public sealed record IceEntry(int Id,int Previous,long At,IcePhase Phase,OrbitalId Object,string Text);
public sealed record IceBid(long At,IceKind? Kind,int Target,int Fuel,int Cost,int Score,bool Chosen,string Reason);
public sealed record IcePoint(double X,double Z);
public sealed record IceSite(int Site,int Region,string Name,int Supply,int Water,int Ore,int Slope);
public sealed record IceScan(int Pass,long At,int Site,int Region,IceSource Source,int Cell,bool Success,string Reason);
public sealed record IceReport(int Id,int Receiver,int Site,int Region,IceSource Source,int Water,int Ore,int Slope,
    int Error,long Measured,long Expires,long Next,long Sent=0,long Due=0,long Received=0,long Decoded=0,
    long Adopted=0,int Attempts=0,string Failure="")
{
    public int Cell=>Region;
    public double Distance {get;init;}
    public bool InTransit=>Sent>0&&Received==0&&Failure.Length==0;
    public bool Valid(long now)=>Decoded>0&&Decoded<=now&&now<Expires&&Failure.Length==0;
    public int Low=>Math.Max(0,Water-Error);
    public int High=>Math.Min(100,Water+Error);
}
public sealed record IceDecision(long At,int Civ,int Site,int Near,int Far,int ReportId,string Reason);
public sealed record IceLeg(long At,IcePoint Point,int Battery,string Reason);
public sealed record IceCrew(int PersonId,int Worker,int Family,string Name,int Home,long Departed=0,long Duty=0,long Returned=0);

public sealed class IceMission
{
    private readonly World _world;
    internal IceMission(World world,Manifest order,int partner,long at)
    {
        _world=world;Order=order;Ally=partner;Since=at;Due=at+World.DaySeconds;
        Bids=Offers.AsReadOnly();History=Log.AsReadOnly();Scans=Passes.AsReadOnly();
        Reports=Mail.AsReadOnly();Decisions=Choices.AsReadOnly();Route=Track.AsReadOnly();
    }
    public Manifest Order {get;}
    public int Owner=>Order.BuilderCiv;
    public int Ally {get;}
    public PortAddress Source=>Order.Source;
    public OrbitalId Mother=>Order.Vessel;
    public OrbitalId Probe=>Order.Part(OrbitalPart.IceProbe);
    public OrbitalId Lander=>Order.Part(OrbitalPart.Lander);
    public OrbitalId Rover=>Order.Part(OrbitalPart.Rover);
    public OrbitalId Capsule=>Order.Part(OrbitalPart.Capsule);
    public IceKind Kind {get;internal set;}=IceKind.Landing;
    public IcePhase Phase {get;internal set;}
    public int Target {get;internal set;}=3;
    public string TargetName=>Target==5?"灰帆":_world.Bodies[Target].Name;
    public int Site {get;internal set;}=1;
    public int Region=>Sites[Site].Region;
    public double Longitude=>Target==5?.25:Site==1?1.2:-.55;
    public int Landing {get;internal set;}
    public double LandingX=>Landing==1||IceTerrain.Supported(6,0)?6:0;
    public int RoverPolicy {get;internal set;}
    public bool Relay {get;internal set;}=true;
    public bool Shared {get;internal set;}
    public bool Powered {get;internal set;}=true;
    public int Fuel {get;internal set;}=12;
    public int Window {get;internal set;}
    public int Risk {get;internal set;}=12;
    public int Life {get;internal set;}=240;
    public int FuelUsed {get;internal set;}
    public int LifeUsed {get;internal set;}
    public int Battery {get;internal set;}
    public int Generated {get;internal set;}
    public int Draw {get;internal set;}
    public int Curtailed {get;internal set;}
    public long Since {get;internal set;}
    public long Due {get;internal set;}
    public long Start=>Order.Ordered;
    public long Launched {get;internal set;}
    public long Arrived {get;internal set;}
    public long Split {get;internal set;}
    public long Released {get;internal set;}
    public long WreckedAt {get;internal set;}
    public long Landed {get;internal set;}
    public long DeployedAt {get;internal set;}
    public long Sampled {get;internal set;}
    public long SealedAt {get;internal set;}
    public long Docked {get;internal set;}
    public long ReturnWindow {get;internal set;}
    public long Returned {get;internal set;}
    public long Researched {get;internal set;}
    public bool Separated=>Split>0;
    public bool Deployed=>DeployedAt>0;
    public bool Sealed=>SealedAt>0;
    public bool Finished=>Phase>=IcePhase.Complete;
    public int Cost {get;internal set;}
    public int Carry {get;internal set;}
    public int Boards {get;internal set;}
    public int Tools=>Cost-Carry-Boards;
    public int Food {get;internal set;}
    public int Reserved=>Phase==IcePhase.Reserved?Cost:0;
    public int Loaded=>Phase==IcePhase.Loading?Cost:0;
    // One construction unit is the expended boost stage. The probe and
    // landing pallet leave the ship independently. Sealed ore has its own
    // gram ledger and is never added to the structural component count.
    public int Expended=>Launched>0?1:0;
    public int AboardMother=>Launched==0?0:Cost-Expended-(Separated?1:0)-(Released>0?4:0)+(Docked>0?1:0);
    public int FreeProbe=>Separated?1:0;
    public int LandingAssembly=>Released==0||WreckedAt>0?0:4-(CapsuleFree>0||Docked>0?1:0);
    public int CapsuleFree=>Phase is IcePhase.Ascent or IcePhase.Dock?1:0;
    public int Wreckage=>WreckedAt>0?4:0;
    public int ConsumedFood=>Math.Min(Food,(LifeUsed+119)/120);
    public int Deposit {get;internal set;}
    public int Remaining {get;internal set;}
    public int OnRover {get;internal set;}
    public int InCapsule {get;internal set;}
    public int Laboratory {get;internal set;}
    public int Capacity=>4;
    public int GuideId {get;internal set;}
    public IceCrew? Crew {get;internal set;}
    public int Coverage=>Passes.Where(s=>s.Success).Select(s=>s.Cell).Distinct().Count();
    public int ScanCount {get;internal set;}
    public int StepIndex {get;internal set;}
    public bool WaitingSun {get;internal set;}
    public long FlightSeconds {get;internal set;}
    public string Reason {get;internal set;}="";
    public IReadOnlyList<IceSite> Sites {get;internal set;}=[];
    public IReadOnlyList<IceBid> Bids {get;}
    public IReadOnlyList<IceEntry> History {get;}
    public IReadOnlyList<IceScan> Scans {get;}
    public IReadOnlyList<IceReport> Reports {get;}
    public IReadOnlyList<IceDecision> Decisions {get;}
    public IReadOnlyList<IceLeg> Route {get;}
    internal readonly List<IceEntry> Log=[];
    internal readonly List<IceBid> Offers=[];
    internal readonly List<IceScan> Passes=[];
    internal readonly List<IceReport> Mail=[];
    internal readonly List<IceDecision> Choices=[];
    internal readonly List<IceLeg> Track=[];
    public IceDecision Decision(int civ)=>Choices.Last(c=>c.Civ==civ);
    public IceReport? KnownRegion(int civ,int region,long now)=>Mail.Where(r=>r.Receiver==civ&&r.Site!=2&&r.Region==region&&r.Valid(now))
        .OrderBy(r=>r.Error).ThenByDescending(r=>r.Measured).FirstOrDefault();
    public IceReport? Known(int civ,int site,long now)=>Mail.Where(r=>r.Receiver==civ&&r.Site==site&&r.Valid(now))
        .OrderBy(r=>r.Error).ThenByDescending(r=>r.Measured).FirstOrDefault();
    public double Progress(long now)=>Due==long.MaxValue||Due<=Since?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
    public (double X,double Y) TargetPosition(long now)
    {
        var body=Target==5?Asteroid:_world.Bodies[Target];
        double a=body.AngleAt(now);
        return (body.Radius*Math.Cos(a),body.Radius*Math.Sin(a));
    }
    public static readonly Body Asteroid=new(5,"灰帆",0,1.31,WhiteBay.Period(1.31),2.9,0,0);
    public double OrbitAngle(long now)=>Longitude+Math.Tau*((now-Arrived)%
        (4*World.DaySeconds))/(4*World.DaySeconds);
    public IcePoint From {get;internal set;}=new(0,0);
    public IcePoint To {get;internal set;}=new(0,0);
    public (double X,double Z,double Heading) RoverAt(long now)
    {
        double t=Progress(now),x=To.X-From.X,z=To.Z-From.Z;
        return (From.X+x*t,From.Z+z*t,Math.Atan2(z,x));
    }
}

public sealed partial class World
{
    public IceMission? Ice {get;private set;}
    public long NextIceEvent {get;private set;}=long.MaxValue;
    public string IceReason {get;private set;}="等待轨道站签发测距与实验室证明";
}
