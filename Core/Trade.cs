namespace Cosmos.Core;

public enum Goods { Timber,Ore,Boards,Tools,Rations,Carry,Grain }
public enum Vehicle { Wagon,Rail,Ship,Air }
public enum ContractStage { Reserved,Loading,Moving,Transfer,Delayed,Returning,Delivered,Cancelled,Defaulted }
public sealed record Warehouse(int Place,int Office,int Planet,int Region,int Timber,int Ore,int Boards,
    int Tools,int Rations,int Carry,int Grain,int RequestedTools,int UsedTools,int MissedTools,
    int ReceivedLoads,int Handled,int FreightCost,int OperatingDays)
{
    public bool RepairsDue {get;init;}
    public int Available=>Boards+Tools+Carry;
    public int Amount(Goods type)=>type switch
    {
        Goods.Timber=>Timber,Goods.Ore=>Ore,Goods.Boards=>Boards,Goods.Tools=>Tools,
        Goods.Rations=>Rations,Goods.Carry=>Carry,_=>Grain
    };
}
public sealed record GoodsEntry(int Id,long At,int Year,int Place,int Office,Goods Item,int Delta,int Before,int After,
    string Reason,int Contract,int Lot);
public sealed record ProcessLot(int Id,int Place,int Office,long Started,long Due,long Finished,Goods Ingredient,
    Goods Product,int Input,int Output,int Waste,int Employees,int Kilowatts,string Reason)
{
    public bool Pending=>Finished==0;
}
public sealed record Order(int Id,int Seller,int Buyer,Goods Item,int Amount,int UnitPrice,int Freight,int Hub,
    long Signed,long Dispatched,long PlanArrival,long Deadline,long At,long Due,long Closed,
    ContractStage Stage,Vehicle Mode,int Leg,int Legs,int Driver,string Reason)
{
    public Vehicle Trunk {get;init;}
    public ContractStage Interrupted {get;init;}
    public long Remaining {get;init;}
    public long Elapsed {get;init;}
    public double Frozen {get;init;}
    public bool Active=>Closed==0;
    public bool InTransit=>Active && Dispatched!=0;
    public bool Held=>Active && Dispatched==0;
    public int Value=>checked(UnitPrice*Amount+Freight);
    public double Progress(long second)
    {
        if(Stage==ContractStage.Delayed)return Frozen;
        if(Stage==ContractStage.Transfer)return 1;
        double t=Due<=At?0:Math.Clamp((second-At)/(double)(Due-At),0,1);
        return Stage==ContractStage.Returning?Frozen*(1-t):t;
    }
}
public sealed record Waybill(int Id,long At,int Order,int Place,ContractStage Stage,Vehicle Mode,
    int Segment,int Units,int Paid,string Reason);

public static class TradeWords
{
    public static string Label(this Goods kind)=>kind switch
    {
        Goods.Timber=>"木材",Goods.Ore=>"矿石",Goods.Boards=>"建材",Goods.Tools=>"工具",Goods.Rations=>"口粮",
        Goods.Carry=>"旧料",_=>"原粮"
    };
    public static string Label(this Vehicle mode)=>mode switch
    { Vehicle.Rail=>"货运列车",Vehicle.Ship=>"商船",Vehicle.Air=>"货机",_=>"商队" };
    public static string Label(this ContractStage stage)=>stage switch
    {
        ContractStage.Reserved=>"预留",ContractStage.Loading=>"装车",ContractStage.Moving=>"在途",ContractStage.Transfer=>"转运",
        ContractStage.Delayed=>"受阻",ContractStage.Returning=>"折返",ContractStage.Delivered=>"交付",ContractStage.Cancelled=>"撤单",_=>"违约"
    };
}

public sealed partial record CivSettings
{
    public static CivSettings Junction=>Partnership.Extend(5,StoryMap.Junction) with
        {BayStock=110,RidgeStock=130,BayPreference=0,ValleyCapacity=1780};
}

public sealed partial class World
{
    public bool HasTrade=>Phase>=5;
    private readonly SortedDictionary<int,Warehouse> _depots=[];
    private readonly List<GoodsEntry> _supplyBook=[];
    private readonly List<ProcessLot> _runs=[];
    private readonly List<Order> _contracts=[];
    private readonly List<Waybill> _traces=[];
    private readonly SortedSet<int> _atWork=[],_underWay=[];
    private long _reviewAt=long.MaxValue;
    private ulong _tradeSeal=14695981039346656037UL;

