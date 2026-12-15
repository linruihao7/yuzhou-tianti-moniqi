namespace Cosmos.Core;

public sealed partial class World
{
    private readonly List<StationEntry> _stationHistory=[];
    private readonly List<StationBid> _stationBids=[];
    private long _stationReview=long.MaxValue,_stationService=long.MaxValue,_stationLetter=long.MaxValue;
    private int _stationTick,_stationSequence,_stationOutputs,_stationTripId,_stationOrderId;
    public OrbitalStation? Outpost {get;private set;}
    public IReadOnlyList<StationEntry> StationHistory=>_stationHistory.AsReadOnly();
    public IReadOnlyList<StationBid> StationBids=>_stationBids.AsReadOnly();
    public string StationReason {get;private set;}="等待巡天回收与共同建站提案";
    public long NextStationEvent {get;private set;}=long.MaxValue;
    // A relay retains its entire original construction and annual maintenance ledger.
    // Its identity does not change when power or management changes.
    public IReadOnlyList<StationRelay> LegacyRelays=>!HasStation?[]:Stations.Where(r=>r.Visible).Select(r=>
    {
        var town=_places.FirstOrDefault(p=>p.PlanetId==r.PlanetId&&p.RegionId==r.RegionId&&p.Founded<=r.ProposedYear&&(p.Ended==0||p.Ended>=r.ProposedYear));
        return new StationRelay(new(new(SystemNumber,r.PlanetId,r.RegionId,town?.Id??0),r.PlanetId,OrbitalPart.Relay),r);
    }).ToArray();

    private object StationSnapshot()=>new
    {
        Outpost,LegacyRelays,StationReason,NextStationEvent,History=_stationHistory,Bids=_stationBids,
        Review=_stationReview,Service=_stationService,Letter=_stationLetter,Tick=_stationTick,Sequence=_stationSequence,
        Outputs=_stationOutputs,TripId=_stationTripId,OrderId=_stationOrderId
    };

    public static World StationStory()
    {
        var world=new World(20261212,CivSettings.Partnership.Extend(12));
        for(int i=0;i<750&&world.Outpost==null&&!world.Geological;i++)world.FinishYear();
        if(world.Outpost==null)throw new InvalidOperationException(world.StationReason);
        world.Paused=true;
        return world;
    }

    private void StationNote(string text,StationPart part=StationPart.Core,int trip=0)
    {
        int seq=++_stationSequence;
        _stationHistory.Add(new(seq,seq-1,Seconds,part,trip,text));
        StationReason=text;
    }
    private bool StationAssigned(int person)=>HavenAssigned(person)||IceAssigned(person)||Outpost is {} s&&s.Roster.Any(p=>p.PersonId==person&&p.Returned==0);
    private int StationStaff(int town)=>Outpost is not {} s?0:
        s.Roster.Count(p=>p.Home==town&&p.Returned==0)+s.Flights.Count(t=>t.Source.Town==town&&t.Phase==StationPhase.Loading)+IceStaff(town);
    private void CloseStationYear(YearReport report)
    {
        if(Outpost==null&&WeatherDeliveredAt>0&&ChartedRegions>0)
            _stationReview=report.EndSeconds;
        ScheduleStation();
    }
    private void ScheduleStation()
    {
        long due=Math.Min(_stationLetter,Math.Min(_stationReview,_stationService));
        if(Outpost is {} s)
        {
            foreach(var t in s.Flights)if(t.Active)due=Math.Min(due,t.Due);
            foreach(var m in s.Modules)due=Math.Min(due,m.Due);
        }
        NextStationEvent=due;
    }

    private void AdvanceStation()
    {
        if(_stationReview<=Seconds)
        {
            _stationReview=long.MaxValue;
            if(Outpost==null)ReviewStation();
            else RestockStation(Outpost);
        }
        if(Outpost is {} s)
        {
            // Release occupied collars before admitting arriving or waiting vessels.
            // Unlocking, receipt and acceptance tests are three distinct boundaries.
            foreach(var t in s.Flights.Where(t=>t.Active&&t.Due<=Seconds).OrderBy(t=>t.Id).ToArray())
                AdvanceStationTrip(s,t);
            AdvanceAssembly(s);
            AdmitStationShips(s);
            if(_stationLetter<=Seconds)AdvanceStationReport(s);
            if(_stationService<=Seconds)OperateStation(s);
        }
        ScheduleStation();
        if(NextStationEvent<=Seconds)throw new InvalidOperationException("合港站事件未越过当前模拟秒。");
    }

    private string StationObstacle(FrontierPlace p,int material,int food)
    {
        var d=Development(p.CivId);
        return !p.Active||p.Population<100?"常住人口不足":
            !d.Workshop||!d.Communication||!d.Observatory?"等待工坊、通信与观测技术":
            FrozenEra(p.CivId)?"本地暂停发展":
            d.FedYears<2||p.Stock-_received[p.CivId,p.RegionId]<food+Math.Max(1,p.Population/200)?"优先保留本地口粮":
            !GroundStationReady(p)||AvailablePower(p.Id)<1?"地面站停电":
            PassageClosed(p.CivId,p.RegionId,4)||CrisisAt(p.Id) is {Active:true}?"地面转运中断":
            FreeHands(p.Id)<4?"工厂缺少地勤":
            Inventory(p.Id) is not {} bin||bin.Office!=p.CivId||bin.Available<material?"等候工坊交付":"";
    }

