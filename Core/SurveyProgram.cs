namespace Cosmos.Core;

public sealed partial class World
{
    private sealed record SurveyJob(Manifest Order,OrbitalPart Kind,int Target,int Carry,int Boards,int Tools,long Due,bool Loaded=false)
    {
        public int Cost=>Carry+Boards+Tools;
    }
    private readonly List<SurveyCraft> _surveyFleet=[];
    private readonly List<SurveyEntry> _surveyHistory=[];
    private readonly List<SurveyBid> _surveyBids=[];
    private readonly List<SurveyChart> _surveyCharts=[];
    private readonly List<SurveyLetter> _surveyMail=[];
    private IReadOnlyList<SurveyCraft>? _surveyView;
    private SurveyJob? _surveyJob;
    private OrbitalPart _surveyPlan=OrbitalPart.Radio;
    private long _surveyReview=long.MaxValue,_surveyTransit=long.MaxValue,_surveyScan=long.MaxValue,
        _surveyRelay=long.MaxValue,_stormDue=long.MaxValue,_repairDue=long.MaxValue,_salvageDue=long.MaxValue;
    private int _surveySequence;
    private int SurveyCrew=>_surveyJob==null?0:2;
    public IReadOnlyList<SurveyCraft> SurveyFleet=>_surveyView??=_surveyFleet.AsReadOnly();
    public IReadOnlyList<SurveyEntry> SurveyHistory=>_surveyHistory.AsReadOnly();
    public IReadOnlyList<SurveyBid> SurveyBids=>_surveyBids.AsReadOnly();
    public IReadOnlyList<SurveyChart> SurveyCharts=>_surveyCharts.AsReadOnly();
    public IReadOnlyList<SurveyLetter> SurveyMail=>_surveyMail.AsReadOnly();
    public SurveyCraft? Survey(OrbitalPart kind)
    {
        foreach(var item in _surveyFleet)if(item.Kind==kind)return item;
        return null;
    }
    public long NextSurveyEvent {get;private set;}=long.MaxValue;
    public string SurveyReason {get;private set;}="等待气象星完成首次观测";
    public int ChartedRegions=>_surveyCharts.Count;
    public int SurveySent {get;private set;}
    public int SurveyReceived {get;private set;}
    public int SurveyCost {get;private set;}
    public int SurveyReserved=>_surveyJob is {Loaded:false} job?job.Cost:0;
    public int SurveyLoaded=>_surveyJob is {Loaded:true} job?job.Cost:0;
    public int SurveySpent {get;private set;}
    public int Salvaged {get;private set;}
    public long StormAt {get;private set;}
    public long StormEnd {get;private set;}
    public bool SolarStorm=>StormAt>0&&Seconds>=StormAt&&Seconds<StormEnd;
    public bool WeatherOffline {get;private set;}
    public long WeatherCollectedAt {get;private set;}
    public long WeatherDeliveredAt {get;private set;}
    private object SurveySnapshot()=>new
    {
        Fleet=_surveyFleet,History=_surveyHistory,Bids=_surveyBids,Charts=_surveyCharts,Mail=_surveyMail,
        Job=_surveyJob,Plan=_surveyPlan,Review=_surveyReview,Transit=_surveyTransit,Scan=_surveyScan,
        Relay=_surveyRelay,Storm=_stormDue,Repair=_repairDue,Salvage=_salvageDue,Sequence=_surveySequence,
        NextSurveyEvent,SurveyReason,SurveySent,SurveyReceived,SurveyCost,SurveySpent,Salvaged,StormAt,StormEnd,
        WeatherOffline,WeatherCollectedAt,WeatherDeliveredAt
    };

