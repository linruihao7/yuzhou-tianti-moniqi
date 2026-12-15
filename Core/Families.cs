using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cosmos.Core;

// A member is a named subset of an existing population. Work and births have
// a single source of truth: a real post and a row in the local census.
public sealed record Resident(int Id,int Worker,string Name,int Family,int Generation,int Born,
    int FirstHome,int Home,int Office,int Planet,int Region,int Preference,int ExpectedLife)
{
    public int Mother {get;init;}
    public int Father {get;init;}
    public int Partner {get;init;}
    public int Married {get;init;}
    public int Died {get;init;}
    public int Journey {get;init;}
    public int Kind {get;init;}=-1;
    public int Position {get;init;}=-1;
    public int LastWorkplace {get;init;}
    public int LastTrade {get;init;}=-1;
    public long Service {get;init;}
    public long Delivered {get;init;}
    public int LastDuty {get;init;}
    public int LastMove {get;init;}
    public bool Sick {get;init;}
    public bool Retired {get;init;}
    public int Jobs {get;init;}
    public int Children {get;init;}
    public int LastChild {get;init;}
    [JsonIgnore] public bool Alive=>Died==0;
    [JsonIgnore] public int Skill=>(int)Math.Min(20,Service/60);
    public int Age(int elapsedYears)=>Math.Max(0,(Alive?elapsedYears:Died)-Born);
}
public sealed record MemoryEntry(int Id,int Year,long At,int Person,int Home,int Office,int Planet,int Region,
    int Relative,int Worker,string Kind,string Text);
public sealed record FamilyCensus(int Year,int Office,int Planet,int Region,int Opening,int Births,int Deaths,int Arrivals,
    int Departures,int Closing,int NamedBorn,int NamedDied,int NamedArrivals,int NamedDepartures,int NamedHome);
public sealed record Duty(int Year,int Person,int Worker,int Place,int Office,int Region,int Kind,int Post,
    int Days,long TotalDays,int Delivered,bool Driver,bool Sick);
public sealed partial record CivSettings
{
    public static CivSettings Household=>Partnership.Extend(4,StoryMap.Household) with
        {BayStock=32, RidgeStock=0,BayPreference=1,ValleyCapacity=1800};
}

public sealed partial class World
{
    public bool HasFamilies=>Phase>=4;
    private readonly List<Resident> _registry=[];
    private readonly SortedSet<int> _living=[];
    private readonly Dictionary<int,int> _workerIndex=[];
    private readonly Dictionary<(int Station,int Position),Resident> _assignments=[];
    private readonly Dictionary<int,int> _aged=[];
    private readonly HashSet<int> _visitedHomes=[];
    private readonly List<MemoryEntry> _biographies=[];
    private readonly List<FamilyCensus> _census=[];
    private readonly List<Duty> _duties=[];
    private byte[] _kinHash=new byte[32];
    private int _closedPeople;
    public IReadOnlyList<Resident> People=>_registry.AsReadOnly();
    public IReadOnlyList<MemoryEntry> Biographies=>_biographies.AsReadOnly();
    public IReadOnlyList<FamilyCensus> FamilyBooks=>_census.AsReadOnly();
    public IReadOnlyList<Duty> WorkHistory=>_duties.AsReadOnly();
    public Resident? Person(int id)=>id>0 && id<=_registry.Count?_registry[id-1]:null;
    public Resident? PersonAtWork(int worker)=>_workerIndex.TryGetValue(worker,out int id)?Person(id):null;
    public IEnumerable<Resident> ChildrenOf(int id)=>id<=0?Enumerable.Empty<Resident>():_registry.Where(c=>c.Mother==id || c.Father==id);
    public IEnumerable<Resident> Descendants(int id)
    {
        if(Person(id) is not {} ancestor)yield break;
        var family=new HashSet<int>{ancestor.Id};
        for(int i=id;i<_registry.Count;i++)
        {
            var c=_registry[i];
            if(!family.Contains(c.Mother) && !family.Contains(c.Father))continue;
            family.Add(c.Id);yield return c;
        }
    }
    public int ElapsedYears=>_reports.Count;
    public string Occupation(Resident member)=>member switch
    {
        { Alive:false }=>"已故",
        { Journey:>0 }=>"拓荒途中",
        _ when Haven?.Person(member.Id) is {Location:not 0} p=>p.Job,
        _ when IceAssigned(member.Id)=>Ice!.Crew==null?"深空测绘":Ice.Launched==0?"考察待命":"深空考察",
        { Retired:true }=>"退休",
        { Kind:<0 } when member.Age(ElapsedYears)<16=>"成长中",
        { Kind:<0 }=>"待业",
        { Position:0 }=>"司机",
        _=>Trades[member.Kind]
    };
    public static string Inclination(Resident member)=>member.Preference switch
    {0=>"喜欢林地",1=>"擅长耕种",2=>"钻研矿石",3=>"热心救援",4=>"乐于跑商",5=>"爱修机器",6=>"擅长照料",7=>"热爱钻研",_=>"向往星空"};

