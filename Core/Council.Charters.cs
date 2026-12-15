namespace Cosmos.Core;

public sealed partial class World
{
    private long NextCourier=>_receivedCourier<_mail.Count?_mail[_receivedCourier].Due:long.MaxValue;
    private void SendCourier(long at,int from,int to,int site,string purpose)
    {
        // Travel time is fixed at dispatch. Deliveries preserve issue order even
        // when the addressee becomes part of another polity en route.
        var note=new Courier(_mail.Count+1,at,at+90*DaySeconds,from,to,site,purpose);
        _mail.Add(note);
        CouncilNote(at,"Send",from,to,site,0,0,0,$"第 {note.Id} 号信使出发 · {purpose}，预计 90 天后送达");
    }

    private void DeliverCouriers()
    {
        while(NextCourier<=Seconds)
        {
            var c=_mail[_receivedCourier];
            int receiver=Authority(c.Addressee);
            if(!Civilizations[receiver].Alive)receiver=-1;
            _mail[_receivedCourier++]=c with {DeliveredTo=receiver,Delivered=Seconds};
            var text=receiver<0?"无人接收":receiver==c.Addressee?Civilizations[receiver].Name+"收到":
                $"{Civilizations[receiver].Name}代原议会接收";
            CouncilNote(Seconds,"Receive",c.Sender,receiver,c.PlaceId,0,0,0,$"{text}第 {c.Id} 号来信 · {c.Purpose}");
        }
    }

    private static int RegionDistance(int a,int b)
    {
        int x=Math.Abs(a%4-b%4);
        return Math.Min(x,4-x)+Math.Abs(a/4-b/4);
    }

    private void UpdateCouncil(YearReport report)
    {
        long at=report.EndSeconds;
        foreach(var c in Civilizations)
        {
            if(!_nations.TryGetValue(c.Id,out var n) || n.Retired>0)continue;
            if(!c.Alive)
            {
                _nations[c.Id]=n with {Retired=report.Year};
                CouncilNote(at,"Gone",c.Id,-1,n.Seat,0,0,0,$"{n.Name}不再有在住居民，原约与遗址保留");
            }
            else if(Seat(c.Id) is {} seat && n.Seat!=seat.Id)
                _nations[c.Id]=n with {Seat=seat.Id};
        }

        foreach(var item in _relations.OrderBy(t=>t.Key))
        {
            var (a,b)=item.Key;
            bool pass=CanPass(a,b);
            if(_passes.TryGetValue(item.Key,out bool before) && before==pass && Year>1)continue;
            _passes[item.Key]=pass;
            string route=Civilizations[b].Name+"向"+Civilizations[a].Name+"借道";
            CouncilNote(at,pass?"Pass":"Block",b,a,Seat(a)?.Id??0,0,0,0,
                pass?route+"，双方开放转运场":route+"未获通行 · "+PassageReason(a,b,null));
        }
        ServiceCompacts(at);
        // Commit only after production, birth/death and the year's transport
        // ledger. Historical reports keep their original owners at settlement.
        foreach(var n in _nations.Values.OrderBy(n=>n.Id).ToArray())
        {
            if(n.Retired!=0 || n.Sovereign>=0 || _trails[n.Id]!=null || !Civilizations[n.Id].Alive)continue;
            if(n.Parent>=0)
            {
                if(CanRejoin(n))Rejoin(n,at);
                continue;
            }
            if(Seat(n.Id) is not {} seat)continue;
            foreach(var town in _places.Where(p=>p.CivId==n.Id && p.Active && p.Id!=seat.Id).OrderBy(p=>p.Id).ToArray())
            {
                int distance=RegionDistance(town.RegionId,seat.RegionId);
                if(_charters.Contains(town.Id) || distance<3 || Year-town.Founded<16 ||
                   town.Population<135 || town.Stock<2*((town.Population+9)/10) ||
                   _equipped[n.Id]!=0 || _refunded[n.Id]!=0 || !CanChangeOwner(town))continue;
                var petition=_mail.LastOrDefault(m=>m.PlaceId==town.Id && m.Purpose=="自治请求");
                if(petition==null)
                {
                    SendCourier(at,n.Id,n.Id,town.Id,"自治请求");
                    CouncilNote(at,"Petition",n.Id,n.Id,town.Id,town.Population,town.Stock,0,
                        $"{Regions(town.PlanetId)[town.RegionId].Name}距母城 {distance} 区，粮仓足够维持两年，居民申请自治");
                }
                else if(petition.DeliveredTo==n.Id && CanPassWithin(town))
                    GrantCharter(town,at);
                break;
            }
        }
        Relations=_relations.GetValueOrDefault((0,1))??new();
    }

