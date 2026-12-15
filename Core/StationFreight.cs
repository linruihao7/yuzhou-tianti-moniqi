namespace Cosmos.Core;

public sealed partial class World
{
    // Each cradle accepts four units. Cargo never counts both as a part and as stock.
    private void OrderSections(OrbitalStation s,PortAddress source,int start,params StationPart[] sections)
    {
        int office=source==s.Source?s.Owner:s.Ally;
        var order=new StationOrder(++_stationOrderId,source,office,Seconds,4*sections.Length,sections.Length);
        s.Requests.Add(order);
        foreach(var part in sections)
        {
            var m=s.Part(part);
            if(m.Stage!=StationStage.Empty||s.Flights.Any(t=>t.Part==part&&t.Active&&t.Kind==StationCargo.Module))
                throw new InvalidOperationException("该接口已装配或另有预约。");
            var trip=ReserveStationTrip(s,source,order.Id,StationCargo.Module,part,4,0,start);
            m.OrderId=order.Id;m.TripId=trip.Id;
        }
    }

    private StationTrip ReserveStationTrip(OrbitalStation s,PortAddress from,int orderId,StationCargo kind,StationPart part,
        int units,int food,int start)
    {
        var bin=Inventory(from.Town)!;
        if(units>bin.Available||units+food>4)throw new InvalidOperationException("专仓缺货或运载超限。");
        int carry=Math.Min(units,bin.Carry);
        int boards=Math.Min(units-carry,bin.Boards);
        if(orderId==0)
        {
            orderId=++_stationOrderId;
            s.Requests.Add(new(orderId,from,bin.Office,Seconds,units,0));
        }
        var prior=s.Flights.LastOrDefault(t=>t.Source==from&&t.Phase==StationPhase.Home&&
            !s.Flights.Any(later=>later.Id>t.Id&&later.Vessel==t.Vessel));
        int batch=++_weatherBatch;
        var order=prior==null?new Manifest(new(from,batch,OrbitalPart.Freighter),from,bin.Office,1,batch,Seconds):
            prior.Manifest.Reuse(from,bin.Office,batch,Seconds);
        long window=Seconds+start*DaySeconds;
        var trip=new StationTrip(++_stationTripId,order,orderId,kind,part,carry,boards,units-carry-boards,food,window)
            {Due=window};
        s.Flights.Add(trip);
        TransferStationReserve(s,trip,-1);
        StationNote($"{PortName(from)}工厂分配货批 {batch}，专仓预留 {units} 份材料、{food} 份粮。",part,trip.Id);
        return trip;
    }

    private void TransferStationReserve(OrbitalStation s,StationTrip t,int sign)
    {
        int town=t.Source.Town;
        string reason=sign<0?"合港专仓预留":"合港撤单退回";
        MoveGoods(town,Goods.Carry,t.Carry*sign,reason,lot:t.Manifest.Batch);
        MoveGoods(town,Goods.Boards,t.Boards*sign,reason,lot:t.Manifest.Batch);
        MoveGoods(town,Goods.Tools,t.Tools*sign,reason,lot:t.Manifest.Batch);
        MoveGoods(town,Goods.Grain,t.Food*sign,reason,lot:t.Manifest.Batch);
        PublishCapital(t.Manifest.BuilderCiv);
        s.Cost-=sign*t.Units;
        if(t.Source==s.Source)s.OwnerPaid-=sign*t.Units;
        s.FoodCost-=sign*t.Food;
    }

    private void CancelStationTrip(OrbitalStation s,StationTrip t)
    {
        if(t.Phase>StationPhase.Loading)return;
        TransferStationReserve(s,t,1);
        if(t.PassengerId!=0&&t.Kind==StationCargo.Crew)
            s.Roster.Single(p=>p.TripId==t.Id).Returned=Seconds;
        t.Berth=-1;
        StationPhaseAt(t,StationPhase.Cancelled,0,"任务取消，专仓货物退还原城，释放船位。");
    }

