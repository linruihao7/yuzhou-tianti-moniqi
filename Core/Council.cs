using System.Security.Cryptography;
using System.Text.Json;

namespace Cosmos.Core;

/// <summary>Citizens retain their local register on a colony. A nation can have
/// several registers. Retired ids stay in the book, never in the free list.</summary>
public sealed record Nation(int Id,string Name,int Parent,int Home,int Seat,int Began,double Mobility,
    int Retired=0,int Successor=-1,int Sovereign=-1);
public sealed record Border(int First,int Second,RelationState Terms,bool Passage,string Why);
public sealed record CouncilEntry(int Id,long At,int Year,string Kind,int From,int To,int PlaceId,
    int People,int Food,int Materials,string Text);
public sealed record Courier(int Id,long Sent,long Due,int Sender,int Addressee,int PlaceId,string Purpose,
    int DeliveredTo=-1,long Delivered=0);
public sealed record Compact(int Id,long Signed,int PartyA,int PartyB,int Host,int Guest,int PlaceId,
    int Principal,int Balance,int LastService,string State);
public sealed record RiverBudget(int Season,int Available,int Delta,int Cape,int Valley,int Used);

public sealed partial class World
{
    private readonly Dictionary<int,Nation> _nations=[];
    private Dictionary<(int,int),RelationState> _relations=[];
    private readonly List<CouncilEntry> _council=[];
    private readonly List<Courier> _mail=[];
    private readonly List<Compact> _compacts=[];
    private readonly Dictionary<(int,int),bool> _passes=[];
    private readonly HashSet<int> _charters=[];
    private byte[] _councilHash=new byte[32];
    private int _receivedCourier;
    private int _nextEmployeeId=1_650_000_000;
    public IReadOnlyList<CouncilEntry> CouncilLog=>_council.AsReadOnly();
    public IReadOnlyList<Courier> Dispatches=>_mail.AsReadOnly();
    public IReadOnlyList<Compact> Compacts=>_compacts.AsReadOnly();
    public IReadOnlyList<Nation> Nations => _nations.Values.OrderBy(c=>c.Id).ToArray();
    public Nation? NationById(int id)=>_nations.GetValueOrDefault(id);
    public int Authority(int office)
    {
        if(!_nations.TryGetValue(office,out var n))return office;
        while(n.Successor>=0)n=_nations[n.Successor];
        return n.Sovereign>=0 ? n.Sovereign:n.Id;
    }
    public RelationState Mutual(int a,int b) => HasCouncil
        ? _relations.GetValueOrDefault(PairKey(a,b))??new()
        : (a==0 && b==1 || a==1 && b==0) ? Relations:new();
    public int? KnownStock(int viewer,int target)
    {
        if((uint)viewer>=Civilizations.Count || (uint)target>=Civilizations.Count ||
           !Civilizations[viewer].Alive || !Civilizations[target].Alive)return null;
        return viewer==target || Mutual(viewer,target).Contacted ? Civilizations[target].Stock:null;
    }
    public IReadOnlyList<Border> Borders => _relations.OrderBy(t=>t.Key).Select(pair=>
    {
        var (a,b)=pair.Key;
        string why=PassageReason(a,b,null);
        return new Border(a,b,pair.Value,why=="",why==""?"允许借道":why);
    }).ToArray();

    private double MigrationPreference(int id) => _nations.TryGetValue(id,out var n) ? n.Mobility :
        id==0 ? Settings.BayPreference : id==1 ? Settings.RidgePreference : .35+(id*17%45)/100d;
    private void PrepareRiver()
    {
        var regions=Regions(2).ToArray();
        // Three tributaries empty into the bay. Poor upstream soils leave a
        // deficit in a cold year, and a remote settlement tends its own fields.
        regions[3]=regions[3] with { Offset=-7,Capacity=93,Water=.87 };
        regions[4]=regions[4] with { Offset=-5,Capacity=97,Water=.9 };
        regions[10]=regions[10] with {Offset=3,Water=.86,Capacity=31};
        _regions[1]=Array.AsReadOnly(regions);
        AllocateOffices(4);
        var home=new Settlement[]{
            new(0,0,1000,Settings.BayStock,0),new(0,10,215,18,0),
            new(1,1,1200,Settings.RidgeStock,0),new(2,3,990,0,0),new(3,4,1050,0,0)
        };
        Settlements=Array.AsReadOnly(home);
        Civilizations=Array.AsReadOnly(home.GroupBy(s=>s.CivId).Select(g=>new CivStatus(
            g.Key,regions[g.First().RegionId].Name,g.Sum(s=>s.Population),g.Sum(s=>s.Stock),0,0,g.Count(),true)).ToArray());
    }

