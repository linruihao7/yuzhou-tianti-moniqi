namespace Cosmos.Core;

public sealed partial class World
{
    // Reserve the ore itself just once. A reservation is a claim on the
    // remaining seam, not another stockpile. Dispatch independently reserves
    // space at the receiving port before committing a vessel.
    private void IssueForgeOrders(ForgeProgram f)
    {
        if(f.Scenario==ForgeScenario.Depleted)
        {
            RequestForgeLot(f,8);
            RequestForgeLot(f,8);
        }
        else for(int i=0;i<(f.Busy?32:1);i++)RequestForgeLot(f,10);
    }

    private void RequestForgeLot(ForgeProgram f,int request)
    {
        int claimed=f.Lots.Where(b=>b.Location==ForgeLocation.Seam).Sum(b=>b.Mass-b.Extracted);
        int mass=Math.Min(request,f.Ore-claimed);
        if(mass<=0)return;
        var lot=new ForgeBatch(++_weatherBatch,f.Mine,f.Owner,request,mass,Seconds);
        f.Lots.Add(lot);
        ForgeNote(f,$"货批 {lot.Id} 申请 {request} 份，按剩余矿权核准 {mass} 份。",lot.Id);
    }

    private void CancelForgeOrders(ForgeProgram f)
    {
        f.Mining=false;
        foreach(var lot in f.Lots.Where(b=>b.Location is ForgeLocation.Seam or ForgeLocation.Bin))
        {
            lot.Location=ForgeLocation.Cancelled;lot.Reserved=0;
            ForgeNote(f,$"撤销货批 {lot.Id}，释放预约，已采 {lot.Extracted} 份留在料仓。",lot.Id);
        }
    }

    private void ResumeForgeOrders(ForgeProgram f)
    {
        foreach(var b in f.Lots.Where(b=>b.Location==ForgeLocation.Cancelled))
        {
            b.Location=b.Extracted<b.Mass?ForgeLocation.Seam:ForgeLocation.Bin;
            if(b.Location==ForgeLocation.Bin)b.Window=Seconds+2*DaySeconds;
        }
    }

    private void MineForge(ForgeProgram f)
    {
        f.Mining=false;
        if(f.Evacuated||!f.Demand)return;
        int free=f.BinCapacity-f.Bin;
        if(free<=0)
        {
            ForgeWait(f,"矿场料仓已满，采掘臂停转，等待发运。");
            return;
        }
        int lanes=f.Busy?32:2,rig=0;
        foreach(var b in f.Lots)
        {
            if(b.Location!=ForgeLocation.Seam)continue;
            if(lanes--<=0||free<=0)break;
            int take=Math.Min(2,Math.Min(free,Math.Min(f.Ore,b.Mass-b.Extracted)));
            if(take<=0)break;
            f.Mining=true;f.Shifts++;f.Extracted+=take;b.Extracted+=take;free-=take;
            int spoil=(f.Extracted+1)/2;
            f.ShiftsLog.Add(new(f.Shifts,++rig,b.Id,Seconds,take,spoil-f.Spoil));
            f.Spoil=spoil;
            if(b.Extracted<b.Mass)continue;
            b.Mined=Seconds;b.Location=ForgeLocation.Bin;
            // The launch window is fixed before dispatch. A missed departure
            // never turns into an instantaneous arrival at the other port.
            b.Window=Seconds+(f.Silver?3:2)*DaySeconds;
            ForgeNote(f,$"货批 {b.Id} 入仓 {b.Mass} 份，矿脊还剩 {f.Ore} 份。",b.Id);
        }
        if(f.Ore!=0)return;
        f.Mining=false;f.Evacuated=true;f.ClosedAt=Seconds;
        ForgeNote(f,"尾脉采尽，封矿撤走采掘臂，保留坑壁和转运料仓。");
    }

