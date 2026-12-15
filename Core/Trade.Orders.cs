namespace Cosmos.Core;

public sealed record Quote(int Seller,int Buyer,Goods Item,int Offered,int UnitPrice,int Freight,int Days,int Hub,Vehicle Mode,int Legs)
{
    public int Total=>Offered*UnitPrice+Freight;
}

public sealed partial class World
{
    private static int SupplyGate(Goods item)=>item switch{ Goods.Timber=>0,Goods.Ore=>2,Goods.Rations=>1,_=>4 };
    private bool TradeRoad(FrontierPlace from,FrontierPlace to,Goods g)=>
        from.Active && to.Active && from.PlanetId==to.PlanetId && CanPass(from.CivId,to.CivId) &&
        !PassageClosed(from.CivId,from.RegionId,SupplyGate(g)) &&
        !PassageClosed(from.CivId,from.RegionId,4) && !PassageClosed(to.CivId,to.RegionId,4);
    private static int SegmentDays(Vehicle mode,bool multistage,int leg)=>!multistage?
        mode switch{Vehicle.Air=>17,Vehicle.Ship=>76,Vehicle.Rail=>48,_=>103}:
        leg switch{0=>84,1=>mode switch{Vehicle.Air=>38,Vehicle.Ship=>157,Vehicle.Rail=>134,_=>176},_=>128};
    private static Vehicle SegmentMode(Order order,int leg)=>order.Legs==3 && leg!=1?Vehicle.Wagon:order.Trunk;
    public IEnumerable<Quote> Offers(int buyer,Goods item,int desired)
    {
        if(desired<=0 || TradePlace(buyer) is not {Active:true} to ||
            item is Goods.Carry or Goods.Grain || !_depots.ContainsKey(buyer))yield break;
        foreach(var store in _depots.Values)
        {
            if(store.Place==buyer || store.Planet!=to.PlanetId || store.Amount(item)==0)continue;
            var from=_places[store.Place-1];
            if(!TradeRoad(from,to,item) || FreeHands(from.Id)<1)continue;
            int keep=item switch{Goods.Tools=>4,Goods.Boards=>8,Goods.Rations=>2,_=>1};
            if(Scene==StoryMap.Junction && item==Goods.Ore && from.RegionId==0)continue;
            int n=Math.Min(desired,store.Amount(item)-keep);
            if(n<1)continue;
            int age=Math.Min(CityAges.At(this,from.CivId),CityAges.At(this,to.CivId));
            bool coast=from.PlanetId==2 && from.RegionId<2 && to.RegionId<2;
            bool inland=Scene==StoryMap.Junction && from.RegionId==4 && to.RegionId==0 && item==Goods.Ore;
            bool remote=!Regions(to.PlanetId)[to.RegionId].Neighbors.Contains(from.RegionId);
            bool transship=inland || remote && age>=4;
            int hub=transship?from.Id:0;
            Vehicle mode=age>=6 && (remote || item==Goods.Rations)?Vehicle.Air:
                coast && (item!=Goods.Ore || age>=5)?Vehicle.Ship:age>=4?Vehicle.Rail:Vehicle.Wagon;
            int legs=transship?3:1;
            int days=10+SegmentDays(mode,transship,transship?1:0)+(transship?84+128+2*9:0);
            int freight=transship?15:mode switch{Vehicle.Ship=>4,Vehicle.Air=>14,Vehicle.Rail=>5,_=>7};
            int price=3+(int)item*2+Math.Max(0,desired-store.Amount(item)/2)+(transship?1:0);
            yield return new(store.Place,buyer,item,n,price,freight,days,hub,mode,legs);
        }
    }
    private void OrderSupplies()
    {
        foreach(int buyer in _depots.Keys.ToArray())
        {
            var to=_places[buyer-1];
            if(!to.Active)continue;
            var local=_depots[buyer];
            int missing=local.RequestedTools-local.UsedTools;
            bool junction=Scene==StoryMap.Junction;
            bool workshop=CityAges.At(this,to.CivId)>=2;
            var wants=new (Goods good,int need)[]{
                (Goods.Rations,to.Stock<(to.Population+39)/40?6-local.Rations:0),
                (Goods.Ore,workshop && (!junction || to.RegionId==0) && local.Tools<8?
                    (junction?9:4)+Math.Min(4,missing)-local.Ore:0),
                (Goods.Timber,local.Boards<4?5-local.Timber:0),
                (Goods.Tools,!junction && missing>1 && local.Ore<2?5-local.Tools:0),
                (Goods.Boards,local.Boards==0 && local.Timber==0?4:0)
            };
            foreach(var (good,need) in wants)
            {
                if(need<=0 || Carriers.Any(o=>o.Buyer==buyer && o.Item==good))continue;
                var best=Offers(buyer,good,Math.Min(10,need)).OrderBy(q=>q.Total*100/q.Offered+q.Days/4)
                    .ThenBy(q=>q.Days).ThenBy(q=>q.Seller).FirstOrDefault();
                if(best==null)continue;
                int id=_contracts.Count+1;
                var order=new Order(id,best.Seller,buyer,best.Item,best.Offered,best.UnitPrice,best.Freight,best.Hub,Seconds,
                    0,Seconds+best.Days*DaySeconds,Seconds+(best.Days+50)*DaySeconds,Seconds,Seconds+4*DaySeconds,0,
                    ContractStage.Reserved,best.Legs==1?best.Mode:Vehicle.Wagon,0,best.Legs,checked(1750000000+id),
                    "买卖双方确认报价，仓库不再出售这批货"){Trunk=best.Mode};
                MoveGoods(order.Seller,order.Item,-order.Amount,"订单预留",id);
                if(CapitalItem(good))PublishCapital(_depots[best.Seller].Office);
                _contracts.Add(order);_underWay.Add(id);
                Trace(order,order.Seller);
            }
        }
    }
    private void Trace(Order order,int town,int fee=0)
    {
        _contracts[order.Id-1]=order;
        if(!order.Active)_underWay.Remove(order.Id);
        _traces.Add(new(_traces.Count+1,Seconds,order.Id,town,order.Stage,order.Mode,order.Leg,order.Amount,fee,order.Reason));
        SealTrade(order.Id,Seconds,town,(int)order.Stage);
    }
    private void CheckTradeRoads()
    {
        if(!HasTrade)return;
        foreach(int id in _underWay.ToArray())
        {
            var o=_contracts[id-1];
            bool closed=!TradeRoad(_places[o.Seller-1],_places[o.Buyer-1],o.Item);
            if(closed && o.Stage is not (ContractStage.Returning or ContractStage.Delayed))HoldOrder(o);
            else if(!closed && o.Stage==ContractStage.Delayed)StepOrder(o);
        }
    }

