using System.Text.Json;

namespace Cosmos.Core;

// Local traditions are attached to an actual, non-recycled town ID, not a
// region index. A new settlement can discover the former inhabitants' traces.
public enum PathKind { Common, Mind, Machine, Living, Digital, Habitat }
public static class Paths
{
    public static string Name(PathKind kind)=>kind switch
    {
        PathKind.Mind=>"灵能",PathKind.Machine=>"机械",PathKind.Living=>"基因",
        PathKind.Digital=>"数字",PathKind.Habitat=>"生态",_=>"常规"
    };
    public static string Technique(PathKind kind,int line)=>kind switch
    {
        PathKind.Mind=>line==0?"感知搜救":"记忆传艺",
        PathKind.Machine=>line==0?"重载运输":"义体维护",
        PathKind.Living=>line==0?"潮滩适应":"共生栽培",
        PathKind.Digital=>line==0?"分布档案":"心智延续",
        PathKind.Habitat=>line==0?"湿地调蓄":"迁地互助",
        _=>line==0?"公共救济":"通商联营"
    };
    public static string Effect(PathKind kind,int line)=>kind switch
    {
        PathKind.Mind=>line==0?"更快搜救与取粮，仍要实际运送":"师徒共享经验，缩短试制周期",
        PathKind.Machine=>line==0?"装卸多一班，重载站依赖零件":"替班与维修，病休造成的缺岗减少",
        PathKind.Living=>line==0?"低温与干旱中保留更多收获":"湿地供养农田，增产但增加用水",
        PathKind.Digital=>line==0?"档案共享，重建技艺更快":"记忆传承，能延续离世者的专长",
        PathKind.Habitat=>line==0?"植被蓄水，缓和洪峰与林火":"遇险时组织异地支援与转运",
        _=>line==0?"公共粮站，紧急时优先转运":"传统商路，增加货运班次"
    };
}
public sealed record LocalSchool(int Place,int Civic,int Region,int Since)
{
    public PathKind Focus {get;init;}
    public PathKind Second {get;init;}
    public int Level {get;init;} // 0 undecided, 1 inquiry, 2 pilot, 3 adopted, 4 transformation
    public int Line {get;init;}
    public int Attempts {get;init;}
    public int NextReview {get;init;}
    public int Trials {get;init;}
    public int Mentor {get;init;}
    public int Participants {get;init;}
    public int Holdouts {get;init;}
    public int UsedClues {get;init;}
    public int Introduced {get;init;}
    public int Stable {get;init;}
    public int Service {get;init;}
    public int Capacity {get;init;}
    public int LocalAge {get;init;}
    public int Transition {get;init;}
    public bool Operating {get;init;}
    public bool Declined {get;init;}
    public string Reason {get;init;}="正在观察当地生活";
    public string Title=>Level switch
    {
        0=>"尚未选路",1=>Paths.Name(Focus)+"学派",2=>Paths.Technique(Focus,Line)+"试点",
        3=>Paths.Technique(Focus,Line)+(Declined?" · 保留原身":" · 普及"),
        _=>Paths.Name(Focus)+(Second==PathKind.Common?"":"与"+Paths.Name(Second))+"飞升"
    };
}
public sealed record PathEvent(long At,int Year,int Town,int Planet,int Region,int Person,string Kind,string Text,long Command=0);