    private void ShiftForgeLift(ForgeProgram f)
    {
        if(!f.Elevator)return;
        var lot=f.Lots.FirstOrDefault(b=>b.Location==ForgeLocation.Lift);
        if(lot==null)
        {
            if(f.LiftSteps>0)f.LiftSteps--;
            return;
        }
        f.LiftSteps++;
        if(f.LiftSteps<4)return;
        lot.Location=ForgeLocation.Platform;lot.Transferred=Seconds;
        ForgeNote(f,$"同步端站签收货批 {lot.Id}，爬升器空载下行。",lot.Id);
    }

    private void DispatchForge(ForgeProgram f)
    {
        foreach(var ship in f.Fleet)
        {
            if(ship.Leg!=ForgeLeg.Idle||!f.Maintenance)continue;
            ChangeForgeLeg(f,ship,ForgeLeg.Service,4,"空船进坞检修，保留原船籍。");
        }
        foreach(var b in f.Lots)
        {
            if(b.Location is not (ForgeLocation.Bin or ForgeLocation.Platform)||
               b.Location==ForgeLocation.Platform&&!f.Elevator)continue;
            if(b.Reserved==0)
            {
                if(!f.Warehouse||f.Capacity-f.Stored-f.Reserved<b.Mass)
                {
                    ForgeWait(f,"目的仓没有空位，订单在原港等候。");continue;
                }
                b.Reserved=b.Mass;
                ForgeNote(f,$"岬海轨道仓为货批 {b.Id} 预留 {b.Mass} 份空位。",b.Id);
            }
            if(!f.Shipping&&b.Location!=ForgeLocation.Platform)
            {
                ForgeWait(f,"停航，原料积压在矿场，保留原运单。");continue;
            }
            if(f.Elevator&&b.Location==ForgeLocation.Bin)
            {
                if(f.LiftCargo!=0||f.LiftSteps!=0)continue;
                b.Location=ForgeLocation.Lift;
                ForgeNote(f,$"货批 {b.Id} 从碎银地面仓转入爬升器，质量 {b.Mass}。",b.Id);
                continue;
            }
            if(b.Window+DaySeconds<=Seconds)
            {
                long interval=4*DaySeconds;
                b.Window+=(Seconds-b.Window+interval-DaySeconds)/interval*interval;
            }
            if(b.Window>Seconds)continue;
            var ship=f.Fleet.FirstOrDefault(s=>s.Leg==ForgeLeg.Idle);
            if(ship==null)
            {
                ForgeWait(f,$"{PortName(f.Source)}货批 {b.Id} 等船，{(f.Maintenance?"船队检修":"在役船均已签约")}。");
                continue;
            }
            int fuel=f.Elevator?3:4;
            if(f.Tank<fuel)
            {
                if(f.Fuel&&f.Feed==0&&f.IncomingDrums==0&&f.Shipping&&f.Warehouse&&f.Demand)
                {
                    RefillForge(f,fuel);
                    return;
                }
                if(f.IncomingDrums==0)ForgeWait(f,"加注罐余量不足，顺延到下一班。");
                continue;
            }
            f.Services.Add(new(Seconds,ship.Id,b.Id,ship.Fuel,ship.Fuel+fuel,f.Tank,f.Tank-fuel));
            f.Tank-=fuel;ship.Fuel+=fuel;
            ship.Batch=b.Id;ship.Cargo=b.Mass;ship.Trips++;ship.Queued=ship.RejectedAt=0;
            b.Arrived=b.Locked=b.Returned=0;
            b.Loaded=Seconds;b.Trip=ship.Trips;b.Ship=ship.Id;b.Location=ForgeLocation.Ship;
            if(f.Phase==ForgePhase.Mining)f.Phase=ForgePhase.Haul;
            ChangeForgeLeg(f,ship,ForgeLeg.Loading,2,$"预约生效，加注 {fuel} 份，装入 {b.Mass} 份矿。");
        }
    }