    private void PrepareForestHome()
    {
        // Tidewater starts in a fertile inlet. Persistent ice later reduces
        // the local growing season. The usual subsistence checks still decide who leaves.
        var land=_regions[1].ToArray();
        land[0]=land[0] with {Offset=5,Water=.9,Capacity=170};
        land[4]=land[4] with {Offset=4,Water=.93,Capacity=206};
        _regions[1]=Array.AsReadOnly(land);
    }
    private void Demography(Account a)
    {
        // Natural births include a replacement generation. Age deaths are
        // booked here before migration seats are allocated, never in the UI.
        int rest=a.Population-a.Deaths;
        int due=_aged.GetValueOrDefault(Address(a.CivId,a.RegionId));
        int age=(int)(((long)a.Population*8+500)/1000);
        a.Deaths+=Math.Min(rest,Math.Max(due,age));
        if(a.Shortage==0)a.Births=(int)(((long)a.Population*18+500)/1000);
    }

    private void BeginFamilies()
    {
        if(Geological || Settlements.Count==0 || !Settings.NaturalPopulation)return;
        Forecast();
        foreach(var w in _currentWork.OrderBy(x=>x.Key).Select(x=>x.Value))
            if(Place(w.Place.CivId,w.Place.RegionId) is {} city)RegisterCrew(w,city,Seconds);
        ReassignHomes();
    }

    private static int StyleOf(int seed,int id,int detail,int range)
    {
        uint h=unchecked((uint)(seed*73856093+id*19349663+detail*83492791));
        h^=h>>16;h=unchecked(h*0x7feb352d);h^=h>>15;
        return (int)(h%range);
    }
    private Resident AddPerson(FrontierPlace town,int worker,int age,int trade,int position,
        int family=0,int generation=1,int mother=0,int father=0,long service=0)
    {
        int id=_registry.Count+1;
        string name=WorkerName(worker,Seed);
        if(family>0 && generation>1)name=Person(family)!.Name[..1]+name[1..];
        int interest=StyleOf(Seed,id,0,9);
        if(Scene==StoryMap.Household && id==1)interest=1;
        var c=new Resident(id,worker,name,family>0?family:id,generation,ElapsedYears-age,town.Id,town.Id,town.CivId,
            town.PlanetId,town.RegionId,interest,68+StyleOf(Seed,id,1,16))
        {Kind=trade,Position=position,LastTrade=trade,LastWorkplace=trade<0?0:town.Id,Jobs=trade<0?0:1,
            Mother=mother,Father=father,Service=service};
        _registry.Add(c);_living.Add(c.Id);_workerIndex.Add(worker,id);
        _nextEmployeeId=Math.Max(_nextEmployeeId,checked(worker+1));
        return c;
    }
    private Resident Remember(Resident c)
    {
        _registry[c.Id-1]=c;
        if(!c.Alive)_living.Remove(c.Id);
        return c;
    }
    private void Memo(Resident person,string kind,string text,int other=0,long at=-1)
    {
        _biographies.Add(new(_biographies.Count+1,Year,at<0?_reports[^1].EndSeconds:at,person.Id,person.Home,
            person.Office,person.Planet,person.Region,other,person.Worker,kind,text));
    }
    private void RegisterCrew(Works work,FrontierPlace place,long at)
    {
        if(place.Population<12 || _visitedHomes.Contains(place.Id))return;
        int room=place.Population-_living.Count(id=>Person(id)!.Home==place.Id);
        if(room<3 || work.Sites[0] is not {Hands:>=2} forest)return;
        _visitedHomes.Add(place.Id);
        // A forester, a driver and a second household at the same address.
        // The rest of the labour force remains aggregated, including workers
        // promoted later from that pool to a partner's household.
        foreach(var (site,index,age) in new[]{(0,1,21),(0,0,38),(1,1,22),(2,1,33)})
        {
            if(room==0 || work.Sites[site] is not {} yard || index>=yard.Hands)continue;
            var employee=yard.Staff[index];
            if(_workerIndex.ContainsKey(employee.Id))continue;
            long service=employee.Person.Service;
            if(at>=work.End)service+=yard.Days(employee,yard.Move(work.End),work.End);
            var p=AddPerson(place,employee.Id,age,site,index,service:service);
            Memo(p,"Enroll",$"{TownLabel(place)}登记在岗的{Occupation(p)}，工号 {p.Worker}",at:at);
            room--;
        }
    }
    private string TownLabel(FrontierPlace p)=>Regions(p.PlanetId)[p.RegionId].Name;

