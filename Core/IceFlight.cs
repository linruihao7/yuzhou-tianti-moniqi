namespace Cosmos.Core;

public sealed partial class World
{
    // A return craft reserves one hold (4 g). A life-support bundle occupies
    // two grams of the specimen allowance on a crewed flight.
    private const int IceMinimumLife=215;
    private const int IceReturnOffset=40;
    private void ReviewIce(IceMission m)
    {
        var city=ResolvePort(m.Source);
        var bin=Inventory(m.Source.Town);
        int available=bin?.Available??0;
        long opens=m.Start+(1+m.Window)*DaySeconds;
        bool waiting=Seconds<opens;
        IceKind request=m.Kind;
        int first=m.Offers.Count;
        m.Offers.Add(new(Seconds,null,m.Target,0,0,55,false,waiting?"等待发射窗口":"维持现状"));
        foreach(var kind in Enum.GetValues<IceKind>())
        {
            (int fuel,int cost,int benefit)=kind switch
            {
                IceKind.Flyby=>(2,4,32), IceKind.Orbit=>(5,6,53), IceKind.Landing=>(9,8,77),
                IceKind.Sample=>(10,9,65),_=>(12,10,70)
            };
            int target=kind==IceKind.Sample?5:m.Target;
            string reason=city is not {Active:true}||city.CivId!=m.Owner?"原港已关闭":
                m.Risk>=80?"航路风险过高，取消任务":
                kind==IceKind.Crew&&m.Life<IceMinimumLife?"维生余量不足，载人任务取消":
                kind==IceKind.Crew&&m.GuideId==0?"没有可交班的考察员":
                fuel>m.Fuel?"推进剂不足":waiting?"等待发射窗口":
                Outpost is not {Level:3} station||!station.Part(StationPart.Dock).Active||station.Supply==StationSupply.Stopped?
                    "等待合港站恢复服务":StationObstacle(city,cost,kind==IceKind.Crew?2:0);
            if(reason.Length==0&&kind!=request&&kind!=IceKind.Flyby)
                reason="另项提案，保留当前航线承诺";
            if(reason.Length==0&&request==IceKind.Crew&&m.Life<IceMinimumLife)
                reason="载人保障未落实，暂停该航线";
            int preference=kind==request?75:0;
            int score=3*52+2*benefit+preference+12-2*(cost*100/Math.Max(cost,available))-2*fuel-m.Risk;
            m.Offers.Add(new(Seconds,kind,target,fuel,cost,score,false,reason));
        }
        var chosen=m.Offers.Skip(first).Where(b=>!b.Kind.HasValue||b.Reason.Length==0)
            .OrderByDescending(b=>b.Score).ThenBy(b=>b.Kind).First();
        string why=chosen.Kind==request?IceName(request)+"通过，已计入返航、维护和补给。":
            chosen.Kind==IceKind.Flyby?"原方案保障不足，改用飞越。":waiting?"等待发射窗口":
            m.Offers.Last(b=>b.Kind==request).Reason;
        m.Offers[m.Offers.IndexOf(chosen)]=chosen with{Chosen=true,Reason=why};
        if(!chosen.Kind.HasValue)
        {
            if(waiting)
            {
                m.Since=Seconds;m.Due=opens;
                IceNote(m,"尚未到达窗口，保留提案，不预扣货物。");
                return;
            }
            var failed=m.Offers.Last(b=>b.Kind==request);
            IceStage(m,IcePhase.Cancelled,0,failed.Reason.Length>0?failed.Reason:"维持现状，保留母港储备。");
            return;
        }
        if(chosen.Kind==IceKind.Crew)
        {
            if(Person(m.GuideId) is not {Alive:true,Kind:<0,Journey:0} crew||crew.Home!=m.Source.Town)
            {
                IceStage(m,IcePhase.Cancelled,0,"没有可交班的考察员，取消载人任务。");
                return;
            }
            m.Crew=new(crew.Id,crew.Worker,crew.Family,crew.Name,crew.Home);
            m.Food=2;
            Memo(crew,"IceReady","从母港领受考察任务，登记返航与交班席位",at:Seconds);
        }
        m.Kind=chosen.Kind.Value;
        m.Cost=chosen.Cost;
        m.Carry=Math.Min(m.Cost,bin!.Carry);
        m.Boards=Math.Min(m.Cost-m.Carry,bin.Boards);
        TransferIce(m,-1);
        IceStage(m,IcePhase.Reserved,2,$"{why}专仓预留 {m.Cost} 份材料和 {m.Food} 份粮。");
    }

