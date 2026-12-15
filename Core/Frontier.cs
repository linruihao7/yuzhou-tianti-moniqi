using System.Security.Cryptography;

namespace Cosmos.Core;

/// <summary>一支拓荒队的独立收据。期初从母城领用，在途、消耗和入城数量分别列出。返城时结清。</summary>
public sealed record FrontierBalance(int TripId,int CivId,int PlanetId,int Origin,int Target,
    int People,int Food,int Tools,int FoodUsed,int ToolsUsed,int FoodDelivered,int ToolsReturned,
    int DepartYear,int EndYear,int NewPlaceId,string Result);

public sealed partial class World
{
    // Historical records append in age order. The fast lookup only contains the
    // current occupants. The same district may be settled many times.
    private readonly List<FrontierPlace> _places=[];
    private readonly List<FrontierBalance> _receipts=[];
    private readonly List<FrontierNews> _frontierLog=[];
    private int[] _addresses=new int[24];
    private Trail?[] _trails=new Trail?[2];
    private Market[] _markets=new Market[24];
    private int[] _equipped=new int[2],_refunded=new int[2],_refundAt=new int[2];
    private readonly HashSet<int> _abandoned=[];
    private byte[] _trailHash=new byte[32];
    private bool _registered;
    private readonly record struct Market(TownTrade Next,int Years,int Idle,int Closed,int LastScout);
    private static int Address(int civ,int region)=>civ*12+region;

    private IReadOnlyList<FrontierPlace>? _townView;
    public IReadOnlyList<FrontierPlace> Places { get { RegisterSettlements(); return _townView??=_places.AsReadOnly(); } }
    public IReadOnlyList<FrontierNews> FrontierLog => _frontierLog.AsReadOnly();
    public IReadOnlyList<FrontierBalance> FrontierBalances => _receipts.AsReadOnly();
    public int PioneerPopulation=>_trails.Sum(t=>t?.Crew.People??0);

    public FrontierPlace? Place(int civ,int region)
    {
        if(!Frontier || (uint)civ>=Civilizations.Count || (uint)region>=12)return null;
        RegisterSettlements();
        int id=_addresses[Address(civ,region)];
        return id==0?null:_places[id-1];
    }

    private void RegisterSettlements()
    {
        if(_registered || !Frontier)return;
        _registered=true;
        // Imported histories have no earlier expedition registry. Create local
        // identifiers in stable order at the rules boundary, never in click order.
        foreach(var s in Settlements)
            RegisterTown(s,0,Settings.FrontierYears+1,"原有聚落，按实际出货观察产业");
    }

    private FrontierPlace RegisterTown(Settlement s,int parent,int year,string text)
    {
        int key=Address(s.CivId,s.RegionId);
        if(_addresses[key]!=0)throw new InvalidOperationException("同一地块已有该文明主城。");
        var town=new FrontierPlace(_places.Count+1,parent,s.CivId,s.PlanetId,s.RegionId,year,0,
            s.Population,s.Stock,TownTrade.Mixed,text);
        _places.Add(town);_addresses[key]=town.Id;_markets[key]=default;
        return town;
    }

    private void Notice(long at,int year,FrontierPlace town,int trip,string kind,string text)
    {
        var e=new FrontierNews(at,year,town.CivId,town.PlanetId,town.RegionId,town.Id,trip,kind,text);
        _frontierLog.Add(e);
        // Keep the digest cost independent of the number of bygone towns.
        using var buffer=new MemoryStream();
        using var w=new BinaryWriter(buffer);
        w.Write(_trailHash);w.Write(at);w.Write(year);w.Write(e.CivId);w.Write(e.PlanetId);
        w.Write(e.RegionId);w.Write(e.PlaceId);w.Write(trip);w.Write(kind);w.Write(text);
        _trailHash=SHA256.HashData(buffer.GetBuffer().AsSpan(0,(int)buffer.Length));
    }