public sealed partial class World
{
    private const int MarketProject=6, GuildProject=7;
    private readonly SortedDictionary<int,LocalSchool> _schools=[];
    private readonly SortedSet<int> _holdEra=[];
    private readonly List<PathEvent> _pathLog=[];
    private readonly SortedDictionary<int,PathKind> _chosenBodies=[];
    private readonly Dictionary<int,string> _practiceReasons=[];
    private readonly SortedDictionary<int,int> _practices=[];
    private ulong _pathSeal=14695981039346656037UL;
    public long PathStart {get;private set;}
    public IReadOnlyList<PathEvent> PathLog=>_pathLog.AsReadOnly();
    public IEnumerable<LocalSchool> Schools=>_schools.Values;
    public LocalSchool? SchoolAt(int id)=>_schools.GetValueOrDefault(id);
    public PathKind? PersonPath(int id)=>_chosenBodies.TryGetValue(id,out var k)?k:null;
    public bool FrozenEra(int id)=>_holdEra.Contains(id);
    public string PracticeReason(int id)=>_practiceReasons.GetValueOrDefault(id,"等待第一季实绩");
    public int PracticeYears(int id)=>System.Numerics.BitOperations.PopCount((uint)_practices.GetValueOrDefault(id));
    public string SpaceMilestone(int id)
    {
        if(_township is {} land && (land.Charter==id || land.Port.Town>0 && TradePlace(land.Port.Town)?.CivId==id))
            return "多行星社会 · 已有异星聚落";
        if(_fleet.Any(f=>f.Leader==id && f.Airborne))return "行星际航行 · 飞船在途";
        if(_fleet.Any(f=>f.Leader==id && f.Active))return "近地轨道 · 正筹备远航";
        return Station(HomePlanet(id)).Active?"近地轨道 · 中继在线":"近地轨道 · 中继待修";
    }
    private void PathNote(FrontierPlace town,string kind,string text,int person=0,long command=0)
    {
        _pathLog.Add(new(Seconds,Year,town.Id,town.PlanetId,town.RegionId,person,kind,text,command));
        unchecked
        {
            _pathSeal=(_pathSeal^(ulong)Seconds^(uint)town.Id^(uint)person^(ulong)command)*1099511628211UL;
            foreach(char ch in kind+text)_pathSeal=(_pathSeal^ch)*1099511628211UL;
        }
    }
    private void WakePort()
    {
        if(SystemNumber==0 && _seekPassage==long.MaxValue && _fleet.Count==0)
            _seekPassage=Seconds+90*DaySeconds;
    }
    private void SleepPaths()
    {
        if(_fleet.Count==0)_seekPassage=long.MaxValue;
        _schools.Clear();_landChecked=-1;
        _holdEra.Clear();_practices.Clear();_practiceReasons.Clear();
        _supplies.Clear();_landEdits.Clear();
    }
    private void BeginPaths(int prior)
    {
        PathStart=Seconds;
        if(Geological)return;
        WakePort();
        foreach(var c in Civilizations.Where(c=>c.Alive))
        {
            var d=Development(c.Id);
            // Import only at the verified year boundary. A half-built workshop
            // retains its former town tier and fractional progress.
            if(prior>0 && d.ProjectId==WorkshopProject)
            {
                int p=d.Progress;
                d=p<12?d with {ProjectId=MarketProject,Progress=p*Goals[6]/12}:
                    p<26?d with {ProjectId=GuildProject,Progress=(p-12)*Goals[7]/14}:
                    d with {Progress=(p-26)*Goals[2]/14};
            }
            else if(prior>0 && d.Required>0 && d.ProjectId>=0)
                d=d with{Progress=d.Progress*Goals[d.ProjectId]/d.Required};
            _developments[c.Id]=DescribeDevelopment(d,c.Population,false);
        }
        foreach(var p in _places.Where(p=>p.Active))NewSchool(p);
    }
    private void NewSchool(FrontierPlace p)
    {
        int age=CityAges.At(this,p.CivId);
        _schools[p.Id]=new(p.Id,p.CivId,p.RegionId,Year)
        {
            NextReview=Year+2+NoiseAt(p.Id,Year,77,5),
            LocalAge=Math.Max(0,age-(p.Founded>1?1:0)),Transition=Year
        };
    }
    // The target is completed work, not elapsed time. The five-year window
    // tests whether deliveries and essential services keep functioning.
    private static readonly int[] Goals=[300,300,730,360,385,720,590,660];
    private DevelopmentState DescribePathProject(DevelopmentState d,int labor,bool hungry)
    {
        int id=d.Communication?5:d.Observatory?4:d.Workshop?3:
            d.Storage||d.Irrigation?(d.ProjectId is 6 or 7 or 2?d.ProjectId:6):
            MigrationPreference(d.CivId)>=.5?1:0;
        string name=id switch{0=>"粮仓与保鲜",1=>"灌溉与水利",6=>"市集与商道",7=>"行会与学徒",
            2=>"动力工坊",3=>"公共观测",4=>"跨城通信",_=>"轨道工程"};
        string next=id switch{0 or 1=>"连续供粮与公共储备",6=>"农庄交货，建立稳定交换",7=>"采运或工艺传承，形成行会",
            2=>"工匠协作，接通动力生产",3=>"维持供电与观测",4=>"货运和公共服务覆盖居民",
            _=>"保持科研与能源供应，完成后筹建中继"};
        int cost=id switch{0 or 1=>10,6=>8,7=>10,2=>20,_=>12};
        string blocked=FrozenEra(d.CivId)?"保持本时代":hungry?"缺粮，优先维生":
            d.Materials<cost?$"还需 {cost-d.Materials} 材料":labor==0?"缺少师徒与工人":
            id<2 && d.Progress==0 && d.SurplusYears<3?$"连续盈余 {d.SurplusYears}/3 年":"";
        return d with {ProjectId=id,Project=name,Labor=labor,Required=Goals[id],MaterialCost=cost,
            Stage=d.Workshop?"工业":id<2?"聚落":"农业",Next=next,CanInspire=false,Missing=blocked};
    }
    private static DevelopmentState ResearchStaff(DevelopmentState d,IEnumerable<Works> sites)
    {
        int available=0;
        bool hasLab=false;
        foreach(var site in sites)
        {
            available+=site.Scientists;
            hasLab|=site.Sites[7]!=null;
        }
        return hasLab?d with {Labor=Math.Min(d.Labor,available)}:d;
    }
    private int Practice(DevelopmentState d,SettlementReport[] rows)
    {
        var result=AssessPractice(d,rows.Select(r=>(r,_currentWork.GetValueOrDefault(DistrictKey(d.CivId,r.RegionId)))));
        _practices[d.CivId]=result.Record;
        _practiceReasons[d.CivId]=result.Evidence;
        return result.Points;
    }
    // Planning a lecture must not advance the five-year window. Only the
    // development ledger above publishes the actual record for this year.
    private (int Record,string Evidence,int Points) AssessPractice(DevelopmentState d,
        IEnumerable<(SettlementReport Row,Works? Plan)> rows)
    {
        int civ=d.CivId,ability=0;string evidence=d.Next;
        foreach(var (r,work) in rows)
        {
            if(r.Population<=0 || r.Shortage>0 || work==null)continue;
            int trees=work.Received(0),food=work.Food,ore=work.Received(2),haul=work.Received(4),
                care=work.Received(6),lab=work.Received(7);
            int town=Place(civ,r.RegionId)?.Id??0;
            var school=SchoolAt(town);
            bool guild=school is {Mentor:>0,Stable:>=3};
            bool energy=work.Power>0 || work.Received(5)>0;
            bool success=d.ProjectId switch
            {
                0 or 1=>r.Harvest>=r.Demand && r.Remaining>0,
                6=>food>0 && (r.Remaining>0 || r.FoodSent+r.FoodReceived>0),
                7=>food>0 && (trees+ore>0 || guild || r.FoodReceived+r.FoodSent>0),
                2=>r.Harvest>0 && (guild || trees+ore>0 || haul+care>0),
                3=>energy && (haul>0 || care>0 || guild),
                4=>energy && (haul+care>0 || guild),
                _=>energy && lab>0
            };
            if(!success)continue;
            int credit=6+(r.Harvest>=r.Demand?1:0)+(trees+ore+haul>0?1:0)+(guild?1:0);
            if(school is {Operating:true,Level:>=2} && school.Line==1 && school.Focus is PathKind.Mind or PathKind.Digital)credit++;
            if(credit>ability)
            {
                ability=credit;
                evidence=Regions(r.PlanetId)[r.RegionId].Name+(d.ProjectId switch
                {
                    0 or 1=>$" · 余粮 {r.Remaining}",6=>$" · 农庄到货 {food}",
                    7 or 2=>$" · 原料 {trees+ore}，"+(guild?"师徒在岗":"工坊协作"),
                    3 or 4=>$" · 供能 {work.Power}，转运与照护 {haul+care}",
                    _=>$" · 科研交付 {lab}，供能 {work.Power}"
                });
            }
        }
        int record=((_practices.GetValueOrDefault(civ)<<1)|(ability>0?1:0))&31;
        int points=FrozenEra(civ) || System.Numerics.BitOperations.PopCount((uint)record)<3?0:Math.Min(ability,d.Labor);
        return (record,ability>0?evidence:"待落实 · "+d.Next,points);
    }
    private object PathSnapshot()=>new {PathStart,Hold=_holdEra,Schools=_schools.Values,Practices=_practices,
        Careers=_chosenBodies,Log=_pathLog,Land=_landEdits,Deliveries=_supplies};
    private void WritePaths(BinaryWriter w)
    {
        w.Write(PathStart);w.Write(_pathSeal);w.Write(_pathLog.Count);w.Write(_chosenBodies.Count);
        w.Write(JsonSerializer.Serialize(new {Hold=_holdEra,Schools=_schools.Values,Practices=_practices,Land=_landEdits,Deliveries=_supplies}));
    }
}
