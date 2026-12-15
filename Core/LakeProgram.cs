using System.Security.Cryptography;
using System.Text.Json;

namespace Cosmos.Core;

public sealed partial class World
{
    public static World LakeStory()
    {
        var w=new World(20261212,CivSettings.Partnership.Extend(16));
        for(int i=0;i<750&&!w.Geological&&w.Lake==null;i++)w.FinishYear();
        if(w.Lake==null)throw new InvalidOperationException(w.LakeReason);
        w.Paused=true;
        return w;
    }

    private object LakeSnapshot()=>new{Lake,LakeReason,NextLakeEvent};
    private byte[] _lakeHash=new byte[32];
    private int _lakeLog,_lakeTrips,_lakeCouncil,_lakeBooks,_lakeRoll,_lakeWork;
    private object LakeHistory(LakeProgram p,int end)=>new
    {
        Events=p.Log.Skip(_lakeLog),Flights=p.Trips.Skip(_lakeTrips).Take(end-_lakeTrips),
        Choices=p.Council.Skip(_lakeCouncil),Years=p.Books.Skip(_lakeBooks),
        Moves=p.Roll.Skip(_lakeRoll),Services=p.Work.Skip(_lakeWork)
    };
    private void WriteLake(BinaryWriter writer)
    {
        writer.Write(NextLakeEvent);writer.Write(LakeReason);
        if(Lake is not {} p)return;
        writer.Write(_lakeHash);
        writer.Write(JsonSerializer.Serialize(new
        {
            p.Id,p.Body,p.Owner,p.Style,p.Source,p.Start,p.Last,p.Anniversary,p.Review,p.FirstLake,p.Relocated,
            p.Receded,p.Surveyed,p.NextIce,p.NextSupply,p.RoadDue,p.Started,p.NextService,p.Policy,p.Decision,p.Aim,p.Power,
            p.Sunshade,p.Shield,p.Ice,p.Drought,p.Grid,p.Sunset,p.Running,p.Storm,p.Facing,p.MirrorOn,p.ShadeOn,
            p.CoilOn,p.Mirrors,p.Shades,p.Coils,p.InitialReserve,p.IceReserve,p.Delivered,p.Loss,p.GasReserve,
            p.GasSupplied,p.GasUsed,p.Vessel,p.HullCost,p.Imported,p.Depot,p.Stock,p.Installed,p.Maintenance,
            p.Production,p.InitialOre,p.Ore,p.Spares,p.SurfaceOutput,p.Use,p.Generation,p.Reroutes,p.SurfaceIndustry,p.Reason,
            p.Region,p.Dry,p.Belt,p.Assets,p.Residents,Building=p.Building?.Id,Flight=p.Flight?.Id,
            History=LakeHistory(p,p.Trips.Count)
        }));
    }
    private void CloseLakeYear(YearReport report)
    {
        if(Lake is {} p)
        {
            // Fully consumed manifests and past readings are immutable. A
            // newly arrived lot may still be split between several assets.
            int end=_lakeTrips;
            while(end<p.Trips.Count&&p.Trips[end] is {Leg:LakeLeg.Complete or LakeLeg.Cancelled,PartsLeft:0})end++;
            using var stream=new MemoryStream();
            stream.Write(_lakeHash);JsonSerializer.Serialize(stream,LakeHistory(p,end));
            _lakeHash=SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length));
            _lakeLog=p.Log.Count;_lakeTrips=end;_lakeCouncil=p.Council.Count;
            _lakeBooks=p.Books.Count;_lakeRoll=p.Roll.Count;_lakeWork=p.Work.Count;
        }
        if(Haven is {Established:>0})NextLakeEvent=Math.Min(NextLakeEvent,report.EndSeconds);
    }

    private void LakeNote(LakeProgram p,string kind,string text,int asset=0,int flight=0,int person=0)
    {
        int previous=p.Log.Count;
        p.Log.Add(new(previous+1,previous,Seconds,kind,text,asset,flight,person));
        p.Reason=LakeReason=text;
    }
    private static int LakeValue(LakeProgram p,LakeControl control)=>control switch
    {
        LakeControl.Policy=>p.Policy,LakeControl.Aim=>p.Aim,LakeControl.Power=>p.Power?1:0,
        LakeControl.Sunshade=>p.Sunshade?1:0,LakeControl.Shield=>p.Shield?1:0,LakeControl.Ice=>p.Ice?1:0,
        LakeControl.Grid=>p.Grid?1:0,LakeControl.Drought=>p.Drought?1:0,LakeControl.Sunset=>p.Sunset?1:0,
        _=>throw new ArgumentOutOfRangeException(nameof(control))
    };
    public bool CanSetLake(LakeControl control,int value)=>HasLake&&SystemNumber==0&&Lake is {} p&&
        Enum.IsDefined(control)&&value>=0&&value<=(control switch{LakeControl.Policy=>3,LakeControl.Aim=>2,_=>1})&&
        value!=LakeValue(p,control)&&(control!=LakeControl.Sunset||p.YearsElapsed<10);

    public WorldEvent SetLake(LakeControl control,int value)
    {
        RequireRootTimeline();
        if(!CanSetLake(control,value))throw new InvalidOperationException("无效或未改变的湖岸指令。");
        var p=Lake!;
        int previous=LakeValue(p,control);
        AccrueLake(p);
        bool on=value==1;
        string text;
        switch(control)
        {
            case LakeControl.Policy:
                p.Policy=value;text=value switch{0=>"保留冰原，撤下改造任务",1=>"提议运冰与反射增温",2=>"保护冰原，工业外迁至轨道",_=>"由议会自行比较方案"};break;
            case LakeControl.Power:p.Power=on;text=on?"接通工程母线，先核对检修期限":"工程断电，封存施工进度";break;
            case LakeControl.Aim:p.Aim=value;text=value switch{0=>"镜面转向湖盆",1=>"镜面转向无水旱谷",_=>"镜面偏向行星背面"};break;
            case LakeControl.Sunshade:p.Sunshade=on;text=on?"展开湖盆上空的遮阳板":"收起遮阳板";break;
            case LakeControl.Shield:p.Shield=on;text=on?"接通防护线圈":"关闭防护线圈";break;
            case LakeControl.Ice:p.Ice=on;text=on?"恢复西部冰川采运":"封闭采冰口，已装船的货物照常交割";break;
            case LakeControl.Drought:p.Drought=on;text=on?"干风增强，水面蒸发加剧":"干风减弱，恢复常年蒸发率";break;
            case LakeControl.Grid:p.Grid=on;text=on?"隔离工业带第三段支路":"恢复第三段独立供电";break;
            default:p.Sunset=on;text=on?"预约第十年末切断工程供电":"取消第十年停机预约";break;
        }
        Record(p.Body,"LakeControl",text,previous,value,_nextCommand++,(int)control);
        LakeNote(p,"Control",text);
        if(p.Council.Count>0&&control is LakeControl.Policy or LakeControl.Power or LakeControl.Drought or LakeControl.Ice)
            ReviewLake(p);
        DispatchLake(p);RefreshLake(p);ScheduleLake(p);
        return _events[^1];
    }

    private void ProposeLake()
    {
        if(Geological||Haven is not {Established:>0,Level:>=4,Power:true,Supply:true} h||
           h.Sites[3] is not {Active:true,Workers:>0,Samples:>0}||
           Ice is not {Phase:IcePhase.Complete} ice||!ice.Reports.Any(r=>r.Receiver==h.Owner&&r.Adopted>0)||
           ResolvePort(h.Source) is not {Active:true} city||city.CivId!=h.Owner)
        {LakeReason="等待冰原轮班、已采纳的探冰档案和旋城电网";return;}
        string wait=StationObstacle(city,10,0);
        if(wait.Length!=0){LakeReason=wait+"，下一年重审湖盆提案";return;}
        var p=Lake=new(h,Seconds,1_500_000_000+SystemNumber,h.Style,1500+StyleOf(Seed,h.Owner,72,160));
        p.Surveyed=Seconds;p.NextIce=p.Start+80*DaySeconds;
        CensusLake(p);
        LakeNote(p,"Survey",$"{p.Region.Name}西部冰川复勘可采 {p.InitialReserve} 份，气藏 {p.GasReserve} 份，矿料 {p.Ore} 份。十天后表决。");
    }

    private void ReviewLake(LakeProgram p)
    {
        var h=Haven!;var r=p.Region;
        int evacuation=r.RoadBlocked&&!r.NewPort?r.Population:0;
        int water=Math.Max(0,70-r.Water);
        int food=Math.Max(0,12-h.Sites[3].Food);
        int cost=2*h.Freight+p.Equipment.Count(a=>a.ServiceDue>0&&a.ServiceDue<=Seconds)*3;
        int ecosystem=100-r.Native;
        bool local=p.Segments>=3&&p.Ore>0;
        string wait=!p.Power||!h.Power?"工程母线无电":!h.Signal&&p.Vessel==0?"提案未送达":
            !local&&(!h.Supply||!h.SpareSupply)?"跨星补给暂停":
            !local&&h.Sites[3].Population==0?"冰原无人值守":
            p.Vessel!=0?"":ResolvePort(h.Source) is not {Active:true} city||city.CivId!=h.Owner?"原港已关闭":
            StationObstacle(city,10,0);
        bool eligible=wait.Length==0;
        int warmth=100+water/2+food+Math.Min(20,r.Crops/4)-cost-ecosystem/4-evacuation*2
            -(p.Drought?95:0)-(p.Ice?0:40)+(p.Decision==1?10:0);
        int protect=55+ecosystem/3+(h.Protection||h.Route==HavenRoute.Ecology?95:0)
            +(p.Drought?28:0)+(p.Decision==2?10:0)-cost;
        LakeScore[] options=[
            new(0,65,true,p.Vessel==0?"保留原生冰川与旧港":"停建封存，靠现有港区维生"),
            new(1,warmth,eligible,$"缺水 {water}、缺粮 {food}、维护 {cost}、生态扰动 {ecosystem}、待安置 {evacuation} 人"+(p.Drought?"，干风损水":"")),
            new(2,protect,eligible,"保护冰川，转移地面工业"+(h.Protection?"，当地已有采掘限制":""))];
        var best=p.Policy==3?options.Where(x=>x.Eligible).OrderByDescending(x=>x.Score)
            .ThenByDescending(x=>x.Policy==p.Decision).ThenBy(x=>x.Policy).First():options[p.Policy];
        int previous=p.Decision;
        p.Decision=best.Eligible?best.Policy:0;
        string why=(p.Decision switch{1=>"运冰增温",2=>"保护与外迁",_=>"维持现状"})+"。"+
            (p.Policy!=0&&!eligible?wait+"，恢复后复议":best.Reason);
        p.Council.Add(new(Seconds,p.Policy,p.Decision,water,food,cost,ecosystem,evacuation,Array.AsReadOnly(options),why));
        if(p.Council.Count==1||p.Decision!=previous)LakeNote(p,"Council",why);
        p.Review=p.Anniversary;
        if(p.Decision!=0&&p.Vessel==0)
        {
            ImportLake(p,p.Decision==1?28:14);
            if(p.Depot<2)throw new InvalidOperationException("湖岸船厂未收到船体材料。");
            p.Depot-=2;p.HullCost=2;p.Started=Seconds;p.Vessel=++_weatherBatch;
            LakeNote(p,"Hull",$"母港用 2 份材料建成密封货船 {p.Vessel}，可运构件和冰芯。");
        }
    }

    private void ScheduleLake(LakeProgram p)
    {
        long due=Math.Min(p.Anniversary,Math.Min(p.Review,p.RoadDue));
        if(p.Flight is {} t)due=Math.Min(due,t.Due);
        if(p.Building is {} b)due=Math.Min(due,b.Due);
        if(p.NextIce>Seconds&&p.Running&&p.Decision==1&&p.Ice)due=Math.Min(due,p.NextIce);
        if(p.NextService>Seconds)due=Math.Min(due,p.NextService);
        if(p.NextSupply>Seconds)due=Math.Min(due,p.NextSupply);
        long day=(Seconds-p.Start)/DaySeconds;
        // All site horizons lie on day 2 + n*4. Also split the meter at
        // both ends of the local annual particle storm.
        long horizon=p.Start+(2+4*((day+2)/4))*DaySeconds;
        long season=p.Anniversary-YearSeconds;
        long storm=season+((Seconds-season)<75*DaySeconds?75:95)*DaySeconds;
        if(storm>Seconds)due=Math.Min(due,storm);
        NextLakeEvent=Math.Min(due,horizon);
        if(NextLakeEvent<=Seconds)throw new InvalidOperationException("湖岸调度未越过当前模拟秒。");
    }

    private void AdvanceLake()
    {
        NextLakeEvent=long.MaxValue;
        if(Lake==null)ProposeLake();
        if(Lake is not {} p)return;
        AccrueLake(p);
        if(Seconds==p.Anniversary)
        {
            SettleLake(p);
            p.Anniversary+=YearSeconds;
            if(p.Sunset&&p.YearsElapsed==10)
            {
                p.Sunset=false;p.Power=false;
                LakeNote(p,"Sunset","满十年，按预约断开工程母线。镜片、气体维护和工业带同时停机。");
            }
        }
        if(Seconds==p.RoadDue)OpenLakePort(p);
        if(Seconds>=p.Review)ReviewLake(p);
        if(p.Flight is {} t&&t.Due<=Seconds)MoveLakeShip(p,t);
        DispatchLake(p);RefreshLake(p);ScheduleLake(p);
    }
}