    public IReadOnlyList<GoodsEntry> GoodsBook=>_supplyBook.AsReadOnly();
    public IReadOnlyList<ProcessLot> Manufacturing=>_runs.AsReadOnly();
    public IReadOnlyList<Order> Orders=>_contracts.AsReadOnly();
    public IReadOnlyList<Waybill> Waybills=>_traces.AsReadOnly();
    public IEnumerable<Order> Carriers=>_underWay.Select(id=>_contracts[id-1]);
    public IEnumerable<ProcessLot> Factories=>_atWork.Select(id=>_runs[id-1]);
    public Order? Freight(int id)=>id>0 && id<=_contracts.Count?_contracts[id-1]:null;
    public int Held(int town,Goods kind)=>Carriers.Where(o=>o.Held && o.Seller==town && o.Item==kind).Sum(o=>o.Amount);
    public int OnBoard(Goods kind)=>Carriers.Where(o=>o.InTransit && o.Item==kind).Sum(o=>o.Amount);
    private FrontierPlace? TradePlace(int id)=>id>0 && id<=_places.Count?_places[id-1]:null;
    public Warehouse? Inventory(int town)=>_depots.TryGetValue(town,out var room)?
        room with{Grain=TradePlace(town) is {Active:true} p?p.Stock:0}:null;
    public IEnumerable<Warehouse> Warehouses=>_depots.Keys.Select(id=>Inventory(id)!);
    public int Capital(int office)=>_depots.Values.Where(r=>r.Office==office).Sum(r=>r.Available);
    private static bool CapitalItem(Goods g)=>g is Goods.Boards or Goods.Tools or Goods.Carry;

    private void PrepareJunction()
    {
        var map=Regions(2).ToArray();
        map[0]=map[0] with{Offset=5,Water=.89,Capacity=166};
        map[1]=map[1] with{Offset=5,Water=.88,Capacity=210};
        map[4]=map[4] with{Offset=4,Water=.91,Capacity=141};
        _regions[1]=Array.AsReadOnly(map);
        var places=new Settlement[]{new(0,0,980,Settings.BayStock,0),new(0,1,890,Settings.RidgeStock,0),new(0,4,570,76,0)};
        Settlements=Array.AsReadOnly(places);
        Civilizations=Array.AsReadOnly(new[]{new CivStatus(0,"岬海联市",places.Sum(p=>p.Population),places.Sum(p=>p.Stock),0,0,3,true),
            new CivStatus(1,"待定居",0,0,0,0,0,false)});
    }

    private void BeginTrade()
    {
        RegisterStores();
        foreach(var civ in Civilizations.Where(c=>c.Alive))
        {
            var capital=Seat(civ.Id)??_places.First(t=>t.Active && t.CivId==civ.Id);
            int stock=Development(civ.Id).Materials;
            if(Settings.History?.At(_annualDigests.Count) is {Previous:not null} || _reports.Count>0)
                MoveGoods(capital.Id,Goods.Carry,stock,"旧版年界结转");
            else if(Scene==StoryMap.Junction && civ.Id==0)
            {
                // The industrial start reallocates the original 70 units. No
                // second generic material store survives the split.
                MoveGoods(capital.Id,Goods.Boards,stock-43,"建城储备");
                MoveGoods(capital.Id,Goods.Timber,7,"建城储备");
                MoveGoods(Place(0,1)!.Id,Goods.Ore,22,"矿镇备货");
                MoveGoods(Place(0,4)!.Id,Goods.Ore,14,"山路备用矿");
            }
            else
            {
                MoveGoods(capital.Id,Goods.Boards,stock-stock/3,"建城储备");
                MoveGoods(capital.Id,Goods.Tools,stock/3,"建城储备");
            }
            PublishCapital(civ.Id);
        }
        _reviewAt=Geological?long.MaxValue:Seconds+10*DaySeconds;
    }
    private void RegisterStores()
    {
        foreach(var p in _places.Where(t=>t.Active))
            if(!_depots.ContainsKey(p.Id))_depots.Add(p.Id,new(p.Id,p.CivId,p.PlanetId,p.RegionId,0,0,0,0,0,0,0,0,0,0,0,0,0,0));
    }

    // A warehouse is the only source of spendable materials. The development
    // field is a read-through sum used by the existing technology and relay AI.
    private void PublishCapital(int office)
    {
        if((uint)office>=_developments.Length)return;
        var d=_developments[office];
        int ready=Capital(office);
        if(d.Materials!=ready)_developments[office]=DescribeDevelopment(d with{Materials=ready},Civilizations[office].Population,
            HasPaths?d.FedYears==0:Settlements.Any(s=>s.CivId==office && s.HungryYears>0));
    }

