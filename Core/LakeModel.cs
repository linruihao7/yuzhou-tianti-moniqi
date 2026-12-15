namespace Cosmos.Core;

public enum LakeControl { Policy, Power, Aim, Sunshade, Shield, Ice, Drought, Grid, Sunset }
public enum LakeCargo { Parts, Ice }
public enum LakePart { Mirror, Shade, Coil, Belt }
public enum LakeStage { Frame, Calibration, Online }
public enum LakeLeg { Reserved, Loading, Cruise, Approach, Locked, Unload, Arrived, Return, Complete, Waiting, Cancelled }

public sealed record LakeEntry(int Id,int Previous,long At,string Kind,string Text,int Asset=0,int Flight=0,int Person=0);
public sealed record LakeScore(int Policy,int Score,bool Eligible,string Reason);
public sealed record LakeChoice(long At,int Policy,int Decision,int Water,int Food,int Cost,int Ecology,int Evacuate,
    IReadOnlyList<LakeScore> Candidates,string Reason);
public sealed record LakeMove(long At,int Person,string Name,int Generation,int From,int To,int Flight,string Reason);
public sealed record LakeService(long At,int Asset,int Flight,int Parts,int Gas,string Reason);

// Meter entries are integer rates integrated over simulation seconds. Retain the
// raw numerators so a partial shift and the complete year can be reconciled.
public sealed record LakeMeter
{
    public long Seconds {get;internal set;}
    public long Input {get;internal set;}
    public long Shadow {get;internal set;}
    public long Reflected {get;internal set;}
    public long Diverted {get;internal set;}
    public long Lost {get;internal set;}
    public long Light {get;internal set;}
    public long Exposure {get;internal set;}
    public long Unshielded {get;internal set;}
    public long Powered {get;internal set;}
    public long Protected {get;internal set;}
    public long DryWeather {get;internal set;}
    public long Storm {get;internal set;}
    public long Generated {get;internal set;}
    public long Used {get;internal set;}
    public long Discarded {get;internal set;}
    public int Mean(long value)=>Seconds==0?0:(int)((value+Seconds/2)/Seconds);
}
public sealed record LakeYear(int Year,long At,int RegionId,LakeMeter Meter,int Heat,int Ice,int Water,int IceLine,
    int Atmosphere,int Humidity,int Cloud,int Green,int Shore,int Habitable,int Crops,int Population,int OldResidents,
    int NewResidents,bool Lake,bool Farm,bool OldPort,bool NewPort,bool RoadBlocked,int Harvest,int Delivered,
    int Melted,int Frozen,int Recovered,int Escaped,int Taken,int Segments,int Production,int Decision,int Maintenance,
    int IceReserve,int InTransit,int Loss,int GasReserve,int Leaked,int Native,int Revision);

public sealed class LakeRegion
{
    internal LakeRegion(int id,string name,int ice,int air,int heat)
    {
        Id=id;Name=name;InitialIce=Ice=ice;InitialAir=Atmosphere=air;InitialHeat=Heat=heat;
        IceLine=ice==0?0:100;OldPort=id==0;Native=100;
    }
    public int Id {get;}
    public string Name {get;}
    public int InitialIce {get;}
    public int InitialHeat {get;}
    public int InitialAir {get;}
    public int Heat {get;internal set;}
    public int Water {get;internal set;}
    public int Ice {get;internal set;}
    public int IceLine {get;internal set;}
    public int Atmosphere {get;internal set;}
    public int Humidity {get;internal set;}
    public int Cloud {get;internal set;}
    public int Green {get;internal set;}
    public int Shore {get;internal set;}
    public int Habitable {get;internal set;}
    public int Crops {get;internal set;}
    public int Native {get;internal set;}
    public int Input {get;internal set;}
    public int Shadow {get;internal set;}
    public int Reflected {get;internal set;}
    public int Diverted {get;internal set;}
    public int Lost {get;internal set;}
    public int Light=>Input-Shadow+Reflected-Diverted;
    public int Exposure {get;internal set;}
    public int WetYears {get;internal set;}
    public int ColdYears {get;internal set;}
    public int Melted {get;internal set;}
    public int Frozen {get;internal set;}
    public int Escaped {get;internal set;}
    public int Recovered {get;internal set;}
    public int Taken {get;internal set;}
    public int Leaked {get;internal set;}
    public int Harvest {get;internal set;}
    public bool Lake {get;internal set;}
    public bool Farm {get;internal set;}
    public bool OldPort {get;internal set;}
    public bool NewPort {get;internal set;}
    public bool NewPortBuilt {get;internal set;}
    public bool RoadBlocked {get;internal set;}
    public int Population=>OldResidents+NewResidents;
    public int OldResidents {get;internal set;}
    public int NewResidents {get;internal set;}
    public int Revision {get;internal set;}
    public LakeMeter Meter {get;internal set;}=new();
}