    private void WriteFrontier(BinaryWriter w)
    {
        RegisterSettlements();
        w.Write(_trailHash);w.Write(_frontierLog.Count);w.Write(_receipts.Count);w.Write(_places.Count);
        for(int i=0;i<_addresses.Length;i++)
        {
            int id=_addresses[i];w.Write(id);
            if(id==0)continue;
            var t=_places[id-1];var m=_markets[i];
            w.Write(t.ParentId);w.Write(t.PlanetId);w.Write(t.Founded);w.Write(t.Population);w.Write(t.Stock);
            w.Write((int)t.Trade);w.Write((int)m.Next);w.Write(m.Years);w.Write(m.Idle);w.Write(m.Closed);w.Write(m.LastScout);
        }
        foreach(var trail in _trails)
        {
            w.Write(trail!=null);
            if(trail is not {} t)continue;
            var r=t.Crew;
            w.Write(r.Id);w.Write(r.ParentId);w.Write(r.CivId);w.Write(r.PlanetId);w.Write(r.Origin);w.Write(r.Target);
            w.Write(r.People);w.Write(r.Food);w.Write(r.Tools);w.Write(r.Departed);w.Write(r.Arrival);w.Write((int)r.Stage);
            w.Write(t.Next);w.Write(t.Supply);w.Write(t.Packed);w.Write(t.Time);w.Write(t.Reuse);
        }
    }

    // A working mine, a landing pier and farm traffic compete on *delivered*
    // material. A dominant trade must persist across two complete seasons of
    // annual accounts, or three to replace an established specialisation.
    private void CloseTrade(SettlementReport r,long end)
    {
        int key=Address(r.CivId,r.RegionId);
        var town=_places[_addresses[key]-1];
        var m=_markets[key];
        var work=_currentWork[DistrictKey(r.CivId,r.RegionId)];
        int ore=work.Received(2),wood=work.Received(0),farm=work.Food,fish=r.Harvest-farm;
        bool mines=ore>=4 && ore>=wood && work.Sites[2] is { Hands:>0 };
        bool fishing=fish>=3 && r.PlanetId==2 && r.RegionId<2;
        bool farming=farm>0 && work.Sites[1] is { Hands:>0 };
        var desired=mines?TownTrade.Mine:fishing?TownTrade.Port:
            farming && farm>=2*(wood+ore)?TownTrade.Farm:TownTrade.Mixed;
        int idle=ore==0?m.Idle+1:0;
        bool shut=RoadClosed(r.CivId,r.RegionId,2);
        int closed=shut?m.Closed+1:0;
        int streak=m.Next==desired?m.Years+1:1;
        _markets[key]=new(desired,streak,idle,closed,m.LastScout);
        string reason=town.Reason;
        if(work.Sites[1] is { Reassigned:{} artisan } depot &&
            depot.Staff.Any(p=>p.Id==artisan.Id))
            Notice(end,Year,town,0,"Retrain",$"矿工 {artisan.Id} 转入农庄运粮岗，沿用 {artisan.Service} 天工龄");
        if(town.Trade==TownTrade.Mine && idle==1)
        {
            reason=shut?"矿道封闭，货物待运":Landscape().Land[Patch(r.PlanetId,r.RegionId)].Ore==0?
                "矿脉采尽，清运完毕，原矿工回到本地劳动力队列":"矿场没有交货，等下年度复核";
            Notice(end,Year,town,0,"Idle",reason);
        }
        if(streak>=(town.Trade==TownTrade.Mixed?2:3) && town.Trade!=desired)
        {
            reason=$"连续 {streak} 年以{desired.Label()}生产为主，本年送达矿 {ore}、木 {wood}、农粮 {farm}，卸鱼 {fish}";
            Notice(end,Year,town,0,"Trade",$"{town.Trade.Label()}转为{desired.Label()}。{reason}");
            town=town with {Trade=desired};
        }
        if(r.FinalPopulation>0)
        {
            _places[town.Id-1]=town with {Population=r.FinalPopulation,Stock=r.Remaining,Reason=reason};
            return;
        }
        var residual=work.Close().Yards;
        int lost=residual.Take(3).Sum(s=>s.Stock+s.Load);
        reason=(r.Deaths==r.Population?"连续断粮，末户消失":"最后一批居民迁走")+
            $"。末年 {r.Population} 人，迁出 {r.Outgoing}，死亡 {r.Deaths}，封存余粮 {r.Remaining}、未送达物资 {lost}";
        _places[town.Id-1]=town with {Ended=Year,Population=r.Population,Stock=r.Remaining,Reason=reason};
        _abandoned.Add(Patch(r.PlanetId,r.RegionId));
        _addresses[key]=0;_markets[key]=default;
        Notice(end,Year,town,0,"Abandon",reason);
    }
}
