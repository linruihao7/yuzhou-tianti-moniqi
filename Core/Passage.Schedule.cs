namespace Cosmos.Core;

public sealed partial class World
{
    // The launch interval follows orbital phase. This is a circular-orbit
    // transfer estimate in game units, not spacecraft dynamics.
    private long TransferDays(int from,int to)=>Math.Max(50,(long)Math.Round(365*.5*
        Math.Pow((Bodies[from].Radius+Bodies[to].Radius)/2,1.5)));
    public long NextWindow(int from,int to,long earliest)
    {
        CheckPlanet(from);CheckPlanet(to);
        ArgumentOutOfRangeException.ThrowIfNegative(earliest);
        var a=Bodies[from];var b=Bodies[to];
        double speed=Math.Tau*(1/a.PeriodDays-1/b.PeriodDays);
        if(from==to || Math.Abs(speed)<.000001)
            return earliest+(30*DaySeconds-earliest%(30*DaySeconds))%(30*DaySeconds);
        double target=Math.PI-Math.Tau*TransferDays(from,to)/b.PeriodDays;
        double distance=(b.AngleAt(earliest)-a.AngleAt(earliest)-target)*Math.Sign(speed);
        double remaining=(distance%Math.Tau+Math.Tau)%Math.Tau;
        if(remaining>Math.Tau-1e-9)remaining=0;
        return earliest+(long)Math.Round(remaining/Math.Abs(speed)*DaySeconds);
    }
    private long LaunchDate(Flight ship,long after)=>ship.Kind==FlightKind.Passage
        ?NextWindow(ship.From.Planet,ship.From.Planet,after):NextWindow(ship.From.Planet,ship.To.Planet,after);
    private void RecheckLaunchWindows(int planet=0)
    {
        // A stellar crossing uses a fixed port timetable. Its distant planet
        // may have the same local number as one edited in the home system.
        foreach(var f in _fleet)
        {
            if(!f.Active || f.Kind==FlightKind.Passage)continue;
            if(planet!=0 && f.From.Planet!=planet && f.To.Planet!=planet)continue;
            if(f.Departed>0)
            {
                // A legacy flight still near its launch site at the fork has
                // no duration recorded yet. Keep the geometry at the fork.
                if(planet==0 && f.CoastAt==0 && f.CruiseSeconds==0)f.CruiseSeconds=CruiseDuration(f);
                continue;
            }
            if(f.Stage!=FlightStage.Window)continue; // unfinished pads schedule at completion
            if(planet==0 && LaunchDate(f,f.Since+DaySeconds)==f.Due)continue;
            RescheduleLaunch(f);
        }
    }
    private void RescheduleLaunch(Flight f)
    {
        // Keep the original order, ground staff and construction cost.
        // Food, passengers and cargo only move when Depart succeeds.
        Transition(f,FlightStage.Window,LaunchDate(f,Seconds+DaySeconds),
            "轨道已变化，按新的天体位置重排发射窗口，旅客和货物仍在母港");
    }
    private long NextFlightTime
    {
        get
        {
            long at=Math.Min(_seekPassage,_nextBroadcast);
            foreach(var f in _fleet)
                if(f.Active)at=Math.Min(at,Math.Min(f.Due,f.NextMeal));
            return at;
        }
    }
    public long NextFlightEvent=>NextFlightTime;
    private void LogFlight(Flight f,string message,bool remote=false)
    {
        _logbook.Add(new(_logbook.Count+1,f.Id,Seconds,f.Stage,remote?f.To:f.From,
            f.OnBoard,f.Food,f.Parts,message));
    }
    private void Transition(Flight f,FlightStage stage,long due,string text,bool remote=false)
    {
        if(due<=Seconds && stage is not (FlightStage.Cancelled or FlightStage.Received))
            throw new InvalidOperationException("下一段航程未向前推进。");
        f.Stage=stage;f.Since=Seconds;f.Due=due;f.Why=text;
        if(!f.Active){f.End=Seconds;f.NextMeal=long.MaxValue;}
        LogFlight(f,text,remote);
    }
    private void AdvanceFlights()
    {
        if(_nextBroadcast<=Seconds)ProcessStarMail();
        foreach(var f in _fleet.ToArray())
        {
            if(!f.Active)continue;
            if(f.NextMeal<=Seconds)
            {
                int meal=Math.Min(f.Food,(f.Passengers+39)/40);
                f.SpentFood+=meal;
                f.NextMeal=Seconds+90*DaySeconds;
                if(meal>0)LogFlight(f,$"船上供餐 {meal} 份，尚有 {f.Food} 份");
            }
            if(f.Due<=Seconds)MoveFlight(f);
        }
        if(_seekPassage<=Seconds)ReviewPassage();
    }
    private void ReviewPassage()
    {
        _seekPassage=long.MaxValue;
        if(Geological || SystemNumber>0 || IsDistant)return;
        if(_township is {} colony)
        {
            if(ResolvePort(colony.Port) is not {Active:true} local)return;
            _seekPassage=Seconds+60*DaySeconds;
            long silence=Seconds-colony.LastDelivery;
            if(!colony.Independent && silence>=3*YearSeconds &&
                (!_freightOpen || !_listening || !CanTransmit(Mission(colony.FirstShip)!.Leader) || silence>=5*YearSeconds))
            {
                _township=colony with{Independent=true,LocalRule=Seconds};
                if(_nations.TryGetValue(local.CivId,out var register))
                    _nations[local.CivId]=register with{Sovereign=-1};
                CouncilNote(Seconds,"LocalRule",colony.Charter,local.CivId,local.Id,local.Population,local.Stock,Capital(local.CivId),
                    "补给久未抵达，殖民地启用本地议会，独立调配物资");
            }
            if(!_freightOpen || !_listening || _fleet.Any(f=>f.Active) || _pad==null)return;
            // The origin dispatches on a timetable. It cannot query a future
            // harvest, warehouse balance or road closure at the far end.
            if(ResolvePort(_pad.Base) is {Active:true} p && CanTransmit(p.CivId) &&
               Seconds>=colony.Founded+120*DaySeconds && Seconds>=colony.LastDelivery+120*DaySeconds)
                OrderFlight(FlightKind.Supply,_pad.Base,colony.Port);
            return;
        }
        if(_fleet.Count>0)return;
        _seekPassage=Seconds+90*DaySeconds;
        var relay=Station(2);
        if(!relay.Active || relay.OwnerId<0 || !CanTransmit(relay.OwnerId))return;
        // A century-old observatory need not remain the industrial centre.
        // An alternative port must actually own the stock and staff itself.
        bool EligiblePort(FrontierPlace? port)=>port is {Active:true,Population:>=540,Stock:>=120} &&
            Inventory(port.Id) is {Available:>=46} && FreeHands(port.Id)>=12 &&
            (!HasPaths || TownAge(port.CivId,port.RegionId)>=6 && !PassageClosed(port.CivId,port.RegionId,8)
             && !FrozenEra(port.CivId));
        var home=Place(relay.OwnerId,relay.RegionId);
        if(HasPaths && !EligiblePort(home))
            home=_places.Where(p=>p.CivId==relay.OwnerId && p.PlanetId==2 && EligiblePort(p))
                .OrderByDescending(p=>p.Stock).ThenBy(p=>p.Id).FirstOrDefault();
        if(home==null || !EligiblePort(home))return;
        int target=Enumerable.Range(0,12).Where(i=>!Settlements.Any(s=>s.PlanetId==3 && s.RegionId==i) &&
            Climate(3,i).Temperature>=-3 && Climate(3,i).Temperature<=26 && Regions(3)[i].Water>=.41)
            .OrderByDescending(i=>Climate(3,i).Harvest).ThenBy(i=>i).FirstOrDefault(-1);
        if(target<0)return;
        _seekPassage=long.MaxValue;
        OrderFlight(FlightKind.Founding,AddressOf(home.Id),new(0,3,target,0));
    }
    private void OrderFlight(FlightKind kind,PortAddress from,PortAddress to,int permit=0)
    {
        var town=ResolvePort(from)??throw new InvalidOperationException("发射地不存在。");
        var f=new Flight{Id=_fleet.Count+1,Kind=kind,From=from,To=to,Leader=town.CivId,Permission=permit,Ordered=Seconds};
        _fleet.Add(f);
        PreparePad(f);
    }
    private void PreparePad(Flight f)
    {
        var from=ResolvePort(f.From);
        if(from is not {Active:true} || from.CivId!=f.Leader)
        {CancelOrder(f,"原发射地停用，没有扣除旅客或货物");return;}
        if(_pad==null)
        {
            if(FreeHands(from.Id)<6 || Inventory(from.Id) is not {Available:>=8} || !CanTransmit(f.Leader))
            {
                Transition(f,FlightStage.Building,Seconds+30*DaySeconds,"等候六位工程人员、八份材料和在轨中继站");
                return;
            }
            TakeSupplies(f.Leader,from.Id,8,"发射场施工",Seconds);PublishCapital(f.Leader);
            f.PortParts=8;f.GroundCrew=6;
            FreezeWork();
            _pad=new(f.From,Seconds,Seconds+32*DaySeconds,6,8);
            InvalidateIndustry();
            Transition(f,FlightStage.Building,_pad.Ready,"任务已立项，六位工程人员用八份材料建造发射场");
            return;
        }
        if(!_pad.Available(Seconds))
        {
            Transition(f,FlightStage.Building,_pad.Ready,"共用正在建设的发射场");
            return;
        }
        f.GroundCrew=0;
        if(FreeHands(from.Id)>=4)f.GroundCrew=4;
        Transition(f,FlightStage.Window,LaunchDate(f,Seconds+DaySeconds),"发射场就绪，等候天体位置和装运班组");
    }
    private void CancelOrder(Flight f,string why)
    {
        if(f.Departed!=0)throw new InvalidOperationException("已经起飞的船不能撤单。");
        f.GroundCrew=0;
        Transition(f,FlightStage.Cancelled,0,why);
    }
    private long CruiseDuration(Flight f)=>f.Kind==FlightKind.Passage?
        5*SignalTime(0,f.To.System):TransferDays(f.From.Planet,f.To.Planet)*DaySeconds;
    private void Depart(Flight f)
    {
        // Recompute from the original scheduling instant. Starting at the
        // rounded departure second could skip the window by half a second.
        if(HasCorrections && LaunchDate(f,f.Since+DaySeconds)!=Seconds)
        {
            RescheduleLaunch(f);
            return;
        }
        var home=ResolvePort(f.From);
        if(home is not {Active:true} || home.CivId!=f.Leader)
        {CancelOrder(f,"原聚落已撤离，发射取消");return;}
        int residents=f.Kind switch{FlightKind.Founding=>160,FlightKind.Passage=>32,_=>0};
        int parts=f.Kind switch{FlightKind.Founding=>25,FlightKind.Passage=>16,_=>10};
        int food=f.Kind switch{FlightKind.Founding=>39,FlightKind.Passage=>(int)(CruiseDuration(f)/(90*DaySeconds))+15,_=>19};
        int available=home.Stock-_received[home.CivId,home.RegionId]-Held(home.Id,Goods.Grain);
        bool another=_fleet.Any(t=>t.Id!=f.Id && t.Departed>0 && Seconds-t.Departed<3*DaySeconds);
        string reason=another?"发射场有船正在升空":
            f.Kind==FlightKind.Supply && !_freightOpen?"补给暂停":
            f.Kind!=FlightKind.Founding && !_listening?"失去联络":
            !CanTransmit(f.Leader)?"中继站离线":
            PassageClosed(home.CivId,home.RegionId,4)?"转运场道路不通":
            PassageClosed(home.CivId,home.RegionId,8)?"星际港道路不通":
            Industry(home.CivId,home.RegionId,8) is not {Enabled:true} port ||
                port.Workers.Count(p=>!p.Sick)<3?"港口班组或电力暂不可用":
            CrisisAt(home.Id) is {Active:true}?"居民正在避灾":
            FreeHands(home.Id)+f.GroundCrew<4+(residents+2)/3 || home.Population<residents*2?"人手不足":
            available<food+Math.Min(24,home.Population/20)?"先留足本地口粮":
            Inventory(home.Id)!.Available<parts?"装运材料不足":"";
        f.GroundCrew=0;
        if(reason.Length!=0)
        {
            f.Missed++;
            Transition(f,FlightStage.Window,LaunchDate(f,Seconds+DaySeconds),reason+"，等待下一窗口");
            return;
        }
        FreezeWork();
        MoveGoods(home.Id,Goods.Grain,-food,$"{f.CallSign}装粮");
        TakeSupplies(f.Leader,home.Id,parts,$"{f.CallSign}装船",Seconds);
        f.LoadedFood=food;f.LoadedParts=parts;f.Passengers=residents;
        if(residents>0)ChangeResidents(home.Id,-residents);
        PublishCapital(f.Leader);
        f.UsedParts=4;f.Departed=Seconds;
        if(HasCorrections)f.CruiseSeconds=CruiseDuration(f);
        if(residents>0)f.NextMeal=Seconds+90*DaySeconds;
        Transition(f,FlightStage.Ascent,Seconds+25*60,$"升空。载员 {residents} 人，口粮 {food} 份，发射耗材 4 份");
    }
    private void ChangeResidents(int place,int difference)
    {
        if(difference==0)return;
        var p=_places[place-1];
        if(!p.Active || p.Population+difference<=0)throw new InvalidOperationException("航行人口无有效来源或落点。");
        FreezeWork();
        var local=Settlements.ToArray();
        int i=Array.FindIndex(local,s=>s.CivId==p.CivId && s.RegionId==p.RegionId && s.PlanetId==p.PlanetId);
        if(i<0 || local[i].Population!=p.Population)throw new InvalidOperationException("居民登记与航站记载不一致。");
        local[i]=local[i] with{Population=checked(p.Population+difference)};
        Settlements=Array.AsReadOnly(local);
        var offices=Civilizations.ToArray();
        var office=offices[p.CivId];
        offices[p.CivId]=office with{Population=checked(office.Population+difference),Migrated=office.Migrated+Math.Max(0,-difference)};
        Civilizations=Array.AsReadOnly(offices);
        _places[place-1]=p with {Population=local[i].Population};
        InvalidateIndustry();
    }
}