    private void SurveyNote(OrbitalId id,string text,int sortie=1)
    {
        int next=++_surveySequence;
        _surveyHistory.Add(new(Seconds,id,text,next,next-1,sortie));
        SurveyReason=text;
    }
    private void BeginSurvey(WeatherMission weather)
    {
        // Protect the original first report, harbour decision and first
        // fleet return. Begin the next round of bids after that season.
        _surveyReview=weather.Orbit+110*DaySeconds;
        _stormDue=StormAt=weather.Orbit+210*DaySeconds;
        StormEnd=StormAt+20*DaySeconds;
        ScheduleSurvey();
    }
    private void ScheduleSurvey()
    {
        long next=Math.Min(Math.Min(_surveyReview,_surveyTransit),Math.Min(_surveyScan,_surveyRelay));
        next=Math.Min(next,Math.Min(Math.Min(_stormDue,_repairDue),_salvageDue));
        if(_surveyJob is {} job)next=Math.Min(next,job.Due);
        if(WeatherSatellite is {Retired:false} weather&&weather.ServiceEnd>Seconds)
            next=Math.Min(next,weather.ServiceEnd);
        foreach(var ship in _surveyFleet)
            if(ship.RetiredAt==0)next=Math.Min(next,ship.ServiceEnd);
        if(next<=Seconds)throw new InvalidOperationException("巡天任务未越过当前模拟秒。");
        NextSurveyEvent=next;
    }
    private void AdvanceSurvey()
    {
        // Commit outages and retirement before delivery. A received chart
        // may qualify a new mission in the same second, never retroactively.
        if(_stormDue<=Seconds)ApplySolarStorm();
        foreach(var craft in _surveyFleet)
            if(craft.RetiredAt==0&&craft.ServiceEnd<=Seconds)RetireSurvey(craft);
        if(_repairDue<=Seconds)RepairSurvey();
        if(_salvageDue<=Seconds)AdvanceSalvage();
        if(_surveyTransit<=Seconds)AdvanceScout();
        if(_surveyRelay<=Seconds)AdvanceSurveyMail();
        if(_surveyScan<=Seconds)ScanSurvey();
        if(_surveyReview<=Seconds)ReviewSurvey();
        if(_surveyJob is {} job&&job.Due<=Seconds)AdvanceSurveyJob(job);
        ScheduleSurvey();
    }