    private void HoldOrder(Order o)
    {
        if(o.Held){ReleaseOrder(o,false);return;}
        Trace(o with{Stage=ContractStage.Delayed,At=Seconds,Due=Math.Min(o.Deadline,Seconds+15*DaySeconds),
            Interrupted=o.Stage,Frozen=o.Progress(Seconds),Remaining=Math.Max(1,o.Due-Seconds),Elapsed=Seconds-o.At,
            Reason="道路中断，货物随原班等候"},o.Seller);
    }

    private void ReleaseOrder(Order o,bool dispatched)
    {
        int next=o.Seller;
        if(_places[next-1] is {Active:false} old && Seat(old.CivId) is {} seat)next=seat.Id;
        MoveGoods(next,o.Item,o.Amount,dispatched?"折返卸货":"撤单释放",o.Id);
        if(CapitalItem(o.Item))PublishCapital(_depots[next].Office);
        Trace(o with{Stage=dispatched?ContractStage.Defaulted:ContractStage.Cancelled,Closed=Seconds,Due=Seconds,At=Seconds,
            Reason=dispatched?"逾期，原货已退回":"装车前道路中断，取消并退回预留"},next);
    }

    private void StepOrder(Order o)
    {
        var seller=_places[o.Seller-1];var buyer=_places[o.Buyer-1];
        bool open=TradeRoad(seller,buyer,o.Item);
        int days=SegmentDays(o.Mode,o.Legs>1,o.Leg);
        if(o.Stage==ContractStage.Returning)
        {
            if(o.Leg==0){ReleaseOrder(o,true);return;}
            int prior=o.Leg-1;
            var mode=SegmentMode(o,prior);
            Trace(o with{Mode=mode,Leg=prior,At=Seconds,Due=Seconds+SegmentDays(mode,true,prior)*DaySeconds,
                Frozen=1,Reason="转运后随原单折返"},seller.Id);
            return;
        }
        if(o.Dispatched>0 && (Seconds>=o.Deadline || !buyer.Active))
        {
            double part=o.Stage==ContractStage.Delayed?o.Frozen:o.Progress(Seconds);
            if(o.Stage==ContractStage.Transfer || o.Stage==ContractStage.Delayed && o.Interrupted==ContractStage.Transfer)part=1;
            Trace(o with{Stage=ContractStage.Returning,At=Seconds,Frozen=part,Due=Seconds+Math.Max(1,(long)(part*days*DaySeconds)),
                Reason="交期已过或收货地撤离，原货原路折返"},seller.Id);
            return;
        }
        if(o.Stage==ContractStage.Delayed)
        {
            if(!open)
            {
                _contracts[o.Id-1]=o with{Due=Math.Min(o.Deadline,Seconds+15*DaySeconds)};
                return;
            }
            long spent=o.Elapsed;
            Trace(o with{Stage=o.Interrupted,At=Seconds-spent,Due=Math.Min(o.Deadline,Seconds+o.Remaining),
                Frozen=0,Remaining=0,Elapsed=0,Reason="道路恢复，继续原来的班次"},seller.Id);
            return;
        }
        if(!open){HoldOrder(o);return;}
        switch(o.Stage)
        {
            case ContractStage.Reserved:
                Trace(o with{Stage=ContractStage.Loading,At=Seconds,Due=Seconds+6*DaySeconds,Reason="司机到站，核对装货单"},seller.Id);
                break;
            case ContractStage.Loading:
                Trace(o with{Stage=ContractStage.Moving,Dispatched=Seconds,At=Seconds,Due=Seconds+days*DaySeconds,
                    Reason="装载完成，原批次启程"},seller.Id);
                break;
            case ContractStage.Moving when o.Leg+1<o.Legs:
                var hub=_depots[o.Hub];
                _depots[o.Hub]=hub with{Handled=hub.Handled+o.Amount};
                Trace(o with{Stage=ContractStage.Transfer,At=Seconds,Due=Math.Min(o.Deadline,Seconds+9*DaySeconds),
                    Reason="卸到转运台，等待"+SegmentMode(o,o.Leg+1).Label()},o.Hub);
                break;
            case ContractStage.Transfer:
                int leg=o.Leg+1;
                var mode=SegmentMode(o,leg);
                Trace(o with{Stage=ContractStage.Moving,Mode=mode,Leg=leg,At=Seconds,
                    Due=Math.Min(o.Deadline,Seconds+SegmentDays(mode,true,leg)*DaySeconds),
                    Reason="同一批货换乘"+mode.Label()},o.Hub);
                break;
            case ContractStage.Moving:
                MoveGoods(o.Buyer,o.Item,o.Amount,"订单交付",o.Id);
                var local=_depots[o.Buyer];
                _depots[o.Buyer]=local with{ReceivedLoads=local.ReceivedLoads+1,FreightCost=local.FreightCost+o.Freight};
                if(CapitalItem(o.Item))PublishCapital(buyer.CivId);
                Trace(o with{Stage=ContractStage.Delivered,Closed=Seconds,At=Seconds,Due=Seconds,Reason="仓库签收并结清运费"},buyer.Id,o.Freight);
                break;
        }
    }
}
