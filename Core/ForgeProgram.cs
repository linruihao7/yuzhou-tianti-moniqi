namespace Cosmos.Core;

// These are local rules of the simulator, independent of the visual radius.
// A synchronous cable needs a surveyed equatorial slot, a spool of its own
// and an available inspection team. The asteroid has no suitable slot.
public sealed record ForgeLiftSite(int RotationHours,int CableKits,bool Equatorial,bool Maintained)
{
    public string Obstacle=>RotationHours is <8 or >36?"自转周期超出试验范围":
        CableKits<2?"缆材不足":!Equatorial?"没有赤道同步站位":!Maintained?"没有检修班组":"";
    public bool Allowed=>Obstacle.Length==0;
}

public sealed partial class World
{
    private object ForgeSnapshot()=>new {Forge,ForgeReason,NextForgeEvent,Bids=_forgeBids};

    public static World ForgeStory(ForgeScenario scenario=ForgeScenario.Ore)
    {
        var w=new World(20261212,CivSettings.Partnership.Extend(14));
        for(int i=0;i<750&&!w.Geological&&w.Forge==null;i++)w.FinishYear();
        if(w.Forge==null)throw new InvalidOperationException(w.ForgeReason);
        if(scenario!=ForgeScenario.Ore)w.SetForge(ForgeControl.Scenario,(int)scenario);
        w.Paused=true;
        return w;
    }

    private void CloseForgeYear(YearReport report)
    {
        if(Forge==null&&Ice is {Phase:IcePhase.Complete})NextForgeEvent=report.EndSeconds;
    }

    private static int ForgeNeed(Warehouse? bin)=>bin==null?0:Math.Max(0,bin.RequestedTools-bin.UsedTools-bin.Tools);
    private void ProposeForge()
    {
        // Retain the previous mission's navigation qualification. Old water
        // measurements never become ore claims: the new survey runs on site.
        if(Geological||Ice is not {Phase:IcePhase.Complete} mission||
           !mission.Reports.Any(r=>r.Receiver==mission.Owner&&r.Adopted>0)||
           Outpost is not {Level:3,OnDuty:>0} s||s.Supply==StationSupply.Stopped||
           !s.Part(StationPart.Dock).Active||!s.Part(StationPart.Antenna).Active||
           ResolvePort(s.Source) is not {Active:true} city||city.CivId!=s.Owner)
        {
            ForgeReason="等候考察航迹归档及合港站恢复通信和转运";
            return;
        }
        var bin=Inventory(city.Id);
        int stock=bin?.Available??0,missing=ForgeNeed(bin);
        const int wait=65,units=12;
        string obstacle=StationObstacle(city,units,0);
        int preference=SchoolAt(city.Id)?.Focus is PathKind.Machine or PathKind.Digital?25:10;
        int score=3*Math.Min(80,missing)+2*Math.Min(60,ChartedRegions*5)+preference+20
                  -2*(units*100/Math.Max(units,stock))-50-20;
        if(obstacle.Length==0&&(missing<3||score<=wait))obstacle="维持现状，先用地表工具和现有合港班船";
        _forgeBids.Add(new(Seconds,city.Id,missing,stock,score,wait,obstacle.Length==0,obstacle));
        if(obstacle.Length!=0){ForgeReason=obstacle+"，下个年界复议";return;}
        var order=new Manifest(new(s.Source,++_weatherBatch,OrbitalPart.ForgeHull),s.Source,s.Owner,1,_weatherBatch,Seconds);
        var f=Forge=new(order,s.Style,21+StyleOf(Seed,city.Id,4,9),missing);
        ForgeNote(f,$"{PortName(f.Source)}的工坊仍缺 {missing} 份工具。合港站提议勘探灰帆，为补给船备料。");
    }

    private void ForgeNote(ForgeProgram f,string text,int batch=0,int ship=0)
    {
        f.Reason=ForgeReason=text;
        int prev=f.Log.Count;
        f.Log.Add(new(prev+1,prev,Seconds,f.Phase,batch,ship,text));
    }

    private void ForgeWait(ForgeProgram f,string text)
    {
        if(f.Reason!=text)ForgeNote(f,text);
    }

    private void ForgeStage(ForgeProgram f,ForgePhase phase,string text,int days=1,int batch=0)
    {
        f.Phase=phase;f.Since=Seconds;
        f.Due=days==0?long.MaxValue:Seconds+days*DaySeconds;
        if(f.Finished)f.CompletedAt=Seconds;
        ForgeNote(f,text,batch);
    }