    private FrontierPlace? SurveyPort()
    {
        var order=WeatherSatellite!.Order;
        return ResolvePort(order.Source) is {Active:true} port&&port.CivId==order.BuilderCiv?port:null;
    }
    private string SurveyObstacle(FrontierPlace p,int price,int workers)
    {
        int id=p.CivId;
        var tech=Development(id);
        return !tech.Communication||!tech.Workshop||!tech.Observatory?"等待重建工坊、通信和观测台":
            FrozenEra(id)?"本地暂停发展":
            tech.FedYears<2||p.Stock<Math.Max(2,p.Population/100)||p.Population<100?"优先保障居民安全口粮":
            CrisisAt(p.Id) is {Active:true}||IsAffected(p.PlanetId,p.RegionId,Influence.Storm)?"强风或避灾":
            PassageClosed(id,p.RegionId,4)?"转运道路中断":
            !GroundStationReady(p)||AvailablePower(p.Id)<1?"地面站缺电或通路中断":
            FreeHands(p.Id)<workers?"等待地勤人员":
            Inventory(p.Id) is not {} room||room.Office!=id||room.Available<price?"等待本港材料交付":
            SolarStorm?"等待恒星活动结束":"";
    }
    private int SurveyDestination(int home)
    {
        // Choose the closest reachable planet at the planned flyby.
        var start=Position(home);
        long flyby=Seconds+190*DaySeconds;
        double Distance(int index)
        {
            var body=Bodies[index];double phase=body.AngleAt(flyby);
            return Math.Pow(body.Radius*Math.Cos(phase)-start.X,2)+Math.Pow(body.Radius*Math.Sin(phase)-start.Y,2);
        }
        return Distance(1)<=Distance(3)?1:3;
    }
    private void ReviewSurvey()
    {
        var weather=WeatherSatellite!;
        _surveyReview=long.MaxValue;
        if(Seconds>=weather.ServiceEnd||SurveyPort() is not {} p)
        {
            SurveyReason="原发射港停用或首期观测已结束，停止新增订单。";
            return;
        }
        var kind=_surveyPlan;
        if(kind!=OrbitalPart.Radio&&Survey(OrbitalPart.Radio) is {RetiredAt:>0})
        {
            SurveyReason="通信星已退役，停止本轮新任务。";
            return;
        }
        int price=kind==OrbitalPart.Scout?6:4;
        int stock=Inventory(p.Id)?.Available??0;
        string reason=SurveyObstacle(p,price,2);
        if(reason.Length==0&&kind!=OrbitalPart.Radio&&Survey(OrbitalPart.Radio) is not {Active:true})
            reason="等待通信星恢复服务";
        if(reason.Length==0&&kind==OrbitalPart.Scout&&ChartedRegions==0)reason="等待首张母星测绘图解译";
        int need=kind switch{OrbitalPart.Radio=>75,OrbitalPart.Mapper=>65,_=>50};
        int preference=SchoolAt(p.Id)?.Focus is PathKind.Digital or PathKind.Machine?20:10;
        int score=3*need+2*60+preference-2*(100*price/Math.Max(stock,price))-2*15-35;
        const int wait=65;
        if(reason.Length==0&&score<=wait)reason="保留应急材料";
        _surveyBids.Add(new(Seconds,kind,score,wait,reason.Length==0,reason));
        if(reason.Length!=0)
        {
            SurveyReason=SurveyCraft.Label(kind)+"暂缓，"+reason+"，下个轨道窗口复议。";
            _surveyReview=Seconds+OrbitalMotion.Period;
            return;
        }
        var bin=Inventory(p.Id)!;
        int carry=Math.Min(price,bin.Carry);
        int boards=Math.Min(price-carry,bin.Boards);
        int target=kind==OrbitalPart.Scout?SurveyDestination(p.PlanetId):p.PlanetId;
        var order=Manifest.First(weather.Order.Source,p.CivId,++_weatherBatch,Seconds);
        _surveyJob=new(order,kind,target,carry,boards,price-carry-boards,Seconds+5*DaySeconds);
        MoveSurveyLot(_surveyJob,-1);
        SurveyNote(order.Part(kind),$"{SurveyCraft.Label(kind)}获批，专仓预留 {price} 份材料和两名地勤。");
    }
    private void MoveSurveyLot(SurveyJob job,int sign)
    {
        int town=job.Order.Source.Town;
        string reason="巡天"+SurveyCraft.Label(job.Kind)+(sign<0?"专仓预留":"撤单退还");
        MoveGoods(town,Goods.Carry,sign*job.Carry,reason,lot:job.Order.Batch);
        MoveGoods(town,Goods.Boards,sign*job.Boards,reason,lot:job.Order.Batch);
        MoveGoods(town,Goods.Tools,sign*job.Tools,reason,lot:job.Order.Batch);
        SurveyCost-=sign*job.Cost;
        PublishCapital(job.Order.BuilderCiv);
    }
    private void AdvanceSurveyJob(SurveyJob job)
    {
        _surveyJob=null;
        var order=job.Order;
        var kind=job.Kind;
        string reason=SurveyPort() is {} p?SurveyObstacle(p,0,2):"原港停用";
        if(reason.Length==0&&kind!=OrbitalPart.Radio&&Survey(OrbitalPart.Radio) is not {Active:true})
            reason="通信星中断";
        if(reason.Length!=0)
        {
            MoveSurveyLot(job,1);
            SurveyNote(order.Part(kind),reason+"，撤单并退还原批材料。");
            _surveyReview=Seconds+OrbitalMotion.Period;
            return;
        }
        if(!job.Loaded)
        {
            _surveyJob=job with{Loaded=true,Due=Seconds+5*DaySeconds};
            SurveyNote(order.Part(kind),$"{SurveyCraft.Label(kind)}装车，{job.Cost} 份材料转入发射场。");
            return;
        }
        bool scout=kind==OrbitalPart.Scout;
        long arrival=scout?Seconds+180*DaySeconds:Seconds;
        var craft=new SurveyCraft(order,kind,job.Target,Seconds,arrival,job.Cost,job.Cost-2)
        {
            Release=scout?arrival-60*DaySeconds:0,
            ServiceEnd=scout?long.MaxValue:Seconds+(kind==OrbitalPart.Radio?2:4)*YearSeconds,
            Status=scout?"飞往"+Bodies[job.Target].Name:"在轨服务"
        };
        _surveyFleet.Add(craft);
        SurveySpent+=2;
        SurveyNote(craft.Id,$"{craft.Name}发射，消耗 2 份推进剂，{craft.Parts} 份载荷"+(scout?$"前往{Bodies[job.Target].Name}。":"入轨。"));
        if(scout)_surveyTransit=craft.Release;
        else
        {
            if(kind==OrbitalPart.Mapper)_surveyScan=Seconds+2*DaySeconds;
            _surveyPlan=kind==OrbitalPart.Radio?OrbitalPart.Mapper:OrbitalPart.Scout;
            _surveyReview=Seconds+20*DaySeconds;
        }
    }
}