    // Only an approved, loaded-at-origin lot with a real launch window can
    // request reserve drums. Charging a new feed manifest must never install
    // the founding equipment a second time or refill a ship in flight.
    private void RefillForge(ForgeProgram f,int perShip)
    {
        int waiting=f.Lots.Count(b=>b.Reserved>0&&
            (b.Location==ForgeLocation.Bin||b.Location==ForgeLocation.Platform&&f.Elevator));
        if(waiting==0)return;
        int drums=(waiting*perShip-f.Tank+31)/32;
        var bin=Inventory(f.Source.Town);
        var city=ResolvePort(f.Source);
        string cause=city is not {Active:true}||city.CivId!=f.Owner||bin==null||bin.Office!=f.Owner?
            "原工坊已停用":StationObstacle(city,drums,0);
        if(cause.Length>0||bin==null)
        {
            ForgeWait(f,"补料未发，"+cause+"，退还未启运仓位。");
            foreach(var b in f.Lots.Where(b=>b.Location==ForgeLocation.Bin||
                b.Location==ForgeLocation.Platform&&f.Elevator))
            {
                b.Reserved=0;b.Location=ForgeLocation.Cancelled;
            }
            return;
        }
        int carry=Math.Min(drums,bin.Carry);
        int boards=Math.Min(drums-carry,bin.Boards);
        f.FeedManifest=++_weatherBatch;
        void Move(Goods kind,int amount)=>MoveGoods(f.Source.Town,kind,-amount,"锻星补充原料",lot:f.FeedManifest);
        Move(Goods.Carry,carry);Move(Goods.Boards,boards);Move(Goods.Tools,drums-carry-boards);
        PublishCapital(f.Owner);
        f.Cost+=drums;f.Carry+=carry;f.Boards+=boards;f.ExtraDrums+=drums;
        f.IncomingDrums=drums;f.FeedDue=Seconds+4*DaySeconds;
        ForgeNote(f,$"原料耗尽，工坊补料单 {f.FeedManifest} 实发 {drums} 桶，四天后抵达。",f.FeedManifest);
    }

    private void ChangeForgeLeg(ForgeProgram f,ForgeShip s,ForgeLeg leg,int days,string note)
    {
        s.HeldAt=s.Remaining=0;s.Frozen=0;
        s.Leg=leg;s.Since=Seconds;s.Due=days==0?long.MaxValue:Seconds+days*DaySeconds;
        ForgeNote(f,$"运矿船 {s.Id} · "+note,s.Batch,s.Id);
    }

    private void HoldForgeShips(ForgeProgram f)
    {
        foreach(var s in f.Fleet)
        {
            if(s.HeldAt>0||s.Due==long.MaxValue||s.Leg is not
                (ForgeLeg.Loading or ForgeLeg.Transfer or ForgeLeg.Lock or ForgeLeg.Unload))continue;
            if(f.Powered&&(f.Warehouse||s.Leg is not (ForgeLeg.Lock or ForgeLeg.Unload)))continue;
            s.Frozen=s.Progress(Seconds);s.Remaining=Math.Max(1,s.Due-Seconds);
            s.HeldAt=Seconds;s.Due=long.MaxValue;
        }
    }

    private void ResumeForgeShips(ForgeProgram f)
    {
        foreach(var s in f.Fleet)
        {
            if(s.HeldAt==0||!f.Warehouse&&s.Leg is ForgeLeg.Lock or ForgeLeg.Unload)continue;
            s.Since+=Seconds-s.HeldAt;s.Due=Seconds+s.Remaining;
            s.HeldAt=s.Remaining=0;s.Frozen=0;
        }
    }

    private static void UseForgeFuel(ForgeShip s,int amount)
    {
        if(s.Fuel<amount)throw new InvalidOperationException("未备齐往返燃料。");
        s.Fuel-=amount;s.Used+=amount;
    }