    private void ReviewStation()
    {
        _stationBids.Clear();
        foreach(var p in _places.Where(p=>p.Active&&p.PlanetId==2&&(Primordial||p.RegionId<2)))
        {
            bool primary=p.RegionId==0;
            int units=primary&&!Primordial?9:20;
            string reason=StationObstacle(p,units,primary||Primordial?3:0);
            int stock=Inventory(p.Id)?.Available??0;
            int preference=SchoolAt(p.Id)?.Focus is PathKind.Machine or PathKind.Digital?24:10;
            int score=3*60+2*Math.Min(75,5*ChartedRegions)+preference+20-2*(units*100/Math.Max(units,stock))-30-15;
            const int wait=60;
            if(reason.Length==0&&score<=wait)reason="维持现状，保留应急材料";
            _stationBids.Add(new(Seconds,p.Id,score,wait,false,reason));
        }
        var candidates=_stationBids.Where(b=>b.Reason.Length==0).OrderByDescending(b=>b.Score).ThenBy(b=>b.Town)
            .Select(b=>_places[b.Town-1]).ToList();
        // In a tribal world any surveyed settlement can be an independent supplier.
        // The bilateral bay scenario commissions its two founding regions.
        bool Partner(FrontierPlace p,FrontierPlace other)=>p.CivId!=other.CivId&&
            (Primordial||other.RegionId==1)&&Mutual(p.CivId,other.CivId).Contacted;
        var owner=candidates.FirstOrDefault(p=>(Primordial||p.RegionId==0)&&candidates.Any(other=>Partner(p,other)));
        var ally=owner==null?null:candidates.FirstOrDefault(p=>Partner(owner,p));
        if(owner==null||ally==null)
        {
            StationReason=(_stationBids.FirstOrDefault(b=>b.Reason.Length>0)?.Reason??"等待两个已接触的独立出资城镇")+"，下个年界复议";
            return;
        }
        for(int i=0;i<_stationBids.Count;i++)
            if(_stationBids[i].Town==owner.Id||_stationBids[i].Town==ally.Id)
                _stationBids[i]=_stationBids[i] with{Approved=true};
        var s=Outpost=new(new(AddressOf(owner.Id),1,OrbitalPart.Station),AddressOf(ally.Id),owner.CivId,ally.CivId,Seconds)
        {
            Style=SchoolAt(owner.Id)?.Focus switch
            {
                PathKind.Mind=>1,PathKind.Machine=>4,PathKind.Living=>2,PathKind.Digital=>5,PathKind.Habitat=>3,
                _=>(int)(unchecked((uint)(Seed+17+owner.CivId*13))%6)
            }
        };
        OrderSections(s,s.Source,2,StationPart.Core,StationPart.Habitat);
        OrderSections(s,s.Partner,17,StationPart.Laboratory,StationPart.Telescope);
        OrderSections(s,s.Partner,35,StationPart.Antenna,StationPart.Dock,StationPart.Greenhouse);
        SendStationCrew(s,19);
        StationNote($"{TownLabel(owner)}与{TownLabel(ally)}批准合建，核心舱及两批扩建件分船装运。");
    }

    public WorldEvent SetStationSupply(StationSupply supply)
    {
        RequireRootTimeline();
        if(!Enum.IsDefined(supply))throw new ArgumentOutOfRangeException(nameof(supply));
        if(!HasStation||Outpost is not {} s||s.Supply==supply)throw new InvalidOperationException("没有可更改的站务补给计划。");
        string text=supply switch
        {
            StationSupply.Normal=>"恢复供货，开放加急转运窗口",StationSupply.Delayed=>"港口限流，每个批次只能按时放行两船",
            _=>"停止供货，已发射航次继续，保留撤离通道"
        };
        Record(2,"StationSupply",text,(int)s.Supply,(int)supply,_nextCommand++);
        s.Supply=supply;
        if(supply==StationSupply.Stopped)
        {
            _stationReview=long.MaxValue;
            foreach(var t in s.Flights.Where(t=>t.Phase<=StationPhase.Loading&&t.Kind!=StationCargo.Evacuation))
                CancelStationTrip(s,t);
            if(!s.Flights.Any(t=>t.Active)&&s.OnDuty==0)AbandonStation(s);
        }
        else
        {
            if(supply==StationSupply.Normal)
                foreach(var t in s.Flights.Where(t=>t.Missed>0&&t.Phase==StationPhase.Reserved))
                    t.Due=t.Window=Seconds+1;
            _stationReview=Seconds+1;
        }
        StationNote(text);
        ScheduleStation();
        return _events[^1];
    }

    public WorldEvent SetStationModule(StationPart part,bool connected)
    {
        RequireRootTimeline();
        if(!Enum.IsDefined(part))throw new ArgumentOutOfRangeException(nameof(part));
        if(!HasStation||Outpost is not {} s||part==StationPart.Core||part==StationPart.Habitat&&(s.OnDuty+s.InTransit>0||
            s.Flights.Any(t=>t.Active&&t.Kind==StationCargo.Crew))||s.Part(part).OnlineAt==0||s.Part(part).Disconnected!=connected)
            throw new InvalidOperationException("该舱不能切换接线。");
        var m=s.Part(part);
        string text=m.Name+(connected?"接回供电与压力管路":"隔离供电与压力管路");
        Record(2,"StationModule",text,connected?0:1,connected?1:0,_nextCommand++,(int)part);
        m.Disconnected=!connected;
        RefreshStation(s);
        ScheduleStation();
        StationNote(text,part);
        return _events[^1];
    }
}
