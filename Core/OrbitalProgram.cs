namespace Cosmos.Core;

public sealed record WeatherEntry(long At,string Text)
{
    public int Id {get;init;}
    public int Previous {get;init;}
    public int Batch {get;init;}
    public PortAddress Port {get;init;}
    public int Issuer {get;init;}
}
public sealed record WeatherBid(int Town,int Score,int Wait,bool Available,string Reason);

// All times are absolute simulation seconds. The delivery truck, rocket and
// child objects share one consignment and never add to its original mass.
public sealed class WeatherMission
{
    private readonly World _world;
    internal WeatherMission(Manifest order,World world)
    {
        Order=order;_world=world;
        NextAction=order.Ordered+World.DaySeconds;
        IgnitionDue=order.Ordered+10*World.DaySeconds;
    }
    public Manifest Order {get;}
    public long NextAction {get;internal set;}
    public long NextFishing {get;internal set;}=long.MaxValue;
    public long Next=>Math.Min(NextAction,NextFishing);
    public string Status {get;internal set;}="仓内备货";
    public int Cost=>8;
    public int Boards {get;internal set;}
    public int Carry {get;internal set;}
    public int Tools {get;internal set;}
    public long Dispatched {get;internal set;}
    public long Loaded {get;internal set;}
    public long IgnitionDue {get;internal set;}
    public long Launch {get;internal set;}
    public long Split {get;internal set;}
    public long Orbit {get;internal set;}
    public int Missed {get;internal set;}
    public long CancelledAt {get;internal set;}
    public bool Cancelled=>CancelledAt>0;
    public long RecoveredAt {get;internal set;}
    public long LostAt {get;internal set;}
    public long ReturnedAt {get;internal set;}
    public bool Recovered=>RecoveredAt>0;
    public bool Lost=>LostAt>0;
    public long RetiredAt {get;internal set;}
    public bool Retired=>RetiredAt>0||Cancelled;
    public long ServiceEnd=>Orbit==0?0:Orbit+8*World.YearSeconds;
    public int Crew=>Launch==0&&!Cancelled?3:0;
    public int Reserved=>Dispatched==0&&!Cancelled?Cost:0;
    public int Returned=>Cancelled?Cost:(ReturnedAt==0?0:2)+(_world.WeatherDeliveredAt>0?2:0);
    public int Spent=>Launch==0?0:1;
    public int Installed=>Orbit==0||_world.WeatherCollectedAt>0?0:2;
    public int Inspection=>Recovered&&ReturnedAt==0?2:0;
    public int Wreckage=>(Split==0?0:1)+(Orbit==0?0:2)+(Lost?2:0);
    public int Transit=>Cancelled||Dispatched==0?0:Launch==0?Cost:Split==0?7:Orbit==0?6:
        _world.WeatherCollectedAt>0&&_world.WeatherDeliveredAt==0?2:0;

    public bool Powered=>Orbit>0&&!Retired&&!_world.WeatherOffline&&OrbitalMotion.Sunlit(_world.Seconds,Orbit);
    public int Samples {get;internal set;}
    public int Transmissions {get;internal set;}
    public long Observed {get;internal set;}
    public long Sent {get;internal set;}
    public long ArrivalDue {get;internal set;}
    public long Received {get;internal set;}
    public long Decoded {get;internal set;}
    public long Decision {get;internal set;}
    public long Expires {get;internal set;}
    public int SeaState {get;internal set;}
    public int KnownSea {get;internal set;}
    public long KnownAt {get;internal set;}
    public long FirstObserved {get;internal set;}
    public long FirstReceived {get;internal set;}
    public long FirstDecision {get;internal set;}
    public bool Sheltered {get;internal set;}
    public int HeldBoats {get;internal set;}
    public int SeasonBooked {get;internal set;}
    public long FishingSeason {get;internal set;}
    public int DamagedBoats {get;internal set;}
    public int RepairCost {get;internal set;}
    public int RepairSeasons {get;internal set;}
    public long LastFishing {get;internal set;}
    public int LastSailed {get;internal set;}
    public int LastRisk {get;internal set;}
}