    private void TransferIce(IceMission m,int sign)
    {
        string reason=sign<0?"探冰专仓预留":"探冰撤单归仓";
        void Move(Goods kind,int amount)=>MoveGoods(m.Source.Town,kind,amount*sign,reason,lot:m.Order.Batch);
        Move(Goods.Carry,m.Carry);
        Move(Goods.Boards,m.Boards);
        Move(Goods.Tools,m.Tools);
        Move(Goods.Grain,m.Food);
        PublishCapital(m.Owner);
    }

    private void LaunchIce(IceMission m)
    {
        var port=ResolvePort(m.Source);
        if(port is not {Active:true}||port.CivId!=m.Owner||Outpost is not {Level:3} s||s.Supply==StationSupply.Stopped||
           !GroundStationReady(port)||!s.Part(StationPart.Dock).Active||SolarStorm||
           PassageClosed(port.CivId,port.RegionId,4)||FrozenEra(m.Owner))
        {
            TransferIce(m,1);
            if(m.Crew is {} cancelled)m.Crew=cancelled with{Returned=Seconds};
            m.Cost=m.Carry=m.Boards=m.Food=0;
            IceStage(m,IcePhase.Cancelled,0,"港口或转运中断，取消发射并退回专仓。");
            return;
        }
        if(m.Crew is {} c)
        {
            m.Crew=c with{Departed=Seconds};
            Memo(Person(c.PersonId)!,"IceDepart","从母城出发，随母船前往远汐考察",at:Seconds);
        }
        m.Launched=Seconds;
        m.FuelUsed=2;
        // Lock the length of the transfer at departure, independently of chart scale.
        long days=56+(int)Math.Ceiling(IceDistance(m)*8);
        m.FlightSeconds=days*DaySeconds;
        IceStage(m,IcePhase.Outbound,days,$"母船离港，飞往{m.TargetName}。预计 {days} 天后抵近。");
    }

    private double IceDistance(IceMission m)
    {
        var home=Position(m.Source.Planet);
        var destination=m.TargetPosition(Seconds);
        return Math.Sqrt(Math.Pow(destination.X-home.X,2)+Math.Pow(destination.Y-home.Y,2));
    }