public sealed class LakeAsset(int id,LakePart kind,int index,int flight,long at,int style)
{
    public int Id {get;}=id;
    public LakePart Kind {get;}=kind;
    public int Index {get;}=index;
    public int Flight {get;}=flight;
    public int Style {get;}=style;
    public int Parts {get;}=2;
    public long Started {get;}=at;
    public long Since {get;internal set;}=at;
    public long Due {get;internal set;}=at+12*World.DaySeconds;
    public long Remaining {get;internal set;}
    public long Online {get;internal set;}
    public long Serviced {get;internal set;}
    public long ServiceDue {get;internal set;}
    public int Repairs {get;internal set;}
    public bool Powered {get;internal set;}
    public LakeStage Stage {get;internal set;}
}

public sealed class LakeSegment(int id,int asset)
{
    public int Id {get;}=id;
    public int Asset {get;}=asset;
    public int Bus=>(Id-1)%3+1;
    public int Corridor=>(Id-1)/2+1;
    public bool Powered {get;internal set;}
    public int Output {get;internal set;}
    public long Work {get;internal set;}
    public int Production {get;internal set;}
}

public sealed class LakeFlight(int id,int batch,LakeCargo kind,int units,int destination,long ordered)
{
    public int Id {get;}=id;
    public int Batch {get;}=batch;
    public LakeCargo Kind {get;}=kind;
    public int Units {get;}=units;
    public int Loss {get;internal set;}
    public int Cargo=>Loaded?Units-Loss:0;
    public bool Loaded=>LoadedAt>0&&Arrived==0;
    public int Destination {get;internal set;}=destination;
    public int Original {get;}=destination;
    public LakeLeg Leg {get;internal set;}
    public long Ordered {get;}=ordered;
    public long LoadedAt {get;internal set;}
    public long Departed {get;internal set;}
    public long Locked {get;internal set;}
    public long Arrived {get;internal set;}
    public long Since {get;internal set;}=ordered;
    public long Due {get;internal set;}=ordered+2*World.DaySeconds;
    public int PartsLeft {get;internal set;}
    public double Progress(long now)=>Due<=Since||Due==long.MaxValue?0:Math.Clamp((now-Since)/(double)(Due-Since),0,1);
}