    private void Enrol(int civ,int parent=-1,int born=0,int sovereign=-1)
    {
        var c=Civilizations[civ];
        var seat=Settlements.Where(s=>s.CivId==civ).OrderByDescending(s=>s.Population).ThenBy(s=>s.RegionId).FirstOrDefault();
        if(seat==null && !c.Alive)return;
        int town=seat==null?0:Place(civ,seat.RegionId)?.Id??0;
        _nations.Add(civ,new(civ,c.Name,parent,HomePlanet(civ),town,born>0?born:Year,
            parent<0?MigrationPreference(civ):MigrationPreference(parent),Sovereign:sovereign));
    }
    private void BeginCouncil()
    {
        RegisterSettlements();
        foreach(var c in Civilizations) if(c.Alive)Enrol(c.Id);
        foreach(var old in _places)
            if(!_nations.ContainsKey(old.CivId))
                _nations[old.CivId]=new(old.CivId,Civilizations[old.CivId].Name,-1,old.PlanetId,old.Id,
                    old.Founded,MigrationPreference(old.CivId),Math.Max(old.Ended,1));
        if(Relations.Contacted)_relations[(0,1)]=Relations;
        foreach(var (a,b) in Neighbours(Settlements))
        {
            var key=PairKey(a.CivId,b.CivId);
            if(_relations.ContainsKey(key))continue;
            _relations[key]=new(true,Year,a.PlanetId,Cooperative:JointIntent(0));
            RememberDiplomacy(Meeting(a,b,Seconds,_diplomacyHistory.Count+1));
        }
        foreach(var key in _relations.Keys.Order())
            _passes[key]=PassageReason(key.Item1,key.Item2,null)=="";
    }

    private IEnumerable<(Settlement,Settlement)> Neighbours(IEnumerable<Settlement> homes)
    {
        var byOwner=homes.Where(s=>s.Population>0).OrderBy(s=>s.CivId).ThenBy(s=>s.RegionId).ToArray();
        var encountered=new HashSet<(int,int)>();
        for(int i=0;i<byOwner.Length;i++)
        for(int j=i+1;j<byOwner.Length;j++)
        {
            var a=byOwner[i];var b=byOwner[j];
            if(a.CivId==b.CivId || a.PlanetId!=b.PlanetId ||
               a.RegionId!=b.RegionId && !Regions(a.PlanetId)[a.RegionId].Neighbors.Contains(b.RegionId))continue;
            if(encountered.Add((a.CivId,b.CivId)))yield return(a,b);
        }
    }

    private DiplomacyEvent Meeting(Settlement a,Settlement b,long time,long id) =>
        new(id,time,Year,"Contact",a.PlanetId,a.CivId,a.RegionId,b.CivId,b.RegionId,0,0,0,
            $"{Civilizations[a.CivId].Name}与{Civilizations[b.CivId].Name}的勘察队相遇，开始交换消息")
        {FromName=Civilizations[a.CivId].Name,ToName=Civilizations[b.CivId].Name};

