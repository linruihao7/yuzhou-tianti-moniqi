using System.Security.Cryptography;
using System.Text.Json;

namespace Cosmos.Core;

public sealed partial class World
{
    public static World EmberStory()
    {
        var w=new World(20261212,CivSettings.Partnership.Extend(17));
        for(int i=0;i<750&&!w.Geological&&w.Ember==null;i++)w.FinishYear();
        if(w.Ember==null)throw new InvalidOperationException(w.EmberReason);
        w.Paused=true;
        return w;
    }

    // Old entries are immutable. The annual chain seals each exactly once.
    // Mutable ship and radio manifests stay in full until their final state.
    private byte[] _emberSeal=new byte[32];
    private int _emberLog,_emberChoice,_emberLot,_emberRepair,_emberGrid,_emberLocal,_emberYear,_emberMove,_emberOperator,_emberAssembly,_emberGone;
    private object EmberTail(EmberProgram p)=>new
    {
        History=p.Log.Skip(_emberLog),Choices=p.Council.Skip(_emberChoice),Lots=p.Depot.Skip(_emberLot),
        Repairs=p.Work.Skip(_emberRepair),Power=p.Grid.Skip(_emberGrid),Local=p.Records.Skip(_emberLocal),
        Years=p.Books.Skip(_emberYear),Transfers=p.Moves.Skip(_emberMove),Operators=p.Tenure.Skip(_emberOperator),
        Assembly=p.Orders.Skip(_emberAssembly),ClosedPeople=p.Gone.Skip(_emberGone)
    };
    private object EmberSnapshot()=>new
    {
        Ember,EmberReason,NextEmberEvent,Collectors=Ember?.Collectors,History=Ember?.History,Choices=Ember?.Choices,
        Lots=Ember?.Lots,Repairs=Ember?.Repairs,Power=Ember?.Power,Flights=Ember?.Flights,Messages=Ember?.Messages,
        Local=Ember?.Local,Years=Ember?.Years,Trades=Ember?.Trades,Operators=Ember?.Operators,
        Transfers=Ember?.Transfers,People=Ember?.People,Assembly=Ember?.Assembly
    };
    private void WriteEmber(BinaryWriter w)
    {
        w.Write(NextEmberEvent);w.Write(EmberReason);
        if(Ember is not {} p)return;
        w.Write(_emberSeal);
        // Orbital phase is analytic. Only assembly, failure or retirement
        // changes this inventory, so a quiet century need not write 288
        // identical documents per year. Full disk snapshots keep each frame.
        p.CollectorHash??=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(p.Collectors));
        w.Write(p.CollectorHash);
        w.Write(JsonSerializer.Serialize(new{State=p,p.Messages,p.Flights,p.Trades,People=p.Living,Tail=EmberTail(p)}));
    }
    private void CloseEmberYear(YearReport report)
    {
        if(Ember is {} p)
        {
            using var buffer=new MemoryStream();
            buffer.Write(_emberSeal);JsonSerializer.Serialize(buffer,EmberTail(p));
            _emberSeal=SHA256.HashData(buffer.GetBuffer().AsSpan(0,(int)buffer.Length));
            _emberLog=p.Log.Count;_emberChoice=p.Council.Count;_emberLot=p.Depot.Count;_emberRepair=p.Work.Count;
            _emberGrid=p.Grid.Count;_emberLocal=p.Records.Count;_emberYear=p.Books.Count;_emberMove=p.Moves.Count;
            _emberOperator=p.Tenure.Count;_emberAssembly=p.Orders.Count;_emberGone=p.Gone.Count;
        }
        else if(Lake is {Segments:>=3}&&SystemNumber==0)NextEmberEvent=report.EndSeconds;
    }
    private void EmberNote(EmberProgram p,string kind,string text,int asset=0,int flight=0,int person=0)
    {
        p.Log.Add(new(p.Log.Count+1,p.Log.Count,Seconds,kind,text,asset,flight,person));
        p.Reason=EmberReason=text;
    }

    private static int EmberValue(EmberProgram p,EmberControl c)=>c switch
    {
        EmberControl.Policy=>p.Policy,EmberControl.Legacy=>p.Legacy,EmberControl.Partner=>p.Partner?1:0,
        EmberControl.Shipping=>p.Shipping?1:0,EmberControl.Maintenance=>p.Maintenance?1:0,
        EmberControl.Receiver=>p.Receiver?1:0,EmberControl.Signal=>p.Signal?1:0,EmberControl.Recycling=>p.Recycling?1:0,
        EmberControl.Sunset=>p.Sunset?1:0,EmberControl.Blackout=>p.Blackout?1:0,
        _=>throw new ArgumentOutOfRangeException(nameof(c))
    };
    public bool CanSetEmber(EmberControl control,int value)=>HasEmber&&SystemNumber==0&&Ember is {Stress:false} p&&
        Enum.IsDefined(control)&&value>=0&&value<=(control switch{EmberControl.Policy=>4,EmberControl.Legacy=>3,_=>1})&&
        EmberValue(p,control)!=value&&(control switch
        {
            EmberControl.Legacy=>p.Dock.Surveyed>0&&p.Dock.Relit+p.Dock.Scrapped+p.Dock.Protected==0,
            EmberControl.Sunset=>p.Interrupted==0&&p.Extinct==0,
            EmberControl.Blackout=>p.Offline==0&&p.Founded==0,
            EmberControl.Policy or EmberControl.Partner or EmberControl.Maintenance=>p.Extinct==0,
            _=>true
        });

    public WorldEvent SetEmber(EmberControl control,int value)
    {
        RequireRootTimeline();
        if(!CanSetEmber(control,value))throw new InvalidOperationException("无效、过期或未改变的重光指令。");
        var p=Ember!;int old=EmberValue(p,control);bool on=value==1;
        string text;
        switch(control)
        {
            case EmberControl.Policy:
                p.Policy=value;
                if(p.Interrupted==0)p.Sunset=value==3;
                if(p.Offline==0&&p.Founded==0)p.Blackout=value==3;
                text=value switch{1=>"议会只评估恒星采光",2=>"议会只评估远星移民",3=>"合建采光与远航，预约停修及殖地建成后断联四十九年",
                    4=>"拒绝新扩张，已出港航次继续",_=>"由议会自行决定是否扩张"};break;
            case EmberControl.Partner:p.Partner=on;text=on?"开放共同出资":"合作方停止新出资，旧构件保留原主";break;
            case EmberControl.Shipping:p.Shipping=on;text=on?"恢复装运与施工":"暂停施工和装运，保留货舱与缺口";break;
            case EmberControl.Maintenance:p.Maintenance=on;text=on?"恢复检修班":"暂停检修，已服役构件继续老化";break;
            case EmberControl.Receiver:
                p.Receiver=on;if(!on)p.Output=0;
                text=on?"接收站恢复，等待下一束能量":"隔离接收站，停用终端";break;
            case EmberControl.Signal:
                p.Signal=on;p.NextContact=long.MaxValue;
                if(on&&p.Offline>0&&p.Reconnected==0)p.Reconnected=Seconds;
                text=on?"重建中继链路，逐封核查缓存":"停止收信，在途消息保留原到达秒";break;
            case EmberControl.Recycling:p.Recycling=on;text=on?"恢复方舟水粮再生":"关闭方舟再生舱，开始消耗存粮";break;
            case EmberControl.Sunset:p.Sunset=on;text=on?"预约第 28 年停止检修":"取消停修预约";break;
            case EmberControl.Blackout:p.Blackout=on;text=on?"预约落地后断联四十九年":"取消断联预约";break;
            default:p.Legacy=value;text=value switch{1=>"调查后保护旧址",2=>"调查后回收可用残件",3=>"调查后尝试修复",
                _=>"由返乡者调查后决定"};break;
        }
        Record(p.Source.Planet,"EmberControl",text,old,value,_nextCommand++,(int)control);
        EmberNote(p,"Control",text);
        if(control==EmberControl.Signal&&on&&p.Founded!=0&&p.Colony>0&&p.Contract==0)
        {
            p.Ordered=false;
            SendEmber(p,EmberPost.News,1,0,$"本地 {p.Colony} 人，余料 {p.ColonyStock} 份，重新申请交换。");
        }
        if(p.Choices.Count>0)
        {
            if(control is EmberControl.Policy or EmberControl.Partner or EmberControl.Shipping or EmberControl.Maintenance)
                ReviewEmber(p);
            if(control==EmberControl.Signal)ProcessEmberMessages(p);
            DispatchEmber(p);ScheduleEmber(p);
        }
        return _events[^1];
    }

    private void ProposeEmber()
    {
        if(Geological||SystemNumber!=0||Forge is not {Phase:ForgePhase.Complete} f||
            Haven is not {Established:>0,Power:true,Level:>=4} h||Lake is not {Segments:>=3,Surveyed:>0}||
            ResolvePort(h.Source) is not {Active:true} city||city.CivId!=h.Owner)
        {EmberReason="等待冶炼船交付、旋城入住和三段工业带";return;}
        string wait=StationObstacle(city,8,6);
        if(wait.Length>0){EmberReason=wait+"，下个年界复议";return;}
        // An adjacent lens, not the ore already drawn into the S4 smelter.
        var p=Ember=new(f,h,Seconds,72,1540+StyleOf(Seed,f.Mine,7,181));
        p.Destination=new(1,2,7,0);p.Third=new(2,2,8,0);
        EmberNote(p,"Survey",$"{p.MineName}矿场 {p.Mine} 下方复勘出新矿层 {p.MineLayer}，可用金属 {p.InitialOre} 份。十天后议事。");
    }
    private void ReviewEmber(EmberProgram p)
    {
        if(p.Extinct!=0){p.Review=long.MaxValue;return;}
        var h=Haven!;var l=Lake!;
        var city=ResolvePort(p.Source);
        bool first=p.Dock.Built==0;
        int free=city!=null?Inventory(city.Id)?.Available??0:0;
        int capacity=Math.Min(40,first?free:p.Stock+Math.Min(p.Ore,4+l.Segments));
        int ships=p.Shipping&&h.Supply&&h.Power?h.Ships.Count:0;
        int gap=Math.Max(0,3*l.Segments+h.OnDuty*2+l.Use-l.Generation-p.Output/300);
        int risk=(p.Maintenance?0:35)+(p.Receiver?0:20)+Math.Min(24,p.Panels.Count-p.Online);
        var peer=_places.FirstOrDefault(a=>a.Active&&a.CivId!=p.Owner&&a.PlanetId==p.Source.Planet&&
            StationObstacle(a,4,0).Length==0);
        bool ally=p.Partner&&h.Cooperation&&peer!=null;
        int cooperation=ally?14:0;
        string obstacle=first&&(city is not {Active:true}||city.CivId!=p.Owner)?"母港失联":
            first&&city!.Population-_living.Count(i=>Person(i)!.Home==city.Id)<16?"原港没有十六个空闲席位":
            first?StationObstacle(city!,4,6):"";
        if(obstacle.Length==0&&ships<1)obstacle="先恢复物流船队与供电";
        bool ready=obstacle.Length==0;
        bool flight=ready&&p.Signal&&h.Signal;
        int solar=gap*3+capacity+cooperation+(h.Route==HavenRoute.Energy?38:0)-risk;
        int migration=30+Math.Min(20,l.Region.Population*5)+capacity-risk/3+
            (h.Route is HavenRoute.Colony or HavenRoute.DeepSpace?40:0);
        EmberScore[] options=[
            new(4,38,true,"维持现状，保留现有航次"),
            new(1,solar,ready,ready?$"能源缺口 {gap}，产能 {capacity}，维护风险 {risk}":obstacle),
            new(2,migration,flight,!ready?obstacle:!flight?"深空通信未通":"先送无人探路船，再按回信调拨方舟"),
            new(3,(solar+migration)/2+cooperation-8,flight&&ships>=2,!ready?obstacle:!flight?"深空通信暂停":ships<2?"先补足第二艘船":"两线共用码头，分开拨款")];
        var best=p.Policy==0?options.Where(x=>x.Eligible).OrderByDescending(x=>x.Score).ThenByDescending(x=>x.Policy==p.Decision)
            .ThenBy(x=>x.Policy).First():options.Single(x=>x.Policy==p.Policy);
        int previous=p.Decision;bool joint=p.Joint;
        p.Decision=best.Eligible?best.Policy:4;p.Joint=ally&&p.Decision is 1 or 3;
        string why=(p.Decision switch{1=>"采光",2=>"远航",3=>"并行",_=>"暂不扩张"})+
            (p.Joint?" · 合建。":p.Decision==4?"。":" · 自建。")+best.Reason;
        p.Council.Add(new(Seconds,p.Policy,p.Decision,gap,capacity,ships,risk,cooperation,Array.AsReadOnly(options),why));
        if(p.Council.Count==1||previous!=p.Decision||joint!=p.Joint)EmberNote(p,"Council",why);
        p.Review=p.Anniversary;
        if(p.Decision==4)return;
        if(first)
        {
            PayEmber(p,city!,Math.Min(8,free),false);
            MoveGoods(city!.Id,Goods.Grain,-6,"重光码头口粮");p.Food=6;
            FoundEmberDock(p,city);
            p.NextWorks=Seconds+20*DaySeconds;p.NextPower=Seconds+30*DaySeconds;
        }
        if(p.Joint&&p.Donated==0&&peer!=null)PayEmber(p,peer,4,true);
    }
    private void PayEmber(EmberProgram p,FrontierPlace town,int amount,bool ally)
    {
        int left=amount;
        foreach(var kind in new[]{Goods.Carry,Goods.Boards,Goods.Tools})
        {
            int take=Math.Min(Inventory(town.Id)!.Amount(kind),left);
            if(take>0)MoveGoods(town.Id,kind,-take,"重光码头出资");
            left-=take;
        }
        if(left!=0)throw new InvalidOperationException("码头拨款超出原仓库存。");
        PublishCapital(town.CivId);
        p.Imported+=amount;p.Stock+=amount;
        if(ally){p.Ally=town.CivId;p.Donated=amount;p.AllyStock=amount;}
        p.Depot.Add(new(++_weatherBatch,Seconds,town.CivId,AddressOf(town.Id),amount,"出资",p.Dock.Id,0));
        EmberNote(p,"Fund",$"{PortName(AddressOf(town.Id))}拨出 {amount} 份现货，移交码头专仓。",p.Dock.Id);
    }
    private void ScheduleEmber(EmberProgram p)
    {
        long due=Math.Min(p.Anniversary,p.Review);
        due=Math.Min(due,Math.Min(p.NextPower,p.NextWorks));due=Math.Min(due,Math.Min(p.NextService,p.NextRuin));
        due=Math.Min(due,Math.Min(p.NextContact,p.NextMail));
        foreach(var b in p.Builders)due=Math.Min(due,b.Due);
        foreach(var t in p.Traffic)due=Math.Min(due,t.Due);
        if(due<=Seconds)throw new InvalidOperationException($"重光事件未越过当前秒 {Seconds} / {due}。");
        NextEmberEvent=due;
    }
    private void AdvanceEmber()
    {
        NextEmberEvent=long.MaxValue;
        if(Ember==null)ProposeEmber();
        if(Ember is not {} p)return;
        p.Last=Seconds;
        if(Seconds==p.Anniversary)
        {
            SettleEmber(p);p.Anniversary+=YearSeconds;
        }
        if(p.NextContact<=Seconds)
        {
            p.NextContact=long.MaxValue;p.Signal=true;p.Reconnected=Seconds;
            EmberNote(p,"Reconnect","中继重连，先验旧令，再询问殖地现状。");
            SendEmber(p,EmberPost.News,1,0,$"本地 {p.Colony} 人，余料 {p.ColonyStock} 份，申请交换。");
            p.NextMail=Seconds;
        }
        if(p.NextMail<=Seconds)ProcessEmberMessages(p);
        if(p.Review<=Seconds)ReviewEmber(p);
        if(p.NextService<=Seconds)FailEmberPanels(p);
        foreach(var b in p.Builders)if(b.Due<=Seconds)MoveEmberBuilder(p,b);
        if(p.NextPower<=Seconds)TransferEmberPower(p);
        foreach(var t in p.Traffic.Where(t=>t.Due<=Seconds).ToArray())MoveEmberFlight(p,t);
        if(p.NextWorks<=Seconds)MineEmber(p);
        if(p.NextRuin<=Seconds)InspectEmberDock(p);
        DispatchEmber(p);ScheduleEmber(p);
    }
    private void DispatchEmber(EmberProgram p)
    {
        DispatchEmberShips(p);
        DispatchEmberBuilders(p);
    }
}