    private static int ForgeSetting(ForgeProgram f,ForgeControl control)=>control switch
    {
        ForgeControl.Scenario=>(int)f.Scenario,ForgeControl.Power=>f.Power?1:0,ForgeControl.Eclipse=>f.Eclipse?1:0,
        ForgeControl.Shipping=>f.Shipping?1:0,ForgeControl.Demand=>f.Demand?1:0,ForgeControl.Warehouse=>f.Warehouse?1:0,
        ForgeControl.Engine=>f.Engine?1:0,ForgeControl.Maintenance=>f.Maintenance?1:0,
        ForgeControl.Elevator=>f.ElevatorRequested?1:0,ForgeControl.Fuel=>f.Fuel?1:0,
        _=>throw new ArgumentOutOfRangeException(nameof(control))
    };

    public bool CanSetForge(ForgeControl control,int value)
    {
        if(!HasForge||SystemNumber!=0||Forge is not {Finished:false} f||!Enum.IsDefined(control)||
           value<0||value==ForgeSetting(f,control))return false;
        return control switch
        {
            ForgeControl.Scenario=>f.Phase==ForgePhase.Planned&&Enum.IsDefined((ForgeScenario)value),
            ForgeControl.Elevator=>f.Phase==ForgePhase.Planned&&value<=1,
            ForgeControl.Engine=>f.Build<3&&value<=1,
            _=>value<=1
        };
    }

    public WorldEvent SetForge(ForgeControl control,int value)
    {
        RequireRootTimeline();
        if(!CanSetForge(control,value))throw new InvalidOperationException("当前不能更改这项太空工业指令。");
        var f=Forge!;
        int old=ForgeSetting(f,control);
        bool on=value==1;
        string text;
        switch(control)
        {
            case ForgeControl.Scenario:
                f.Scenario=(ForgeScenario)value;
                f.ElevatorRequested=f.Scenario==ForgeScenario.Elevator;
                text=f.Scenario switch
                {
                    ForgeScenario.Silver=>"改议碎银表面矿场，使用离表货船",
                    ForgeScenario.Elevator=>"改议碎银赤道矿场，申请同步电梯",
                    ForgeScenario.Depleted=>"改查灰帆旧矿尾脉，复核两笔八份订单",
                    ForgeScenario.Busy=>"改议灰帆大矿脉，核算三十二艘运矿船的需求",
                    _=>"恢复灰帆主矿脊提案"
                };
                break;
            case ForgeControl.Power:
                f.Power=on;
                if(!on){f.Powered=f.Mining=false;SwitchForgeModules(f,false);HoldForgeShips(f);}
                text=on?"接通工业母线，下个班次复工":"切断工业母线，保留货物与在制品";
                break;
            case ForgeControl.Eclipse:f.Eclipse=on;text=on?"集光翼入影，先用蓄电池":"结束遮光，日照班次恢复集光";break;
            case ForgeControl.Shipping:f.Shipping=on;text=on?"复航，等待下个窗口":"暂停新发运，已上路的货物继续交付";break;
            case ForgeControl.Warehouse:
                f.Warehouse=on;
                if(!on)HoldForgeShips(f);
                text=on?"开放目的仓，按原预约收货":"关闭目的仓，新到货物暂留船舱";
                break;
            case ForgeControl.Engine:f.Engine=on;text=on?"交付动力接口，复核原船号":"扣留动力接口，禁止离坞";break;
            case ForgeControl.Maintenance:
                f.Maintenance=on;
                text=on?"空闲船进坞保养，记录货主积压":"结束停航检修，完成当前保养后重新派遣";
                break;
            case ForgeControl.Elevator:f.ElevatorRequested=on;text=on?"申请同步电梯，先审查自转、缆材、站位和维护":"取消电梯申请，保留货船";break;
            case ForgeControl.Fuel:f.Fuel=on;text=on?"恢复燃料制备，依次处理待发运单":"暂停燃料制备，只使用现存罐料";break;
            default:
                f.Demand=on;
                if(!on)CancelForgeOrders(f);
                else ResumeForgeOrders(f);
                text=on?"恢复新订单评审":"停止新订单，释放未装货的仓位，已发船继续履约";
                break;
        }
        Record(2,"ForgeControl",text,old,value,_nextCommand++,(int)control);
        ForgeNote(f,text);
        if(f.Due==long.MaxValue&&!f.Finished)
            f.Due=f.Start+((Seconds-f.Start)/DaySeconds+1)*DaySeconds;
        ScheduleForge(f);
        return _events[^1];
    }

    private void ScheduleForge(ForgeProgram f)
    {
        long next=f.Due;
        foreach(var ship in f.Fleet)next=Math.Min(next,ship.Due);
        NextForgeEvent=next;
    }