    private void CruiseForge(ForgeProgram f,ForgeShip s)
    {
        UseForgeFuel(s,2);
        var source=f.Silver?Position(4):
            (IceMission.Asteroid.Radius*Math.Cos(IceMission.Asteroid.AngleAt(Seconds)),
             IceMission.Asteroid.Radius*Math.Sin(IceMission.Asteroid.AngleAt(Seconds)));
        var home=Position(f.Source.Planet);
        double range=Math.Sqrt(Math.Pow(source.Item1-home.X,2)+Math.Pow(source.Item2-home.Y,2));
        int days=3+(int)Math.Ceiling(range*4);
        ChangeForgeLeg(f,s,ForgeLeg.Cruise,days,$"驶向岬海轨道港，预计 {days} 天后到达。");
    }

    private void ForgeReturn(ForgeProgram f,ForgeShip s,ForgeBatch b)
    {
        UseForgeFuel(s,1);
        int days=(int)Math.Max(1,(b.Arrived-b.Loaded)/DaySeconds);
        ChangeForgeLeg(f,s,ForgeLeg.Return,days,s.Cargo>0?"带原货批返回始发港。":"空载返回原港。");
    }

    private void ReconsiderForgeQueue(ForgeProgram f)
    {
        foreach(var s in f.Fleet)
        {
            if(f.Warehouse){s.RejectedAt=0;continue;}
            if(s.Leg is not (ForgeLeg.Queue or ForgeLeg.Lock or ForgeLeg.Unload))continue;
            if(s.RejectedAt==0)s.RejectedAt=Seconds;
            if(Seconds-s.RejectedAt<16*DaySeconds)continue;
            var b=f.Trace(s.Batch)!;
            b.Reserved=0;
            if(s.Berth>=0)ChangeForgeLeg(f,s,ForgeLeg.Depart,1,"目的仓连续停收十六天，解锁并带货返运。");
            else ForgeReturn(f,s,b);
        }
    }

    private static void AssignForgeModules(ForgeProgram f,ForgeShip ship,ForgeBatch b)
    {
        // Most of a busy port is modular storage. Each room has an actual
        // receiver and a metered share, even for a single ten-unit manifest.
        int count=f.Busy?4:1;
        for(int i=0;i<count;i++)
        {
            int index=f.Sections.FindIndex(m=>m.Berth==ship.Berth&&m.Received==0);
            if(index<0)index=ship.Berth+(i*f.Berths);
            var prior=f.Sections[index];
            int mass=(i+1)*b.Mass/count-i*b.Mass/count;
            f.Sections[index]=prior with{Batch=b.Id,Received=prior.Received+mass};
        }
    }