public sealed partial class World
{
    public WeatherMission? WeatherSatellite {get;private set;}
    public string WeatherReason {get;private set;}="等待渔港建立工坊、观测台和通信技术";
    public long NextWeatherEvent=>Math.Min(_weatherReview,WeatherSatellite?.Next??long.MaxValue);
    public IReadOnlyList<WeatherEntry> WeatherHistory=>_weatherHistory.AsReadOnly();
    public IReadOnlyList<WeatherBid> WeatherBids=>_weatherBids.AsReadOnly();
    private readonly List<WeatherEntry> _weatherHistory=[];
    private readonly List<WeatherBid> _weatherBids=[];
    private readonly List<WeatherBooking> _weatherBookings=[];
    private int _weatherSequence,_weatherBatch;
    private long _weatherReview=long.MaxValue;
    private long NextOrbitalTime=>Math.Min(HasStation?NextStationEvent:long.MaxValue,Math.Min(NextWeatherEvent,NextSurveyEvent));
    private int WeatherCrew(int place)=>(WeatherSatellite is {} m&&m.Order.Source.Town==place?m.Crew+SurveyCrew:0)
        +(HasStation?StationStaff(place):0);
    private object OrbitalSnapshot(bool compactStation=false)
    {
        // Preserve the exact S1.0 JSON shape, including its property order.
        var weather=new
        {
            WeatherLink,WeatherSatellite,WeatherReason,Bids=_weatherBids,History=_weatherHistory,Bookings=_weatherBookings,
            Review=_weatherReview,Sequence=_weatherSequence,Batch=_weatherBatch
        };
        if(!HasSurvey)return weather;
        var survey=new{Weather=weather,Survey=SurveySnapshot()};
        return HasStation?new{Survey=survey,Station=compactStation?HavenStationDigest():StationSnapshot()}:survey;
    }

    private void WeatherNote(WeatherMission m,string status,string text)
    {
        m.Status=status;
        WeatherReason=text;
        int id=++_weatherSequence;
        _weatherHistory.Add(new(Seconds,text){Id=id,Previous=id-1,Batch=m.Order.Batch,Port=m.Order.Source,Issuer=m.Order.BuilderCiv});
        // Keep the origin and first pass when later seasons age out.
        if(_weatherHistory.Count>64)_weatherHistory.RemoveAt(16);
    }

    private void CloseOrbitalYear(YearReport report)
    {
        if(HasStation)CloseStationYear(report);
        _weatherBookings.RemoveAll(b=>b.Start<report.EndSeconds);
        if(WeatherSatellite is {Cancelled:false})return;
        // After StoreYear the old roster is closed. Allocate on the first
        // second of the new year, when FreeHands can see the new shifts.
        if(_places.Any(p=>p.Active&&p.PlanetId==2&&p.RegionId<2&&Development(p.CivId).Communication))
            _weatherReview=report.EndSeconds;
        else WeatherReason="等待渔港建立工坊、观测台和通信技术";
    }
    private void AdvanceOrbital()
    {
        if(HasSurvey&&NextSurveyEvent<=Seconds)AdvanceSurvey();
        if(HasStation&&NextStationEvent<=Seconds)AdvanceStation();
        if(_weatherReview<=Seconds)
        {
            _weatherReview=long.MaxValue;
            ReviewWeatherOrder(_reports[^1]);
        }
        if(WeatherSatellite is not {} m||m.Next>Seconds)return;
        if(m.NextFishing<=Seconds)ResolveWeatherFishing(m);
        if(m.NextAction<=Seconds)
        {
            if(m.Orbit==0)AdvanceWeatherLaunch(m);
            else if(m.Recovered&&m.ReturnedAt==0)InspectBooster(m);
            else AdvanceWeatherService(m);
        }
        if(m.Next<=Seconds)throw new InvalidOperationException("气象星事件未越过当前模拟秒。");
    }