    private void AdvanceForge()
    {
        NextForgeEvent=long.MaxValue;
        if(Forge==null)ProposeForge();
        if(Forge is not {} f)return;
        if(f.Due<=Seconds)
        {
            if(f.Installed<4)SetUpForge(f);
            else OperateForge(f);
        }
        else if(f.Fleet.Any(s=>s.Due<=Seconds))AdvanceForgeShips(f);
        ScheduleForge(f);
        if(NextForgeEvent<=Seconds)throw new InvalidOperationException("工业事件未越过当前模拟秒。");
    }

    private void TransferForge(ForgeProgram f,int sign)
    {
        void Move(Goods kind,int amount)=>MoveGoods(f.Source.Town,kind,amount*sign,
            sign<0?"锻星专仓预留":"锻星撤单归仓",lot:f.Order.Batch);
        Move(Goods.Carry,f.Carry);Move(Goods.Boards,f.Boards);Move(Goods.Tools,f.Tools);
        PublishCapital(f.Owner);
    }

    private void SetUpForge(ForgeProgram f)
    {
        var city=ResolvePort(f.Source);
        if(f.Phase==ForgePhase.Planned)
        {
            int cost=f.Busy?57:12;
            var bin=Inventory(f.Source.Town);
            string reason=city is not {Active:true}||city.CivId!=f.Owner?"地表原港已关闭":StationObstacle(city,cost,0);
            if(reason.Length>0||!f.Demand||bin==null)
            {
                ForgeStage(f,ForgePhase.Cancelled,reason.Length>0?reason:"撤销需求，保留原库存",0);
                return;
            }
            f.Cost=cost;f.Carry=Math.Min(cost,bin.Carry);f.Boards=Math.Min(cost-f.Carry,bin.Boards);
            TransferForge(f,-1);
            ForgeStage(f,ForgePhase.Reserved,$"工坊转入专仓 {cost} 份，含 {f.Kits} 份设备、{f.FeedLots} 桶制备原料和一级运载器。",2);
            return;
        }
        if(f.Phase==ForgePhase.Reserved)
        {
            if(!f.Demand||city is not {Active:true}||city.CivId!=f.Owner||
               Outpost is not {Level:3} s||s.Supply==StationSupply.Stopped||!s.Part(StationPart.Dock).Active||
               !GroundStationReady(city)||PassageClosed(f.Owner,city.RegionId,4)||FrozenEra(f.Owner))
            {
                TransferForge(f,1);f.Cost=f.Boards=f.Carry=0;
                ForgeStage(f,ForgePhase.Cancelled,"发射撤销，设备和制备原料退还原港。",0);
                return;
            }
            if(SolarStorm){ForgeStage(f,ForgePhase.Reserved,"恒星风暴暂缓起飞，专仓封存。",2);return;}
            ForgeStage(f,ForgePhase.Launch,$"运载器从{PortName(f.Source)}起飞，前往{f.BodyName}勘探。",3);
            return;
        }
        if(f.Phase==ForgePhase.Launch)
        {
            f.Survey=100;
            f.Site=new(f.Silver?18:6,f.Kits>=10?2:0,f.Silver,Outpost is {OnDuty:>0}&&!f.Maintenance);
            f.Elevator=f.ElevatorRequested&&f.Site.Allowed;
            f.LiftReason=!f.ElevatorRequested?"使用离表货船":f.Elevator?"赤道缆线通过试验":f.Site.Obstacle+"，改由货船";
            // One sealed drum supplies thirty-two propellant measures. A
            // completely rejected convoy can therefore make a second run.
            f.Feed=f.InitialFeed=f.FeedLots*32;
            ForgeStage(f,ForgePhase.Installing,$"测定{f.BodyName}矿体 {f.Mine}，可采 {f.Ore} 份。{f.LiftReason}。",2);
            return;
        }
        f.Installed++;
        if(f.Installed==2)
        {
            int sections=f.Busy?128:4;
            for(int i=0;i<sections;i++)f.Sections.Add(new(i+1,i%f.Berths,Seconds,false));
        }
        if(f.Installed<4)
        {
            ForgeStage(f,ForgePhase.Installing,f.Installed switch
            {
                1=>"采掘臂和料仓锚定，待接通转运港。",
                2=>$"转运港接入 {f.Modules.Count} 个独立舱段，预检 {f.Berths} 个泊位。",
                _=>"集光翼、燃料罐和分离炉接好，开始安装船台。"
            },2);return;
        }
        int count=f.Busy?32:1;
        for(int i=1;i<=count;i++)f.Fleet.Add(new(i,new(f.Source,++_weatherBatch,OrbitalPart.OreCarrier),Seconds));
        ForgeStage(f,ForgePhase.Mining,$"船台验收，登记 {f.Hull.Code}。矿场轮班准备就绪。");
        if(f.Demand)IssueForgeOrders(f);
    }
}