    private void StationPhaseAt(StationTrip t,StationPhase phase,long duration,string text)
    {
        t.Phase=phase;t.Since=Seconds;t.Due=duration==0?long.MaxValue:Seconds+duration;
        StationNote(text,t.Part,t.Id);
    }

    private void AdvanceStationTrip(OrbitalStation s,StationTrip t)
    {
        const long day=DaySeconds;
        var m=s.Part(t.Part);
        switch(t.Phase)
        {
            case StationPhase.Reserved:
            case StationPhase.Loading:
                if(t.Kind!=StationCargo.Evacuation)
                {
                    var p=ResolvePort(t.Source);
                    bool congested=t.Phase==StationPhase.Reserved&&s.Supply==StationSupply.Delayed&&
                        s.Flights.Count(a=>a.Source==t.Source&&a.Phase==StationPhase.Loading)>=2;
                    if(congested||p is not {Active:true}||p.CivId!=t.Manifest.BuilderCiv||
                       PassageClosed(p.CivId,p.RegionId,4)||FrozenEra(p.CivId)||!GroundStationReady(p)||SolarStorm)
                    {
                        t.Missed++;t.Due=t.Window=Seconds+OrbitalMotion.Period;
                        StationNote(m.Name+(congested?"错过窗口，两条转运线均被占用":"暂缓发射，地面通路或供电中断")+"，留待下一窗口。",t.Part,t.Id);
                        return;
                    }
                }
                if(t.Phase==StationPhase.Reserved)
                {
                    StationPhaseAt(t,StationPhase.Loading,day,"工厂交货，转运车装入发射场。");
                    return;
                }
                if(t.Kind==StationCargo.Crew)
                {
                    var rider=s.Roster.Single(p=>p.TripId==t.Id);
                    if(Person(rider.PersonId) is not {Alive:true,Journey:0} current||current.Home!=rider.Home||
                        !s.Part(StationPart.Habitat).Active)
                    {
                        CancelStationTrip(s,t);return;
                    }
                    rider.Departed=Seconds;rider.Location=StationLocation.Outbound;t.Aboard=1;
                    Memo(current,"StationDepart","从家门出发，乘接驳船前往合港站",at:Seconds);
                }
                t.Launched=Seconds;
                StationPhaseAt(t,StationPhase.Outbound,3*day,"发射入轨，开始交会。");
                return;
            case StationPhase.Outbound:
                StationPhaseAt(t,StationPhase.Queued,0,"抵达等待区，申请泊位。");
                return;
            case StationPhase.Approach:
                StationPhaseAt(t,StationPhase.Aligning,day/2,"切换近程导引，对齐舱口。");
                return;
            case StationPhase.Aligning:
                t.LockedAt=Seconds;
                StationPhaseAt(t,StationPhase.Locked,day/2,"锁定成功，等候接收确认。");
                return;
            case StationPhase.Locked:
                StationPhaseAt(t,StationPhase.Unloading,day/2,t.Kind==StationCargo.Evacuation?"打开返程舱门，等待人员上船。":"开启舱门，开始卸货。");
                return;
            case StationPhase.Unloading:
                if(t.Delivered!=0||t.LockedAt==0)throw new InvalidOperationException("重复签收或尚未锁定。");
                if(t.Kind==StationCargo.Module)
                {
                    if(m.Stage!=StationStage.Empty||m.TripId!=t.Id)throw new InvalidOperationException("接口或订单不匹配。");
                    m.Material=t.Units;m.Stage=StationStage.Stored;m.Since=Seconds;
                }
                else
                {
                    s.Food+=t.Food;s.Spares+=t.Units;
                    ReceiveStationCrew(s,t);
                    RefreshStation(s);
                }
                t.Delivered=Seconds;
                if(t.Berth==1&&s.Part(StationPart.Dock).Active&&s.OnDuty>0&&t.Cargo>0)
                    StationResult(s,StationPart.Dock,t.Id,t.Cargo);
                StationPhaseAt(t,StationPhase.Departing,day/2,$"航次 {t.Id} 签收完成，开始解锁。");
                return;
            case StationPhase.Departing:
                t.Berth=-1;
                StationPhaseAt(t,StationPhase.Returning,3*day,"释放泊位，沿返航轨道回港。");
                return;
            case StationPhase.Returning:
                t.Returned=Seconds;
                StationPhaseAt(t,StationPhase.Home,0,"原船归港，等待下轮任务。");
                if(t.Aboard>0)
                {
                    var passenger=s.Roster.Single(p=>p.TripId==t.Id&&p.Location==StationLocation.Returning);
                    passenger.Location=StationLocation.Home;passenger.Returned=Seconds;t.Aboard=0;
                    if(Person(passenger.PersonId) is {Alive:true} person)
                        Memo(person,"StationHome","结束站内轮班，乘原船返乡",at:Seconds);
                    StationNote(passenger.Name+"返乡，保留原工号与家族记录。",passenger.Part,t.Id);
                }
                if(s.Supply==StationSupply.Stopped&&s.OnDuty+s.InTransit==0&&!s.Flights.Any(a=>a.Active))AbandonStation(s);
                return;
        }
    }