    private void ReviewWeatherOrder(YearReport report)
    {
        _weatherBids.Clear();
        foreach(var p in _places.Where(p=>p.Active&&p.PlanetId==2&&p.RegionId<2))
        {
            var d=Development(p.CivId);
            if(!d.Communication)continue;
            var row=report.Rows.FirstOrDefault(r=>r.CivId==p.CivId&&r.RegionId==p.RegionId&&r.PlanetId==p.PlanetId);
            var store=Inventory(p.Id);
            int supplies=store?.Available??0;
            var station=Station(p.PlanetId);
            var shifts=_industry.GetValueOrDefault(DistrictKey(p.CivId,p.RegionId));
            string reason=!d.Workshop||!d.Observatory?"等待工坊与观测台":
                FrozenEra(p.CivId)?"保持本时代，暂停航天计划":
                row is not {Shortage:0,Population:>=100}||d.FedYears<2||p.Stock<Math.Max(2,p.Population/100)?
                    "缺粮或安全口粮不足，连续足粮两年再议":
                _equipped[p.CivId]>0?"拓荒队占用本年车辆，来年再议":
                station.Status is "Building" or "Paused" or "Ready" &&
                    (station.OwnerId==p.CivId||station.PartnerId==p.CivId)?"中继工程已占用装配工位，完工后再议":
                supplies<8?"本港还缺 "+(8-supplies)+" 份材料":
                shifts==null||shifts.Yards[4].Received==0||shifts.Yards[7].Received==0?"等货运枢纽和科研班组交货":
                FreeHands(p.Id)<3?"缺少司机和两名工程人员":
                !GroundStationReady(p)?"等待观测台恢复电力和通路":
                PassageClosed(p.CivId,p.RegionId,4)?"等待货运枢纽通车":
                CrisisAt(p.Id) is {Active:true}?"居民正在避灾，解除后再议":"";
            int urgency=40+Math.Min(40,p.Population/20);
            int preference=SchoolAt(p.Id)?.Focus is PathKind.Habitat or PathKind.Digital?20:10;
            int cost=800/Math.Max(8,supplies);
            int score=3*urgency+2*70+preference-2*cost-30;
            const int wait=55;
            if(reason.Length==0&&score<=wait)reason="保留材料，库存增加后再议";
            _weatherBids.Add(new(p.Id,score,wait,reason.Length==0,reason));
        }
        var winner=_weatherBids.Where(b=>b.Available).OrderByDescending(b=>b.Score).ThenBy(b=>b.Town).FirstOrDefault();
        if(winner==null)
        {
            WeatherReason=_weatherBids.FirstOrDefault()?.Reason??"暂无常住渔港";
            return;
        }
        var town=_places[winner.Town-1];
        var room=Inventory(town.Id)!;
        var m=WeatherSatellite=new(Manifest.First(AddressOf(town.Id),town.CivId,++_weatherBatch,Seconds),this);
        m.Carry=Math.Min(m.Cost,room.Carry);
        m.Boards=Math.Min(m.Cost-m.Carry,room.Boards);
        m.Tools=m.Cost-m.Carry-m.Boards;
        MoveWeatherLot(m,-1,"气象星专仓预留");
        WeatherNote(m,"仓内备货",$"{PortName(m.Order.Source)}渔港申请海况预警，预留 {m.Cost} 份材料、一辆货车和三名地勤。");
    }

    // Trade's free inventory excludes reserved goods. The original goods
    // remain in a segregated bin at the same address until the truck leaves.
    private void MoveWeatherLot(WeatherMission m,int sign,string purpose)
    {
        int town=m.Order.Source.Town;
        MoveGoods(town,Goods.Carry,sign*m.Carry,purpose);
        MoveGoods(town,Goods.Boards,sign*m.Boards,purpose);
        MoveGoods(town,Goods.Tools,sign*m.Tools,purpose);
        PublishCapital(m.Order.BuilderCiv);
    }
    private bool GroundStationReady(FrontierPlace p)=>p.Active&&
        !PassageClosed(p.CivId,p.RegionId,5)&&!PassageClosed(p.CivId,p.RegionId,7)&&
        LocalWorks(p) is {Power:>0} site&&site.Online(7);

