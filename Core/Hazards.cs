namespace Cosmos.Core;

public enum Danger { Flood,Fire }
public enum Response { Leaving,Safe,Building,Returning,Reopened,Resettled }
public enum Adaptation { None,Repair,Levee,Firebreak,Move }
public sealed record SafetyWork(int Place,Danger Kind,int Materials,int Hands,long Start,long Finish,bool Ready);
public sealed record WeatherShift(int Patch,int Rain,long Until);
public sealed record Impact(int Id,long At,int Place,int Crisis,string What,int People,int Goods,string Reason);
public readonly record struct ClimateRisk(int Flood,int Fire,int Water,int Wood,int Rain,int Elevation);
public readonly record struct Whereabouts(int Home,int Walking,int Camp)
{
    public int Total=>Home+Walking+Camp;
}

public sealed class Crisis
{
    public int Id {get;init;}
    public int Place {get;init;}
    public int Planet {get;init;}
    public int Region {get;init;}
    public int Office {get;internal set;}
    public Danger Kind {get;init;}
    public long Start {get;init;}
    public bool Protected {get;init;}
    public int Incident {get;init;}
    public Response Response {get;internal set;}
    public long StageAt {get;internal set;}
    public long StageEnd {get;internal set;}
    public long Clear {get;internal set;}
    public long Finish {get;internal set;}
    public int Cells {get;internal set;}
    public int Maximum {get;internal set;}
    public int Force {get;internal set;}
    public int Homes {get;internal set;}
    public int Injured {get;internal set;}
    public int Treated {get;internal set;}
    public int Physician {get;internal set;}
    public int TreatmentKits {get;internal set;}
    public int Repaired {get;internal set;}
    public int Evacuated {get;internal set;}
    public int People {get;internal set;}
    public int WorkDays {get;internal set;}
    public int Rescuers {get;internal set;}
    public int Construction {get;internal set;}
    public int Paid {get;internal set;}
    public int Donor {get;internal set;}
    public int Supplied {get;internal set;}
    public int InTransit {get;internal set;}
    public int Received {get;internal set;}
    public int Returned {get;internal set;}
    public int Eaten {get;internal set;}
    public int SentBack {get;internal set;}
    public int FoodGap {get;internal set;}
    public int LostStock {get;internal set;}
    public int Burned {get;internal set;}
    public bool Breached {get;internal set;}
    public int ClosedPeriods {get;internal set;}
    public int Displaced {get;internal set;}
    public int Destination {get;internal set;}=-1;
    public long AidStart {get;internal set;}
    public long AidEnd {get;internal set;}
    public long AidDelay {get;internal set;}
    public long StoppedAt {get;internal set;}
    public int FireLoss {get;internal set;}
    public long LastClock {get;internal set;}
    public int ClosedMask {get;internal set;}
    public Adaptation Action {get;internal set;}
    public bool Active=>Finish==0;
    public int CampFood=>Received-Eaten-SentBack;
    public int Waiting=>Injured-Treated;
    public bool Exposed=>Clear==0 && Active;
    public double Fraction(long at)=>StageEnd<=StageAt?1:Math.Clamp((at-StageAt)/(double)(StageEnd-StageAt),0,1);
    public double Cart(long at)=>AidEnd<=AidStart?0:Math.Clamp(((StoppedAt>0?StoppedAt:at)-AidStart-AidDelay)/(double)(AidEnd-AidStart-AidDelay),0,1);
    public const int Columns=23,Rows=15;
    internal byte[] Map=new byte[Columns*Rows];
    public byte Cell(int x,int y)=>Map[x+y*Columns];
    public static string Label(Danger kind)=>kind==Danger.Flood?"洪水":"山火";
    public static string Name(Adaptation choice)=>choice switch
    {
        Adaptation.Repair=>"修复旧街",Adaptation.Levee=>"加筑河堤",Adaptation.Firebreak=>"开隔离带",
        Adaptation.Move=>"迁往邻区",_=>"先安置居民"
    };
    public string Status=>Response switch
    {
        Response.Leaving=>"撤离中",Response.Safe=>Clear>0?"勘查旧址":"营地安置",Response.Building=>Name(Action),
        Response.Returning=>"回家途中",Response.Resettled=>"迁居完成",_=>"恢复生活"
    };
}

public sealed partial record CivSettings
{
    public static CivSettings Floodplain=>Partnership.Extend(6,StoryMap.Floodplain) with
        {BayStock=156,RidgeStock=185,BayPreference=0,ValleyCapacity=1620};
    public static CivSettings Forest=>Floodplain with{Scene=StoryMap.Forest};
}

public sealed partial class World
{
    public bool HasHazards=>Phase>=6;
    private long _weatherAt=long.MaxValue;
    private readonly List<Crisis> _incidents=[];
    private readonly List<Impact> _impacts=[];
    private readonly SortedDictionary<int,Crisis> _rescues=[];
    private readonly SortedDictionary<int,SafetyWork> _shields=[];
    private readonly SortedDictionary<int,WeatherShift> _rainfall=[];
    private readonly Dictionary<int,int> _hitCount=[];
    private readonly Dictionary<int,int> _lastHazardYear=[];
    private ulong _impactSeal=14695981039346656037UL;
    public IReadOnlyList<Crisis> Disasters=>_incidents.AsReadOnly();
    public IReadOnlyList<Impact> Impacts=>_impacts.AsReadOnly();
    public IEnumerable<Crisis> Responses=>_rescues.Values;
    public IEnumerable<SafetyWork> Defences=>_shields.Values;
    public Crisis? CrisisAt(int id)=>_rescues.GetValueOrDefault(id);
    public SafetyWork? Protection(int id)=>_shields.GetValueOrDefault(id);
    public bool StormClosed(int civ,int region,int kind)=>HasHazards && Place(civ,region) is {} town &&
        CrisisAt(town.Id) is {Active:true} alert && (alert.ClosedMask & (1<<kind))!=0;
    public bool PassageClosed(int civ,int region,int kind)=>RoadClosed(civ,region,kind)||StormClosed(civ,region,kind);