    private void AdmitStationShips(OrbitalStation s)
    {
        foreach(var t in s.Flights.Where(t=>t.Phase==StationPhase.Queued).OrderBy(t=>t.Since).ThenBy(t=>t.Id))
        {
            // The first shipment docks at the construction collar before the core is energised.
            int count=Math.Max(1,s.Berths);
            int slot=-1;
            for(int i=0;i<count;i++)
            {
                int candidate=count==2&&t.Kind==StationCargo.Supply?1-i:i;
                if(!s.Flights.Any(a=>a.Berth==candidate)){slot=candidate;break;}
            }
            if(slot<0)break;
            t.Berth=t.LastBerth=slot;
            StationPhaseAt(t,StationPhase.Approach,DaySeconds/2,$"预约 {slot+1} 号泊位，接近对接口。");
        }
    }

    private void AdvanceAssembly(OrbitalStation s)
    {
        foreach(var m in s.Modules)
        {
            if(m.Due>Seconds)continue;
            switch(m.Stage)
            {
                case StationStage.Extending:AssemblyPhase(m,StationStage.Aligning,"调整舱轴，瞄准接口");break;
                case StationStage.Aligning:AssemblyPhase(m,StationStage.Fastening,"收拢夹具，紧固承力接头");break;
                case StationStage.Fastening:
                    m.InstalledAt=Seconds;
                    AssemblyPhase(m,StationStage.Testing,"结构已锁定，隔离测试供电与密封");break;
                case StationStage.Testing:
                    m.OnlineAt=Seconds;
                    AssemblyPhase(m,StationStage.Online,"试运行完成，接通供电与数据通路");
                    RefreshStation(s);
                    break;
            }
        }
        if(s.Abandoned||s.Modules.Any(m=>m.Due!=long.MaxValue))return;
        var next=s.Modules.FirstOrDefault(m=>m.Stage==StationStage.Stored&&
            (m.Part==StationPart.Core||s.Part(StationPart.Core).Active)&&
            s.Flights.Any(t=>t.Id==m.TripId&&t.Phase>=StationPhase.Returning));
        if(next!=null)AssemblyPhase(next,StationStage.Extending,"伸展机械臂，提取已签收构件");
    }
    private void AssemblyPhase(StationModule m,StationStage phase,string text)
    {
        m.Stage=phase;m.Since=Seconds;m.Due=phase==StationStage.Online?long.MaxValue:Seconds+DaySeconds;
        StationNote(m.Name+" · "+text,m.Part,m.TripId);
    }
}