    private void SealTrade(int id,long at,int delta,int detail)
    {
        unchecked
        {
            _tradeSeal=(_tradeSeal^(ulong)at)*1099511628211UL;
            _tradeSeal=(_tradeSeal^(uint)id)*1099511628211UL;
            _tradeSeal=(_tradeSeal^(uint)delta)*1099511628211UL;
            _tradeSeal=(_tradeSeal^(uint)detail)*1099511628211UL;
        }
    }
    private void MoveGoods(int town,Goods kind,int delta,string reason,int contract=0,int lot=0,long at=-1)
    {
        if(delta==0)return;
        if(at<0)at=Seconds;
        var store=_depots[town];
        int before=kind==Goods.Grain?_places[town-1].Stock:store.Amount(kind);
        int after=checked(before+delta);
        if(after<0)throw new InvalidOperationException($"仓库 {town} {kind} {before} {delta} {reason}");
        if(kind==Goods.Grain)ChangeGrain(town,delta);
        else _depots[town]=kind switch
        {
            Goods.Timber=>store with{Timber=after},Goods.Ore=>store with{Ore=after},
            Goods.Boards=>store with{Boards=after},Goods.Tools=>store with{Tools=after},
            Goods.Carry=>store with{Carry=after},Goods.Rations=>store with{Rations=after},
            _=>throw new InvalidOperationException("无效的货物类别")
        };
        _supplyBook.Add(new(_supplyBook.Count+1,at,Year,town,store.Office,kind,delta,before,after,reason,contract,lot));
        SealTrade(town,at,delta,(int)kind);
    }
    private void ChangeGrain(int town,int delta)
    {
        var p=_places[town-1];
        if(!p.Active || p.Stock+delta<_received[p.CivId,p.RegionId])throw new InvalidOperationException("粮仓已关闭或本年救济粮被挪用。");
        FreezeWork();
        var next=Settlements.ToArray();
        int index=Array.FindIndex(next,s=>s.CivId==p.CivId && s.PlanetId==p.PlanetId && s.RegionId==p.RegionId);
        next[index]=next[index] with{Stock=checked(next[index].Stock+delta)};
        if(next[index].Stock!=p.Stock+delta)throw new InvalidOperationException("粮仓与聚落不一致");
        Settlements=Array.AsReadOnly(next);
        var all=Civilizations.ToArray();
        all[p.CivId]=all[p.CivId] with{Stock=checked(all[p.CivId].Stock+delta)};
        Civilizations=Array.AsReadOnly(all);
        _places[town-1]=p with{Stock=next[index].Stock};
        InvalidateIndustry();
    }

    private void TakeSupplies(int office,int preferred,int units,string purpose,long at,int transferTo=0)
    {
        if(units<=0)return;
        // Prefer salvaged supplies and construction stock across the
        // administration before diverting a single tool from a repair crew.
        foreach(var kind in purpose=="拓荒领用"?new[]{Goods.Tools,Goods.Carry,Goods.Boards}:new[]{Goods.Carry,Goods.Boards,Goods.Tools})
        {
            foreach(var source in _depots.Values.Where(d=>d.Office==office && d.Available>0)
                .OrderByDescending(d=>d.Place==preferred).ThenBy(d=>d.Place).ToArray())
            {
                int n=Math.Min(units,_depots[source.Place].Amount(kind));
                if(n==0)continue;
                MoveGoods(source.Place,kind,-n,purpose,at:at);
                if(transferTo>0)MoveGoods(transferTo,kind,n,purpose,at:at);
                units-=n;
                if(units==0)return;
            }
        }
        throw new InvalidOperationException("实际可用材料少于分配量 "+purpose+" "+units);
    }

    private void RegisterHarvest(SettlementReport row,long end)
    {
        if(row.Population==0)return;
        var town=_places.Last(p=>p.CivId==row.CivId && p.PlanetId==row.PlanetId && p.RegionId==row.RegionId &&
            (p.Active || p.Ended==Year));
        var work=_currentWork[DistrictKey(row.CivId,row.RegionId)];
        MoveGoods(town.Id,Goods.Timber,work.Received(0),"林场送达",at:end);
        MoveGoods(town.Id,Goods.Ore,work.Received(2),"矿场送达",at:end);
    }

    private void CloseStores(YearReport report)
    {
        RegisterStores();
        foreach(int town in _depots.Keys.ToArray())
        {
            // An earlier evacuation may have just deposited goods here.
            var store=_depots[town];
            var site=_places[store.Place-1];
            if(site.Active)
            {
                _depots[site.Id]=store with{Office=site.CivId,RepairsDue=store.RequestedTools-store.UsedTools>=4};
                continue;
            }
            if(site.Ended!=report.Year)continue;
            // Former households take liftable goods to a surviving town. No
            // new occupation at the same coordinates can claim the warehouse.
            var destination=Seat(store.Office);
            if(destination==null)continue;
            foreach(var g in Enum.GetValues<Goods>())
            {
                if(g==Goods.Grain)continue;
                int n=store.Amount(g);
                MoveGoods(site.Id,g,-n,"撤城转移",at:report.EndSeconds);
                MoveGoods(destination.Id,g,n,"撤城接收",at:report.EndSeconds);
            }
        }
        // A charter or union decides the exact division in the political
        // ledger. Settle it in kind, retaining every item's classification.
        foreach(var c in Civilizations.Where(c=>c.Alive))
        {
            int due=Development(c.Id).Materials-Capital(c.Id);
            if(due<=0 || Seat(c.Id) is not {} seat)continue;
            foreach(var from in Civilizations)
            {
                int n=Math.Min(due,Capital(from.Id)-Development(from.Id).Materials);
                if(n<=0)continue;
                TakeSupplies(from.Id,0,n,"合并、自治或还款",report.EndSeconds,seat.Id);
                due-=n;
                if(due==0)break;
            }
            if(due!=0)throw new InvalidOperationException($"第 {report.Year} 年，政区 {c.Id} 交割尚缺 {due} 份实物");
        }
        foreach(var c in Civilizations.Where(c=>c.Alive))
            if(Development(c.Id).Materials!=Capital(c.Id))throw new InvalidOperationException($"第 {report.Year} 年政区 {c.Id} 还有未结清物资");
    }
}