    public Whereabouts LocateResidents(int place)
    {
        int pop=TradePlace(place) is {Active:true} p?p.Population:0;
        if(CrisisAt(place) is not {Active:true} c)return new(pop,0,0);
        int away=Math.Min(c.People,pop);
        return c.Response is Response.Leaving or Response.Returning?new(pop-away,away,0):new(pop-away,0,away);
    }

    private void PrepareHazards()
    {
        var map=Regions(2).ToArray();
        bool flood=Scene==StoryMap.Floodplain;
        map[0]=map[0] with{Offset=flood?5:12,Water=flood?.98:.54,Capacity=flood?162:238};
        map[1]=map[1] with{Offset=4,Water=.87,Capacity=198};
        map[4]=map[4] with{Offset=5,Water=.83,Capacity=158};
        _regions[1]=Array.AsReadOnly(map);
        Settlements=Array.AsReadOnly(new[]{new Settlement(0,0,906,Settings.BayStock,0),
            new Settlement(1,1,830,Settings.RidgeStock,0)});
        Civilizations=Array.AsReadOnly(new[]{new CivStatus(0,"白湾",906,Settings.BayStock,0,0,3,true),
            new CivStatus(1,"石脊",830,Settings.RidgeStock,0,0,3,true)});
    }
    private void BeginHazards()
    {
        _weatherAt=Geological?long.MaxValue:Seconds+12*DaySeconds;
    }
    private void RescueNote(int place,int id,string kind,int people,int goods,string reason)
    {
        _impacts.Add(new(_impacts.Count+1,Seconds,place,id,kind,people,goods,reason));
        unchecked
        {
            foreach(long n in new long[]{Seconds,place,id,people,goods})
                _impactSeal=(_impactSeal^(ulong)n)*1099511628211UL;
            foreach(char ch in kind+reason)_impactSeal=(_impactSeal^ch)*1099511628211UL;
        }
    }
    private void LogRescue(Crisis c,string what,int people,int units,string text)
        =>RescueNote(c.Place,c.Id,what,people,units,text);
    private int RescueStaff(int place)
    {
        if(!HasHazards)return 0;
        int n=Protection(place) is {Ready:false} s?s.Hands:0;
        if(CrisisAt(place) is {Active:true} c)n+=c.Rescuers;
        foreach(var aid in _rescues.Values)if(aid.Donor==place && aid.InTransit>0)n++;
        return n;
    }
    public Preview? PreviewGuard(int town,Danger kind)
    {
        if(!HasHazards || Geological || !Enum.IsDefined(kind) || TradePlace(town) is not {Active:true} p ||
            CrisisAt(town) is {Active:true} || Protection(town) is {Ready:false} ||
            Protection(town)?.Kind==kind || FreeHands(town)<4 || Capital(p.CivId)<6)return null;
        return new Preview(_nextCommand,Seconds,p.PlanetId,0,1,1)
            {Kind="Guard",Owner=_identity,CivId=p.CivId,RegionId=p.RegionId,Amount=6,Facility=(int)kind};
    }
    public int LocalRain(int planet,int region)=>_rainfall.TryGetValue(Patch(planet,region),out var rain) && rain.Until>Seconds?rain.Rain:0;
    public Preview? PreviewRain(int planet,int region,int change)
    {
        if(!HasHazards || Geological || planet is <1 or >3 || (uint)region>=12 ||
            change is not (-36 or 0 or 36) || LocalRain(planet,region)==change)return null;
        return new Preview(_nextCommand,Seconds,planet,LocalRain(planet,region),change,change)
            {Kind="Rain",Owner=_identity,RegionId=region,Amount=change};
    }
    private void HazardCommand(Preview p)
    {
        if(p.Kind=="Rain")
        {
            int patch=Patch(p.TargetId,p.RegionId);
            if(p.Amount==0)_rainfall.Remove(patch);
            else _rainfall[patch]=new(patch,p.Amount,Seconds+90*DaySeconds);
            return;
        }
        int id=Place(p.CivId,p.RegionId)!.Id;
        var kind=(Danger)p.Facility!.Value;
        TakeSupplies(p.CivId,id,p.Amount,kind==Danger.Flood?"修筑河堤":"开辟防火带",Seconds);
        PublishCapital(p.CivId);
        _shields[id]=new(id,kind,p.Amount,4,Seconds,Seconds+36*DaySeconds,false);
        RescueNote(id,0,"预防施工",4,p.Amount,kind==Danger.Flood?"低滩筑堤，需 36 天":"林缘清出隔离带，需 36 天");
        InvalidateIndustry();
    }

    private object HazardSnapshot()=>new
    {
        Next=_weatherAt,Rain=_rainfall.Values,Works=_shields.Values,
        Recent=_rescues.Values.Select(c=>new{Report=c,Ground=c.Map}),
        Counts=_hitCount.OrderBy(v=>v.Key),Last=_lastHazardYear.OrderBy(v=>v.Key),
        Cases=_incidents.Count,Events=_impacts.Count,Seal=_impactSeal
    };
    private void WriteHazards(BinaryWriter w)=>w.Write(System.Text.Json.JsonSerializer.Serialize(HazardSnapshot()));
}