    private bool CanPassWithin(FrontierPlace town)=>!RoadClosed(town.CivId,town.RegionId,4);
    private bool CanChangeOwner(FrontierPlace town) =>
        !Stations.Any(s=>s.PlanetId==town.PlanetId && s.RegionId==town.RegionId && s.OwnerId==town.CivId) &&
        !_trails.Any(t=>t?.Crew.ParentId==town.Id);

    private void GrantCharter(FrontierPlace town,long at)
    {
        int owner=town.CivId;
        string name=Regions(town.PlanetId)[town.RegionId].Name+"自治领";
        int id=NewOffice(town.PlanetId,name);
        var old=Development(owner);
        int share=(int)((long)old.Materials*town.Population/Civilizations[owner].Population);
        int loan=Math.Min(6,(old.Materials-share)/3);
        TransferTown(town,id);
        _developments[owner]=old with {Materials=old.Materials-share-loan};
        _developments[id]=DescribeDevelopment(old with {CivId=id,Materials=share+loan,ObservatoryRegion=old.Observatory?town.RegionId:-1},
            town.Population,false);
        Enrol(id,owner);
        _charters.Add(town.Id);
        _relations[PairKey(owner,id)]=new(true,Year,town.PlanetId,20,Year,true);
        _compacts.Add(new(_compacts.Count+1,at,owner,id,owner,id,town.Id,loan,loan,0,"自治共用通道"));
        CouncilNote(at,"Charter",owner,id,town.Id,town.Population,town.Stock,share+loan,
            $"{name}取得自治，保留地名与班组。分得 {share} 材料，借用 {loan} 材料");
        SendCourier(at,owner,id,town.Id,"确认借道和偿还约定");
    }

    private void ServiceCompacts(long at)
    {
        for(int i=0;i<_compacts.Count;i++)
        {
            var pact=_compacts[i];
            if(pact.Guest==pact.Host || pact.Balance<=0 || pact.LastService>=Year)continue;
            if(!Civilizations[pact.Host].Alive || !Civilizations[pact.Guest].Alive)
            {
                _compacts[i]=pact with {State="对方已消亡，余债封存"};continue;
            }
            if(!CanPass(pact.Guest,pact.Host))continue;
            var debtor=Development(pact.Guest);
            if(debtor.Materials<3 || debtor.FedYears==0)continue;
            var host=Development(pact.Host);
            _developments[pact.Guest]=debtor with {Materials=debtor.Materials-1};
            _developments[pact.Host]=host with {Materials=host.Materials+1};
            _compacts[i]=pact with {Balance=pact.Balance-1,LastService=Year,
                State=pact.Balance==1?"已还清，共用通道":pact.State};
            CouncilNote(at,"Repay",pact.Guest,pact.Host,pact.PlaceId,0,0,1,
                $"履行第 {pact.Id} 号约定，归还 1 材料，尚欠 {pact.Balance-1}");
        }
    }

    private bool CanRejoin(Nation n)
    {
        int mother=n.Parent;
        if(!Civilizations[mother].Alive || HomePlanet(n.Id)!=HomePlanet(mother) ||
            Year-n.Began<7 || _trails[mother]!=null || !CanPass(mother,n.Id) ||
            Stations.Any(s=>s.OwnerId==n.Id || s.PartnerId==n.Id))return false;
        if(_places.Any(p=>p.Active && p.CivId==n.Id && (Place(mother,p.RegionId)!=null || !CanChangeOwner(p))))return false;
        var town=Seat(n.Id);
        if(town==null || !CanPassWithin(town))return false;
        int reserve=2*((town.Population+9)/10);
        bool shortOfFood=town.Stock<reserve;
        bool commonWorks=Development(mother).OrbitalEngineering && !CanTransmit(n.Id) && CanTransmit(mother) &&
            _compacts.Any(p=>p.Guest==n.Id && p.Balance==0 && p.LastService>0);
        return (shortOfFood || commonWorks) && Mutual(n.Id,mother).Trust>=0;
    }