    private string PassageReason(int a,int b,Preview? preview)
    {
        if(a==b)return "";
        if((uint)a>=Civilizations.Count || (uint)b>=Civilizations.Count ||
           !Civilizations[a].Alive || !Civilizations[b].Alive)return "已无在住聚落";
        if(HomePlanet(a)!=HomePlanet(b))return "需跨星航线";
        var terms=Mutual(a,b);
        if(!terms.Contacted)return "尚未相遇";
        if(terms.Trust<=-30)return "连续失约，暂缓借道";
        foreach(int office in new[]{a,b})
        {
            var seat=Seat(office);
            if(seat!=null && Gate(office,seat.RegionId,4,preview))return Civilizations[office].Name+"的转运场封路";
        }
        return "";
    }
    public bool CanPass(int a,int b)=>PassageReason(a,b,null)=="";
    public FrontierPlace? Seat(int office)
    {
        if(_nations.TryGetValue(office,out var info) && info.Seat>0 && _places[info.Seat-1] is {Active:true} seat && seat.CivId==office)
            return seat;
        return _places.Where(p=>p.Active && p.CivId==office).OrderByDescending(p=>p.Population).ThenBy(p=>p.Id).FirstOrDefault();
    }
    private int RelayAlly(int id,bool[] ready)
    {
        if(!HasCouncil)return 1-id;
        return Civilizations.Where(c=>c.Id!=id && c.Alive && HomePlanet(c.Id)==HomePlanet(id))
            .OrderByDescending(c=>Mutual(id,c.Id).Cooperative && ready[c.Id] && Development(c.Id).FedYears>=2 &&
                Development(c.Id).Materials>=AnnualInvestment/2)
            .ThenByDescending(c=>Mutual(id,c.Id).Trust).ThenBy(c=>c.Id).Select(c=>c.Id).FirstOrDefault(id==0?1:0);
    }
    private void CouncilNote(long at,string kind,int from,int to,int place,int people,int food,int materials,string text)
    {
        var entry=new CouncilEntry(_council.Count+1,at,Year,kind,from,to,place,people,food,materials,text);
        _council.Add(entry);
        using var ms=new MemoryStream();
        ms.Write(_councilHash); JsonSerializer.Serialize(ms,entry);
        _councilHash=SHA256.HashData(ms.GetBuffer().AsSpan(0,(int)ms.Length));
    }

    private object CouncilSnapshot()=>new
    {
        Nations,Borders,CouncilLog,Dispatches,Compacts,Received=_receivedCourier,
        Passes=_passes.OrderBy(k=>k.Key).Select(k=>new {A=k.Key.Item1,B=k.Key.Item2,Open=k.Value}),
        Charters=_charters.Order(),NextCourier,NextEmployeeId=_nextEmployeeId
    };
    private void WriteCouncil(BinaryWriter w)
    {
        w.Write(_councilHash);w.Write(_council.Count);w.Write(_nextEmployeeId);w.Write(_receivedCourier);
        foreach(var n in _nations.Values.OrderBy(c=>c.Id))
        {
            w.Write(n.Id);w.Write(n.Name);w.Write(n.Parent);w.Write(n.Home);w.Write(n.Seat);w.Write(n.Began);
            w.Write(n.Mobility);w.Write(n.Retired);w.Write(n.Successor);w.Write(n.Sovereign);
        }
        w.Write(-1);
        foreach(var (key,v) in _relations.OrderBy(t=>t.Key))
        {
            w.Write(key.Item1);w.Write(key.Item2);w.Write(v.Contacted);w.Write(v.ContactYear);w.Write(v.PlanetId);
            w.Write(v.Trust);w.Write(v.LastYear);w.Write(v.Cooperative);w.Write(v.FoodTotal);w.Write(v.KnowledgeTotal);
            w.Write(v.PledgeYear);w.Write(v.PledgedBy);w.Write(v.PledgedTo);w.Write(v.PledgedAmount);w.Write(v.PledgeEventId??0);
            w.Write(_passes.GetValueOrDefault(key));
        }
        w.Write(-1);
        foreach(var e in _mail.Skip(_receivedCourier))
        { w.Write(e.Id);w.Write(e.Sent);w.Write(e.Due);w.Write(e.Sender);w.Write(e.Addressee);w.Write(e.PlaceId);w.Write(e.Purpose); }
        w.Write(-1);
        foreach(var c in _compacts)
        {
            w.Write(c.Id);w.Write(c.Signed);w.Write(c.PartyA);w.Write(c.PartyB);w.Write(c.Host);w.Write(c.Guest);
            w.Write(c.PlaceId);w.Write(c.Principal);w.Write(c.Balance);w.Write(c.LastService);w.Write(c.State);
        }
        w.Write(-1);
        foreach(int id in _charters.Order())w.Write(id);
        w.Write(-1);
    }
}