public sealed class LakeProgram
{
    internal LakeProgram(HavenProgram h,long start,int id,int style,int source)
    {
        Owner=h.Owner;Source=h.Source;Start=Last=start;Id=id;Style=style;InitialReserve=IceReserve=source;
        Review=start+10*World.DaySeconds;Anniversary=start+World.YearSeconds;
        Region=new(0,h.Sites[3].Name,16,18,14);Dry=new(1,"背风旱谷",0,12,17);
        Belt=Sections.AsReadOnly();Assets=Equipment.AsReadOnly();History=Log.AsReadOnly();
        Flights=Trips.AsReadOnly();Choices=Council.AsReadOnly();Years=Books.AsReadOnly();
        Moves=Roll.AsReadOnly();Services=Work.AsReadOnly();Residents=Names.AsReadOnly();
        GasReserve=GasSupplied=360;Ore=InitialOre=700;
    }
    public int Id {get;}
    public int Body=>3;
    public int Owner {get;}
    public int Style {get;}
    public PortAddress Source {get;}
    public int Latitude=>18;
    public int Longitude=>32;
    public long Start {get;}
    public long Last {get;internal set;}
    public long Anniversary {get;internal set;}
    public long Review {get;internal set;}
    public long FirstLake {get;internal set;}
    public long Relocated {get;internal set;}
    public long Receded {get;internal set;}
    public long Surveyed {get;internal set;}
    public long NextIce {get;internal set;}
    public long NextSupply {get;internal set;}
    public long RoadDue {get;internal set;}=long.MaxValue;
    public long Started {get;internal set;}
    public long NextService {get;internal set;}=long.MaxValue;
    public int Policy {get;internal set;}=3;
    public int Decision {get;internal set;}
    public int Aim {get;internal set;}
    public bool Power {get;internal set;}=true;
    public bool Sunshade {get;internal set;}
    public bool Shield {get;internal set;}=true;
    public bool Ice {get;internal set;}=true;
    public bool Drought {get;internal set;}
    public bool Grid {get;internal set;}
    public bool Sunset {get;internal set;}
    public bool Running {get;internal set;}
    public bool Storm {get;internal set;}
    public bool Facing {get;internal set;}
    public bool Aurora=>Storm&&CoilOn;
    public bool MirrorOn {get;internal set;}
    public bool ShadeOn {get;internal set;}
    public bool CoilOn {get;internal set;}
    public int Mirrors {get;internal set;}
    public int Shades {get;internal set;}
    public int Coils {get;internal set;}
    public int Segments=>Sections.Count;
    public int YearsElapsed=>Books.Count/2;
    public int InitialReserve {get;}
    public int IceReserve {get;internal set;}
    public int Delivered {get;internal set;}
    public int Loss {get;internal set;}
    public int InTransit=>Flight is {Kind:LakeCargo.Ice} t?t.Cargo:0;
    public int GasReserve {get;internal set;}
    public int GasSupplied {get;internal set;}
    public int GasUsed {get;internal set;}
    public int Vessel {get;internal set;}
    public int HullCost {get;internal set;}
    public int Imported {get;internal set;}
    public int Depot {get;internal set;}
    public int Stock {get;internal set;}
    public int Installed {get;internal set;}
    public int Maintenance {get;internal set;}
    public int Production {get;internal set;}
    public int InitialOre {get;}
    public int Ore {get;internal set;}
    public int Spares {get;internal set;}
    public int SurfaceOutput {get;internal set;}
    public int Use {get;internal set;}
    public int Generation {get;internal set;}
    public int Reroutes {get;internal set;}
    public bool SurfaceIndustry {get;internal set;}=true;
    public string Reason {get;internal set;}="";
    public LakeRegion Region {get;}
    public LakeRegion Dry {get;}
    public LakeAsset? Building {get;internal set;}
    public LakeFlight? Flight {get;internal set;}
    public IReadOnlyList<LakeSegment> Belt {get;}
    public IReadOnlyList<LakeAsset> Assets {get;}
    public IReadOnlyList<LakeFlight> Flights {get;}
    public IReadOnlyList<LakeEntry> History {get;}
    public IReadOnlyList<LakeChoice> Choices {get;}
    public IReadOnlyList<LakeYear> Years {get;}
    public IReadOnlyList<LakeMove> Moves {get;}
    public IReadOnlyList<LakeService> Services {get;}
    public IReadOnlyList<int> Residents {get;}
    internal readonly List<int> Names=[];
    internal readonly List<LakeSegment> Sections=[];
    internal readonly List<LakeAsset> Equipment=[];
    internal readonly List<LakeFlight> Trips=[];
    internal readonly List<LakeEntry> Log=[];
    internal readonly List<LakeChoice> Council=[];
    internal readonly List<LakeYear> Books=[];
    internal readonly List<LakeMove> Roll=[];
    internal readonly List<LakeService> Work=[];

    // One orbit in 16 simulation days. Visibility changes exactly at the
    // ±45 degree horizon of a site. Aim 2 points away from both receivers.
    public double Angle(long now)=>Math.Tau*((now-Start)%(16*World.DaySeconds))/(16*World.DaySeconds);
    public bool Face(long now)=>Aim!=2&&((now-Start+(18-4*Aim)*World.DaySeconds)%(16*World.DaySeconds))<4*World.DaySeconds;
}

public sealed partial class World
{
    public LakeProgram? Lake {get;private set;}
    public long NextLakeEvent {get;private set;}=long.MaxValue;
    public string LakeReason {get;private set;}="等待远汐冰原班组和旋城共同提案";
}
