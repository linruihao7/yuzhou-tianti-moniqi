namespace Cosmos.Core;

public sealed partial class World
{
    private long NextMarket
    {
        get
        {
            long date=_reviewAt;
            foreach(int id in _underWay)date=Math.Min(date,_contracts[id-1].Due);
            foreach(int id in _atWork)date=Math.Min(date,_runs[id-1].Due);
            return date;
        }
    }

    private void AdvanceMarket()
    {
        foreach(int id in _atWork.ToArray())
            if(_runs[id-1].Due<=Seconds)FinishLot(_runs[id-1]);
        foreach(int id in _underWay.ToArray())
            if(_contracts[id-1].Due<=Seconds)StepOrder(_contracts[id-1]);
        if(_reviewAt>Seconds)return;
        long year=SocialEpoch+(Year-1)*YearSeconds;
        _reviewAt=Seconds-year>=280*DaySeconds?year+YearSeconds+10*DaySeconds:Seconds+90*DaySeconds;
        RegisterStores();
        if(Geological || Settlements.Count==0)return;
        foreach(var p in _places.Where(p=>p.Active).ToArray())UseStores(p);
        foreach(var p in _places.Where(p=>p.Active).ToArray())OpenMills(p);
        OrderSupplies();
    }

    private void UseStores(FrontierPlace place)
    {
        int id=place.Id;
        var room=_depots[id];
        int reserve=(place.Population+9)/10;
        if(HasPaths && Seconds-SocialEpoch-(Year-1)*YearSeconds<=10*DaySeconds)
        {
            int capacity=reserve*(Development(place.CivId).Storage?40:18)+place.Population*2+100;
            int excess=place.Stock-Math.Max(capacity,_received[place.CivId,place.RegionId]);
            if(excess>0)MoveGoods(id,Goods.Grain,-((excess+9)/10),"露天余粮受潮损耗");
        }
        if(room.Rations>0 && place.Stock<reserve/2)
        {
            int unpack=Math.Min(room.Rations,Math.Max(1,reserve/2-place.Stock));
            MoveGoods(id,Goods.Rations,-unpack,"开袋供餐");
            MoveGoods(id,Goods.Grain,unpack,"口粮入灶");
        }
        if(CityAges.At(this,place.CivId)<4)return;
        // Shore cranes, workshops and freight yards create real continuing
        // demand. Backlog survives a disrupted season, with a bounded crew.
        room=_depots[id];
        bool port=place.Trade==TownTrade.Port || place.PlanetId==2 && place.RegionId==0;
        int demand=port?2:place.Population>=700?1:0;
        if(demand==0)return;
        int requested=room.RequestedTools+demand;
        int need=requested-room.UsedTools;
        int use=Math.Min(Math.Min(need,port?5:2),room.Tools);
        if(use>0)
        {
            MoveGoods(id,Goods.Tools,-use,port?"港口修护":"维护工坊");
            PublishCapital(place.CivId);
        }
        _depots[id]=_depots[id] with{RequestedTools=requested,UsedTools=room.UsedTools+use,
            MissedTools=room.MissedTools+Math.Max(0,demand-use),
            OperatingDays=room.OperatingDays+(use>=demand?90:90*use/demand)};
    }

    private Works? LocalWorks(FrontierPlace p)
    {
        if(!p.Active || Geological)return null;
        int k=DistrictKey(p.CivId,p.RegionId);
        if(_workAt!=SocialEpoch+(Year-1)*YearSeconds || _workCommand!=NextCommandId)Forecast();
        return _currentWork.GetValueOrDefault(k);
    }

    // Unassigned residents can move to a mill or a long-haul convoy. The
    // local yard posts, including their own drivers, are already occupied.
    public int FreeHands(int town)
    {
        if(TradePlace(town) is not {Active:true} p || LocalWorks(p) is not {} process)return 0;
        int used=0;
        foreach(var yard in process.Sites)if(yard!=null)used+=yard.Hands;
        foreach(int id in _atWork)if(_runs[id-1].Place==town)used+=_runs[id-1].Employees;
        foreach(int id in _underWay)if(_contracts[id-1].Seller==town)used++;
        return Math.Max(0,process.ResidentHands-used-RescueStaff(town)-GroundSupport(town));
    }
    public int AvailablePower(int town)
    {
        if(TradePlace(town) is not {Active:true} p || LocalWorks(p) is not {} site ||
            PassageClosed(p.CivId,p.RegionId,5) || site.Sites[5] is not { Enabled:true } power ||
            Seconds<power.First)return 0;
        int active=0;
        foreach(int id in _atWork)if(_runs[id-1].Place==town)active+=_runs[id-1].Kilowatts;
        return Math.Max(0,site.Power-site.Draw-active);
    }