    private void CancelWeather(WeatherMission m,string why)
    {
        MoveWeatherLot(m,1,"气象星撤单退还");
        m.CancelledAt=Seconds;m.NextAction=long.MaxValue;
        WeatherNote(m,"已撤单",why+"，原批材料全部退回，释放车辆与工位。");
    }
    private void AdvanceWeatherLaunch(WeatherMission m)
    {
        var p=ResolvePort(m.Order.Source)!;
        if(m.Launch==0)
        {
            bool closed=PassageClosed(p.CivId,p.RegionId,4);
            if(!p.Active||p.CivId!=m.Order.BuilderCiv||FrozenEra(p.CivId))
            { CancelWeather(m,"发射地停用或暂停发展");return; }
            if(m.Loaded==0)
            {
                if(closed){CancelWeather(m,"转运道路中断");return;}
                if(m.Dispatched==0)
                {
                    m.Dispatched=Seconds;m.NextAction=m.Order.Ordered+5*DaySeconds;
                    WeatherNote(m,"运往发射架",$"第 {m.Order.Batch} 班货车装运 {m.Cost} 份材料，已从专仓发出。");
                }
                else
                {
                    m.Loaded=Seconds;m.NextAction=m.IgnitionDue;
                    WeatherNote(m,"等待点火","货车卸货，气象星与两级运载器完成对接，等待发射窗口。");
                }
                return;
            }
            string delay=closed?"转运道路中断":!GroundStationReady(p)?"地面站停电或封路":
                CrisisAt(p.Id) is {Active:true}||IsAffected(p.PlanetId,p.RegionId,Influence.Storm)?"强风或避灾":"";
            if(delay.Length>0)
            {
                if(++m.Missed>=3){CancelWeather(m,delay+"，连续错过三次窗口");return;}
                m.IgnitionDue+=OrbitalMotion.Period;m.NextAction=m.IgnitionDue;
                WeatherNote(m,"重排窗口",delay+"，保留原批货物，顺延一个轨道周期。");
                return;
            }
            m.Launch=Seconds;m.NextAction=Seconds+3*DaySeconds;
            WeatherNote(m,"点火升空","点火消耗 1 份推进剂，载荷和两级运载器升空，释放地勤。");
        }
        else if(m.Split==0)
        {
            m.Split=Seconds;m.NextAction=Seconds+3*DaySeconds;
            WeatherNote(m,"级间分离","整流罩 1 份脱落，助推级 2 份返航，上面级携 2 份载荷继续爬升。");
        }
        else
        {
            m.Orbit=Seconds;
            if(PassageClosed(p.CivId,p.RegionId,4)||IsAffected(p.PlanetId,p.RegionId,Influence.Storm)||
               CrisisAt(p.Id) is {Active:true})
            {
                m.LostAt=Seconds;
                WeatherNote(m,"助推级失联","回收区受阻，助推级 2 份失联，未计入仓库。");
            }
            else
            {
                m.RecoveredAt=Seconds;
                WeatherNote(m,"回收待检","助推级落地，2 份回收件送厂待检。");
            }
            m.NextAction=m.Recovered?Seconds+2*DaySeconds:OrbitalMotion.NextPass(Seconds,m.Orbit);
            WeatherNote(m,"气象星入轨","上面级 2 份脱离，气象星 2 份独立入轨，开始展翼。");
            if(HasSurvey)BeginSurvey(m);
        }
    }
    private void InspectBooster(WeatherMission m)
    {
        var p=ResolvePort(m.Order.Source)!;
        m.ReturnedAt=Seconds;
        MoveGoods(p.Id,Goods.Carry,2,"助推级到厂验收入库");
        PublishCapital(p.CivId);
        m.NextAction=OrbitalMotion.NextPass(Seconds,m.Orbit);
        WeatherNote(m,"在轨待测","助推级到厂检验合格，2 份旧料入库。气象星等待过境。");
    }
}