    private void AdvanceForgeShips(ForgeProgram f)
    {
        foreach(var ship in f.Fleet)
        {
            if(ship.Due>Seconds)continue;
            if(ship.Leg==ForgeLeg.Service)
            {
                if(f.Maintenance||!f.Powered){ship.Due=long.MaxValue;continue;}
                EndForgeService(f,ship);continue;
            }
            var b=f.Trace(ship.Batch)??throw new InvalidOperationException("船上运单无对应货批。");
            if((!f.Powered&&ship.Leg is ForgeLeg.Loading or ForgeLeg.Transfer or ForgeLeg.Lock or ForgeLeg.Unload)||
               (!f.Warehouse&&ship.Leg is ForgeLeg.Lock or ForgeLeg.Unload))
            {
                ship.Due=Seconds+DaySeconds;
                ForgeWait(f,!f.Warehouse?"目的仓停收，货留船中，原泊位不重复签收。":"装卸设备断电，保留船货与锁定状态。");
                continue;
            }
            switch(ship.Leg)
            {
                case ForgeLeg.Loading:
                    if(f.Silver&&!f.Elevator)
                    {
                        UseForgeFuel(ship,1);
                        ChangeForgeLeg(f,ship,ForgeLeg.Climbing,2,"碎银离表，接近近轨转运台。");
                    }
                    else
                    {
                        if(!f.Elevator)UseForgeFuel(ship,1);
                        CruiseForge(f,ship);
                    }
                    break;
                case ForgeLeg.Climbing:
                    b.Location=ForgeLocation.Platform;ship.Cargo=0;b.Transferred=Seconds;
                    ChangeForgeLeg(f,ship,ForgeLeg.Transfer,2,"货批卸到碎银近轨台，等待核签。");
                    break;
                case ForgeLeg.Transfer:
                    b.Location=ForgeLocation.Ship;ship.Cargo=b.Mass;
                    CruiseForge(f,ship);
                    break;
                case ForgeLeg.Cruise:
                    ship.Queued=b.Arrived=Seconds;
                    ChangeForgeLeg(f,ship,ForgeLeg.Queue,0,"进入岬海等待区，按抵达时刻排队。");
                    break;
                case ForgeLeg.Approach:
                    b.Locked=Seconds;
                    ChangeForgeLeg(f,ship,ForgeLeg.Lock,f.Busy?3:1,$"对准并锁定 {ship.Berth+1} 号泊位。");
                    break;
                case ForgeLeg.Lock:
                    ChangeForgeLeg(f,ship,ForgeLeg.Unload,f.Busy?6:2,"舱门开启，转运臂卸货。");
                    break;
                case ForgeLeg.Unload:
                    if(b.Delivered!=0||ship.Cargo!=b.Reserved||ship.Cargo!=b.Mass||f.Stored+b.Mass>f.Capacity)
                        throw new InvalidOperationException("到港数量或预约单据不符。");
                    b.Reserved=ship.Cargo=0;b.Delivered=Seconds;b.Location=ForgeLocation.Warehouse;
                    AssignForgeModules(f,ship,b);
                    if(f.Phase==ForgePhase.Haul)f.Phase=ForgePhase.Storage;
                    ChangeForgeLeg(f,ship,ForgeLeg.Depart,f.Busy?3:1,$"轨道仓签收货批 {b.Id} 共 {b.Mass} 份，空船解锁。");
                    break;
                case ForgeLeg.Depart:
                    ship.LastBerth=ship.Berth;ship.Berth=-1;
                    ForgeReturn(f,ship,b);
                    break;
                case ForgeLeg.Return:
                    b.Returned=Seconds;
                    if(ship.Cargo>0)
                    {
                        b.Returns++;
                        b.Location=!f.Demand?ForgeLocation.Cancelled:f.Elevator?ForgeLocation.Platform:ForgeLocation.Bin;
                        b.Window=Seconds+2*DaySeconds;
                        ship.Cargo=0;
                        ForgeNote(f,$"原港收回货批 {b.Id}，重新申请窗口和目的仓。",b.Id,ship.Id);
                    }
                    ChangeForgeLeg(f,ship,ForgeLeg.Idle,0,"原港签退，原船可再派。");
                    ship.Batch=0;
                    break;
            }
        }
        if(!f.Powered)return;
        if(!f.Warehouse)HoldForgeShips(f);
        ReconsiderForgeQueue(f);
        foreach(var s in f.Fleet.Where(s=>s.Leg==ForgeLeg.Service&&s.Due==long.MaxValue&&!f.Maintenance))
            EndForgeService(f,s);
        if(!f.Warehouse&&f.Queue>0){ForgeWait(f,"目的仓停收，来船保留货物并在轨等候。");return;}
        for(int berth=0;berth<f.Berths;berth++)
        {
            if(f.Fleet.Any(s=>s.Berth==berth))continue;
            var ship=f.Fleet.Where(s=>s.Leg==ForgeLeg.Queue).OrderBy(s=>s.Queued).ThenBy(s=>s.Id).FirstOrDefault();
            if(ship==null)break;
            ship.Berth=berth;
            ChangeForgeLeg(f,ship,ForgeLeg.Approach,f.Busy?6:2,$"获准接近 {berth+1} 号泊位。");
        }
    }

    private void EndForgeService(ForgeProgram f,ForgeShip ship)
    {
        ship.Repairs++;
        ChangeForgeLeg(f,ship,ForgeLeg.Idle,0,"检修完毕，按积压申请重新派遣。");
    }
}