    private void Rejoin(Nation n,long at)
    {
        int source=n.Id,host=n.Parent;
        var old=Civilizations[source];
        int amount=Development(source).Materials;
        SendCourier(at,host,source,n.Seat,"并入后的通行与物资清单");
        foreach(var city in _places.Where(p=>p.Active && p.CivId==source).ToArray())TransferTown(city,host);
        _developments[host]=Development(host) with {Materials=checked(Development(host).Materials+amount)};
        _developments[source]=Vacant(source);
        _nations[source]=n with {Retired=Year,Successor=host};
        foreach(var key in _relations.Keys.Where(k=>k.Item1==source || k.Item2==source).Order().ToArray())
        {
            int other=key.Item1==source?key.Item2:key.Item1;
            var oldTerms=_relations[key];
            _relations[key]=oldTerms with {Contacted=false,Cooperative=false,PledgeYear=0,PledgedAmount=0,
                PledgedBy=-1,PledgedTo=-1,PledgeEventId=null};
            if(other==host || !oldTerms.Contacted)continue;
            var next=PairKey(other,host);
            var inherited=_relations.GetValueOrDefault(next)??new RelationState(true,Year,HomePlanet(host));
            if(oldTerms.PledgeYear>Year)
            {
                int from=oldTerms.PledgedBy==source?host:other,to=from==host?other:host;
                bool same=inherited.PledgedBy==from && inherited.PledgeYear==oldTerms.PledgeYear;
                inherited=inherited with {PledgeYear=oldTerms.PledgeYear,PledgedBy=from,PledgedTo=to,
                    PledgedAmount=(same?inherited.PledgedAmount:0)+oldTerms.PledgedAmount,PledgeEventId=oldTerms.PledgeEventId};
            }
            _relations[next]=inherited;
        }
        for(int i=0;i<_compacts.Count;i++)
        {
            var p=_compacts[i];
            if(p.Host!=source && p.Guest!=source)continue;
            int a=p.Host==source?host:p.Host,b=p.Guest==source?host:p.Guest;
            _compacts[i]=p with {Host=a,Guest=b,Balance=a==b?0:p.Balance,
                State=a==b?$"并入后内部抵销 {p.Balance} 材料":"新议会承接"};
        }
        CouncilNote(at,"Union",source,host,n.Seat,old.Population,old.Stock,amount,
            $"{n.Name}因生计或共建中继重回{Civilizations[host].Name}，人口、粮仓、工场与通行约定移交");
    }

    private void TransferTown(FrontierPlace t,int id)
    {
        int old=t.CivId,region=t.RegionId,src=Address(old,region),dest=Address(id,region);
        if(t.PlanetId!=HomePlanet(id) || _addresses[dest]!=0)throw new InvalidOperationException("辖区冲突。");
        var before=Settlements.Single(s=>s.CivId==old && s.RegionId==region);
        long founded=new CityArchitecture(this,before,true).Founded;
        _foundations[(id,t.PlanetId,region,null)]=founded;
        _foundations[(id,t.PlanetId,region,Civilizations[id].Name)]=founded;
        _addresses[src]=0;_addresses[dest]=t.Id;
        _markets[dest]=_markets[src];_markets[src]=default;
        _places[t.Id-1]=t with {CivId=id};
        if(_industry.Remove(src,out var industry))_industry.Add(dest,industry);
        for(int k=0;k<FieldNetwork.Count;k++)
        {
            _roadOrders.Remove((id,region,k));
            if(_roadOrders.Remove((old,region,k),out var orders))_roadOrders[(id,region,k)]=orders;
        }
        Settlements=Array.AsReadOnly(Settlements.Select(s=>s==before?s with {CivId=id}:s)
            .OrderBy(s=>s.CivId).ThenBy(s=>s.RegionId).ToArray());
        var civs=Civilizations.ToArray();
        foreach(int office in new[]{old,id})
        {
            var homes=Settlements.Where(s=>s.CivId==office).ToArray();
            int count=homes.Sum(s=>s.Population)+(_trails[office]?.Crew.People??0);
            civs[office]=civs[office] with {Population=count,Stock=homes.Sum(s=>s.Stock),
                SettlementCount=homes.Length,Alive=count>0};
        }
        Civilizations=Array.AsReadOnly(civs);
        InvalidateIndustry();
    }
}