    private void OpenMills(FrontierPlace p)
    {
        int id=p.Id;
        bool electric=CityAges.At(this,p.CivId)>=4;
        bool atHarbor=Scene==StoryMap.Junction && p.RegionId==0;
        foreach(var kind in new[]{Goods.Tools,Goods.Boards,Goods.Rations})
        {
            var d=Inventory(id)!;
            bool food=kind==Goods.Rations;
            var input=kind switch{Goods.Tools=>Goods.Ore,Goods.Boards=>Goods.Timber,_=>Goods.Grain};
            int employees=food?1:electric?3:2;
            int power=electric && !food?1:0;
            int amount=d.Amount(input);
            if(food)
            {
                int keep=(p.Population+9)/10+_received[p.CivId,p.RegionId];
                amount=Math.Max(0,amount-keep);
                if(d.Rations>=Math.Max(6,p.Population/45))continue;
            }
            // Port workshops import rough ore. A mine keeps most of its
            // ore available for export and for reserves along the inland road.
            bool exporting=Scene==StoryMap.Junction && p.RegionId!=0 && kind==Goods.Tools;
            if(exporting)
            {
                var port=Place(p.CivId,0);
                var terminal=port!=null?_depots.GetValueOrDefault(port.Id):null;
                bool priority=terminal!=null && terminal.RequestedTools-terminal.UsedTools>=4;
                amount=Math.Max(0,amount-(priority?16:9));
            }
            int capacity=food?4:atHarbor && kind==Goods.Tools?7:electric?5:3;
            int count=Math.Min(amount,capacity);
            if(count<2 && (!electric && count==1 || kind==Goods.Boards && count==1))capacity=1;
            string stop=count==0?"等待"+input.Label():count<2 && capacity>1?"待凑足一批":
                FreeHands(id)<employees?"没有空闲班组":power>0 && AvailablePower(id)<power?"停电，等待供电":
                PassageClosed(p.CivId,p.RegionId,4)?"转运场封路":"";
            int batch=_runs.Count+1;
            if(stop.Length>0)
            {
                // Report a stopped line when the cause changes, not every
                // quarter that the same ore seam stays empty.
                if(_lineState.GetValueOrDefault((id,kind))==stop)continue;
                _lineState[(id,kind)]=stop;
                _runs.Add(new(batch,id,p.CivId,Seconds,Seconds,Seconds,input,kind,0,0,0,0,0,stop));
                SealTrade(id,Seconds,0,batch);
                continue;
            }
            _lineState[(id,kind)]="";
            MoveGoods(id,input,-count,"投料",lot:batch);
            int days=electric?(food?20:32):54;
            _runs.Add(new(batch,id,p.CivId,Seconds,Seconds+days*DaySeconds,0,input,kind,count,0,0,employees,power,"加工中"));
            _atWork.Add(batch);
        }
    }
    private readonly Dictionary<(int Town,Goods Item),string> _lineState=[];
    public string LineState(int town,Goods item)=>_lineState.GetValueOrDefault((town,item))??"";
    private void FinishLot(ProcessLot lot)
    {
        var p=_places[lot.Place-1];
        int waste=lot.Input==1?0:Math.Max(1,lot.Input/5);
        bool offline=!p.Active || lot.Kilowatts>0 && PassageClosed(p.CivId,p.RegionId,5);
        if(!p.Active)waste=lot.Input;
        if(offline && p.Active)
        {
            _runs[lot.Id-1]=lot with{Due=Seconds+12*DaySeconds,Reason="暂停供电，在制品封存"};
            return;
        }
        var done=lot with {Output=lot.Input-waste,Waste=waste,Finished=Seconds,
            Reason=p.Active?"入库":"作坊撤离，在制品损失"};
        _atWork.Remove(lot.Id);
        _runs[lot.Id-1]=done;
        SealTrade(lot.Id,Seconds,done.Output,done.Waste);
        MoveGoods(lot.Place,done.Product,done.Output,"完工",lot:done.Id);
        if(CapitalItem(done.Product))PublishCapital(p.CivId);
    }

    // Every arrival, change of profession and yearly book is reconstructed
    // from the command stream. Checkpoint the live jobs and cumulative seals
    // rather than adding thousands of redundant snapshots to old histories.
    private object TradeSnapshot()=>new
    {
        Depots=Warehouses.ToArray(),Lots=Factories.ToArray(),Active=Carriers.ToArray(),ReviewAt=_reviewAt,
        LedgerCount=_supplyBook.Count,LotCount=_runs.Count,OrderCount=_contracts.Count,
        Trips=_traces.Count,Chain=_tradeSeal,Lines=_lineState.OrderBy(x=>x.Key)
            .Select(x=>new{x.Key.Town,x.Key.Item,x.Value}).ToArray()
    };
    private void WriteTrade(BinaryWriter w)
    {
        w.Write(_tradeSeal);w.Write(_reviewAt);
        w.Write(_supplyBook.Count);w.Write(_runs.Count);w.Write(_contracts.Count);w.Write(_traces.Count);
        foreach(var d in _depots.Values)
        {
            w.Write(d.Place);w.Write(d.Office);w.Write(d.Planet);w.Write(d.Region);w.Write(d.Carry);w.Write(d.Timber);
            w.Write(d.Ore);w.Write(d.Boards);w.Write(d.Tools);w.Write(d.Rations);w.Write(d.FreightCost);
            w.Write(d.RequestedTools);w.Write(d.UsedTools);w.Write(d.MissedTools);w.Write(d.Handled);
            w.Write(d.ReceivedLoads);w.Write(d.OperatingDays);w.Write(d.RepairsDue);
        }
        foreach(int id in _atWork)
        {
            var b=_runs[id-1];w.Write(id);w.Write(b.Place);w.Write(b.Started);w.Write(b.Due);w.Write(b.Input);w.Write((int)b.Product);
        }
        foreach(int id in _underWay)
        {
            var o=_contracts[id-1];w.Write(id);w.Write(o.Seller);w.Write(o.Buyer);w.Write(o.Hub);w.Write(o.Signed);w.Write(o.Due);
            w.Write((int)o.Item);w.Write(o.Amount);w.Write(o.At);w.Write(o.Deadline);w.Write(o.Freight);w.Write(o.Dispatched);
            w.Write(o.UnitPrice);w.Write((int)o.Mode);w.Write(o.Driver);w.Write(o.Leg);w.Write((int)o.Stage);
            w.Write((int)o.Trunk);w.Write((int)o.Interrupted);w.Write(o.Remaining);w.Write(o.Elapsed);w.Write(o.Frozen);
        }
    }
}