    private void ReassignHomes()
    {
        _assignments.Clear();_aged.Clear();
        foreach(int id in _living)
        {
            var p=_registry[id-1];
            if(p.Journey!=0 || p.Home<=0)continue;
            var current=_places[p.Home-1];
            if(!current.Active)throw new InvalidOperationException($"旧址仍有人物 {id}。");
            if(current.CivId!=p.Office)
            {
                p=Remember(p with {Office=current.CivId});
                Memo(p,"Charter","居住地改由"+Civilizations[p.Office].Name+"管理，工号和工龄保留",at:Math.Max(Seconds,_reports.LastOrDefault()?.EndSeconds??0));
            }
            int key=Address(p.Office,p.Region);
            if(p.Age(ElapsedYears)+1>=p.ExpectedLife)_aged[key]=_aged.GetValueOrDefault(key)+1;
            if(p.Kind<0 || p.Position<0 || p.Retired)continue;
            if(!_assignments.TryAdd((key*9+p.Kind,p.Position),p))
                throw new InvalidOperationException("同一岗位安排了两人。");
        }
    }

    private object HouseholdSnapshot()=>new{People,Biographies,FamilyBooks,WorkHistory,Visited=_visitedHomes.Order(),Archived=_closedPeople};
    private void WriteFamilies(BinaryWriter w)
    {
        w.Write(_kinHash);w.Write(_registry.Count);w.Write(_biographies.Count);w.Write(_census.Count);w.Write(_duties.Count);
        // Only the living can still change. Annual records chain immutable
        // entries, including the final state of each deceased resident.
        foreach(int id in _living)
        {
            var p=_registry[id-1];
            w.Write(id);w.Write(p.Worker);w.Write(p.Name);w.Write(p.Family);w.Write(p.Generation);w.Write(p.Born);
            w.Write(p.FirstHome);w.Write(p.Home);w.Write(p.Office);w.Write(p.Planet);w.Write(p.Region);w.Write(p.Preference);
            w.Write(p.ExpectedLife);w.Write(p.Mother);w.Write(p.Father);w.Write(p.Partner);w.Write(p.Married);w.Write(p.Journey);
            w.Write(p.Kind);w.Write(p.Position);w.Write(p.LastWorkplace);w.Write(p.LastTrade);w.Write(p.Service);
            w.Write(p.Delivered);w.Write(p.LastDuty);w.Write(p.LastMove);w.Write(p.Sick);w.Write(p.Retired);w.Write(p.Jobs);
            w.Write(p.Children);w.Write(p.LastChild);
        }
        w.Write(0);
        foreach(int town in _visitedHomes.Order())w.Write(town);
        w.Write(0);
    }
}