    private void AdvanceIceFlight(IceMission m)
    {
        if(m.Crew is {Departed:>0,Returned:0} c)
            m.LifeUsed=(int)((Seconds-c.Departed)/DaySeconds);
        switch(m.Phase)
        {
            case IcePhase.Planned:ReviewIce(m);break;
            case IcePhase.Reserved:
                IceStage(m,IcePhase.Loading,2,"工坊封装货批，转运车将母船和子器送到发射场。");
                break;
            case IcePhase.Loading:LaunchIce(m);break;
            case IcePhase.Outbound:
                m.Arrived=Seconds;
                if(m.Kind==IceKind.Flyby)
                {
                    ScanIce(m,0);
                    IceStage(m,IcePhase.Complete,0,"飞越完成，只保存粗略观测，不进入捕获轨道。");
                    break;
                }
                m.FuelUsed+=3;
                if(m.Crew is {} explorer)
                {
                    m.Crew=explorer with{Duty=Seconds};
                    Memo(Person(explorer.PersonId)!,"IceDuty","抵达远汐，接替自动班组校准仪器并监看巡视",at:Seconds);
                }
                IceStage(m,IcePhase.Capture,1,"母船减速捕获，打开探测器支架。");
                break;
            case IcePhase.Capture:
                m.Split=Seconds;
                IceStage(m,IcePhase.Mapping,1,"探测器离架，独立测绘下一个足迹。",m.Probe);
                break;
            case IcePhase.Mapping:
                ScanIce(m,++m.ScanCount);
                if(m.ScanCount<10){m.Since=Seconds;m.Due=Seconds+DaySeconds;break;}
                if(m.Kind==IceKind.Orbit)
                    IceStage(m,IcePhase.Complete,0,"环绕观测完成，探测器留轨。",m.Probe);
                else if(!m.Scans.Any(p=>p.Site==m.Site&&p.Success))
                    WaitIceReturn(m,"没有可用的目标区测绘，放弃下降。");
                else
                {
                    m.Released=Seconds;
                    IceStage(m,IcePhase.Release,1,"着陆器携巡视车和空采样舱离架。",m.Lander);
                }
                break;
            case IcePhase.Release:
                m.FuelUsed++;
                IceStage(m,IcePhase.Descent,2,m.Landing==1?"保持陡坡走廊，支脚预计无法同时受力。":
                    "四足复核排除陡坡，转向山脊西侧平缓落点。",m.Lander);
                break;
            case IcePhase.Descent:
                if(!IceTerrain.Supported(m.LandingX,0))
                {
                    m.WreckedAt=Seconds;
                    if(m.Crew!=null)WaitIceReturn(m,"着陆器在陡坡损毁，母船撤回考察员。");
                    else IceStage(m,IcePhase.Wreck,0,"陡坡无法支撑四足，着陆器损毁。巡视车和采样舱未能部署。",m.Lander);
                    break;
                }
                m.Landed=Seconds;
                SurveyIcePoint(m,IceSource.Lander);
                IceStage(m,IcePhase.Landed,1,"四足均已承重，开启舱门，等待放车。",m.Lander);
                break;
            case IcePhase.Landed:DeployIceRover(m);break;
            case IcePhase.Deploy:
            case IcePhase.Traverse:
            case IcePhase.Sampling:
            case IcePhase.Retrace:DriveIceRover(m);break;
            case IcePhase.Unload:
                if(m.OnRover>0)
                {
                    m.InCapsule=m.OnRover;m.OnRover=0;m.SealedAt=Seconds;
                }
                m.FuelUsed++;
                IceStage(m,IcePhase.Ascent,2,m.Sealed?$"封存 {m.InCapsule} 克样品，采样舱离开地面。":
                    "空舱升空，未从矿点扣减样品。",m.Capsule);
                break;
            case IcePhase.Ascent:IceStage(m,IcePhase.Dock,1,"采样舱与母船对准，等待锁定。",m.Capsule);break;
            case IcePhase.Dock:
                m.Docked=Seconds;
                WaitIceReturn(m,"采样舱已锁定，等待返航窗口。");
                break;
            case IcePhase.ReturnWindow:
                m.FuelUsed+=m.Kind switch {IceKind.Crew=>5,IceKind.Sample=>3,_=>2};
                IceStage(m,IcePhase.Returning,m.FlightSeconds/DaySeconds,"窗口开启，母船踏上归途。");
                break;
            case IcePhase.Returning:
                m.Returned=Seconds;
                if(m.Crew is {} crew)
                {
                    m.Crew=crew with{Returned=Seconds};
                    Memo(Person(crew.PersonId)!,"IceHome","返回母城，交还考察席位，沿用原工号与家庭",at:Seconds);
                }
                IceStage(m,IcePhase.Lab,2,"母船归港，交接封存舱。实验室签收前不能研究实物。");
                break;
            case IcePhase.Lab:
                var port=ResolvePort(m.Source);
                if(m.InCapsule>0&&(port is not {Active:true}||port.CivId!=m.Owner||!GroundStationReady(port)))
                {
                    if(Seconds-m.Returned>=30*DaySeconds)
                        IceStage(m,IcePhase.Complete,0,"原实验室长期停用，实物留封存舱，未计入研究。");
                    else IceStage(m,IcePhase.Lab,4,"原实验室未就绪，实物留封存舱。");
                    break;
                }
                if(m.InCapsule>0)
                {
                    m.Laboratory=m.InCapsule;m.InCapsule=0;m.Researched=Seconds;
                }
                IceStage(m,IcePhase.Complete,0,m.Laboratory>0?$"母城实验室签收 {m.Laboratory} 克实样，开始实物研究。":
                    "母船交班完毕，没有实物入库。");
                break;
        }
    }

    private void WaitIceReturn(IceMission m,string reason)
    {
        m.ReturnWindow=m.Arrived+IceReturnOffset*DaySeconds;
        while(m.ReturnWindow<=Seconds)m.ReturnWindow+=4*DaySeconds;
        IceStage(m,IcePhase.ReturnWindow,(m.ReturnWindow-Seconds)/DaySeconds,reason);
    }
}
