namespace Cosmos.Core;

public sealed partial class World
{
    // A deliberately separate laboratory, never selected by the ordinary council.
    // The prescribed count includes broken panel frames and empty retired slots.
    public static World EmberStress(int count)
    {
        if(count is not (1 or 100 or 1000 or 10000))throw new ArgumentOutOfRangeException(nameof(count));
        var w=EmberStory();
        var p=w.Ember=new(w.Forge!,w.Haven!,w.Seconds,200,count*2+4)
        {
            Stress=true,Policy=1,Decision=1,Review=long.MaxValue,Ore=0,Maintenance=false,Shipping=false
        };
        p.Dock.Built=p.Start-4*YearSeconds;p.Dock.Charge=6;p.Dock.Pressure=100;p.DockCost=4;
        p.Dock.Batch=++w._weatherBatch;
        p.Depot.Add(new(p.Dock.Batch,p.Dock.Built,p.Owner,p.Source,4,"压力接收站",p.Dock.Id,0));
        for(int i=0;i<count;i++)
        {
            var c=new EmberCollector(i,p.Id+100+(++p.NextUnit),p.Slots,p.Start,p.Owner,p.Owner,++w._weatherBatch,p.Start-4*YearSeconds)
                {Built=p.Start-3*YearSeconds,Connected=p.Start-2*YearSeconds};
            p.Depot.Add(new(c.Batch,c.Started,p.Owner,p.Source,2,"压力预设",i,0));
            if(i%19==7)c.Failed=p.Start-YearSeconds;
            if(i%31==13){c.Failed=c.Retired=p.Start-YearSeconds;p.Waste+=2;}
            else p.Installed+=2;
            if(c.Online)p.Online++;
            p.Panels.Add(c);
        }
        w.EmberNote(p,"Stress",$"独立压力预设 · {count} 个轨位，{p.Online} 个正常。");
        w.TransferEmberPower(p);w.ScheduleEmber(p);
        w.RunTo(p.NextPower);
        return w;
    }
    private void MineEmber(EmberProgram p)
    {
        p.NextWorks=long.MaxValue;
        if(p.Extinct!=0||p.Ore<=0)return;
        p.NextWorks=Seconds+90*DaySeconds;
        if(!p.Shipping||!p.Dock.Online||p.Decision==4||p.Home==0||p.Stock>=68)return;
        // S4's refinery permits a first small batch. Delivered beam power
        // supplies additional cutting heads and greenhouse lamps, never fuel
        // credited from an unreceived transmission.
        int capacity=4+Math.Min(6,Lake!.Segments)+Math.Min(6,p.Output/1600);
        int amount=Math.Min(p.Ore,Math.Min(68-p.Stock,capacity));
        p.Ore-=amount;p.Stock+=amount;
        int batch=++_weatherBatch;
        p.Depot.Add(new(batch,Seconds,p.Owner,new(0,p.MineBody,0,p.Mine),amount,"开采",p.MineLayer,0));
        if(p.Extracted==amount||p.Ore==0)EmberNote(p,"Mine",$"{p.MineName}矿层 {p.MineLayer} 交付 {amount} 份金属，剩余 {p.Ore} 份。",p.MineLayer);
    }
    private void DispatchEmberBuilders(EmberProgram p)
    {
        if(p.Dock.Built==0||p.Stress)return;
        foreach(var b in p.Builders)
        {
            if(p.Extinct!=0)
            {
                if(b.Id!=0&&b.Retired==0)
                {
                    if(b.Leg==EmberLeg.Reserved)p.Reserved-=2;
                    b.Leg=EmberLeg.Failed;b.Retired=Seconds;b.Due=long.MaxValue;b.Remaining=0;
                    EmberNote(p,"Derelict",$"施工船 {b.Index+1} 封存，舱内保留 {b.Cargo} 份。",b.Id);
                }
                continue;
            }
            bool can=p.Shipping&&p.Dock.Online&&(!b.Repair||p.Maintenance);
            if(b.Active)
            {
                if(!can&&b.Remaining==0)
                {
                    b.HeldAt=Seconds;b.Remaining=Math.Max(1,b.Due-Seconds);b.Due=long.MaxValue;
                    EmberNote(p,"Hold",$"施工船 {b.Index+1} 暂停，保留轨位 {b.Target+1} 与批次 {b.Batch}。",b.Id);
                }
                else if(can&&b.Remaining!=0)
                {
                    b.Since+=Seconds-b.HeldAt;b.Due=Seconds+b.Remaining;b.Remaining=b.HeldAt=0;
                    EmberNote(p,"Resume",$"施工船 {b.Index+1} 从封存位置继续。",b.Id);
                }
                continue;
            }
            if(!p.Shipping||!p.Dock.Online||p.Decision is not (1 or 3)||!p.Maintenance)continue;
            if(p.Stock-p.Reserved<2||(p.Panels.Count>0&&p.Panels[0].Connected==0))continue;
            var failed=p.Panels.FirstOrDefault(c=>c.Failed!=0&&c.Retired==0&&c.Scrapped==0&&
                !p.Builders.Any(other=>other.Active&&other.Target==c.Index));
            if(failed==null&&p.Panels.Count>=p.Slots*4)continue;
            if(b.Id==0)
            {
                if(p.Stock-p.Reserved<4)continue;
                p.Stock-=2;p.Hulls+=2;b.Id=p.Id+10+b.Index;
                p.Depot.Add(new(++_weatherBatch,Seconds,p.Owner,p.Source,2,"施工船",b.Id,b.Id));
                EmberNote(p,"Builder",$"船坞用两份材料交付 {b.Index+1} 号施工船。",b.Id);
            }
            b.Batch=++_weatherBatch;b.Trips++;b.Repair=failed!=null;
            b.Ordered=Seconds;b.Loaded=b.Departed=b.Locked=b.Delivered=0;
            b.Target=failed?.Index??p.Panels.Count;b.Owner=p.Joint&&p.AllyStock>=2?p.Ally:p.Owner;
            if(b.Owner==p.Ally)p.AllyStock-=2;
            p.Reserved+=2;
            if(failed==null)
            {
                int id=p.Id+100+(++p.NextUnit);
                p.Panels.Add(new(b.Target,id,p.Slots,p.Start,b.Owner,p.Owner,b.Batch,Seconds));
                p.CollectorHash=null;
            }
            p.Depot.Add(new(b.Batch,Seconds,b.Owner,p.Source,2,b.Repair?"更换":"采集器",b.Target,b.Id));
            BuilderLeg(b,EmberLeg.Reserved,1);
            EmberNote(p,"Reserve",$"{b.Index+1} 号船独占批次 {b.Batch}，预留轨位 {b.Target+1}。",b.Id);
        }
    }
    private void BuilderLeg(EmberBuilder b,EmberLeg next,int days)
    {
        b.Since=Seconds;b.Leg=next;b.Due=days==0?long.MaxValue:Seconds+days*DaySeconds;
    }
    private void MoveEmberBuilder(EmberProgram p,EmberBuilder b)
    {
        var c=p.Panels[b.Target];
        switch(b.Leg)
        {
            case EmberLeg.Reserved:
                if(p.Reserved<2||p.Stock<2||b.Cargo!=0)throw new InvalidOperationException("同一采集器不能装船两次。");
                p.Reserved-=2;p.Stock-=2;b.Cargo=2;b.Loaded=Seconds;BuilderLeg(b,EmberLeg.Loading,1);break;
            case EmberLeg.Loading:b.Departed=Seconds;BuilderLeg(b,EmberLeg.Launch,1);break;
            case EmberLeg.Launch:BuilderLeg(b,EmberLeg.Cruise,9+c.Plane);break;
            case EmberLeg.Cruise:BuilderLeg(b,EmberLeg.Approach,2);break;
            case EmberLeg.Approach:b.Locked=Seconds;BuilderLeg(b,EmberLeg.Lock,1);break;
            case EmberLeg.Lock:BuilderLeg(b,EmberLeg.Unload,1);break;
            case EmberLeg.Unload:
                if(b.Cargo!=2)throw new InvalidOperationException("采集器没有对应的卸货批次。");
                if(b.Repair)
                {
                    int old=c.Id;long failed=c.Failed;
                    if(failed==0)throw new InvalidOperationException("更换对象仍在供电。");
                    c.Id=p.Id+100+(++p.NextUnit);
                    p.Work.Add(new(Seconds,b.Target,old,c.Id,b.Batch,b.Id,1,1)
                        {Owner=c.Owner,OriginalBatch=c.Batch,Built=c.Built,Failed=failed,Builder=c.Builder});
                    p.Installed-=2;p.Recovered++;p.Stock++;p.Waste++;
                    c.Owner=b.Owner;c.Builder=p.Owner;c.Batch=b.Batch;c.Started=Seconds;c.Failed=c.Connected=0;c.Repairs++;
                    if(p.FirstRepair==0)p.FirstRepair=Seconds;
                    EmberNote(p,"Replace",$"{old} 号退役，回收一份、损耗一份。新件 {c.Id} 号接替同一轨位。",c.Id);
                }
                b.Cargo=0;p.Installed+=2;c.Built=b.Delivered=Seconds;p.CollectorHash=null;
                BuilderLeg(b,EmberLeg.Assemble,5);break;
            case EmberLeg.Assemble:BuilderLeg(b,EmberLeg.Trial,2);break;
            case EmberLeg.Trial:
                c.Connected=Seconds;p.CollectorHash=null;c.ServiceDue=Seconds+(17+StyleOf(Seed,c.Id,1,14))*YearSeconds;
                p.NextService=Math.Min(p.NextService,c.ServiceDue);p.Online++;
                BuilderLeg(b,EmberLeg.Return,8);
                EmberNote(p,"Online",$"第 {c.Plane+1} 圈 · 轨位 {c.Index+1} 已并网。工作中 {p.Online} 台。",c.Id);break;
            case EmberLeg.Return:
                p.Orders.Add(new(b.Batch,c.Id,b.Target,b.Id,b.Owner,b.Trips,b.Ordered,b.Loaded,b.Departed,b.Locked,b.Delivered,c.Connected,Seconds));
                BuilderLeg(b,EmberLeg.Idle,0);b.Repair=false;break;
            default:throw new InvalidOperationException("施工船没有可推进的航段。");
        }
    }
    private void FailEmberPanels(EmberProgram p)
    {
        p.NextService=long.MaxValue;
        foreach(var c in p.Panels)
        {
            if(!c.Online)continue;
            if(c.ServiceDue<=Seconds)
            {
                c.Failed=Seconds;c.ServiceDue=long.MaxValue;p.Online--;p.CollectorHash=null;
                if(p.FirstFailure==0)p.FirstFailure=Seconds;
                EmberNote(p,"Failed",$"轨位 {c.Index+1} 驱动失灵，停止送电，板架仍在。",c.Id);
            }
            else p.NextService=Math.Min(p.NextService,c.ServiceDue);
        }
    }
    private void TransferEmberPower(EmberProgram p)
    {
        // Sample the actual longitude and latitude of each frame. Co-linear
        // collectors split one angular cell. A failed frame still casts shade.
        double direction=Bodies[p.Source.Planet].AngleAt(Seconds);
        var occupied=new HashSet<int>();
        int shadow=0,effective=0;
        foreach(var c in p.Panels)
        {
            if(c.Built==0||c.Retired!=0||c.Scrapped!=0)continue;
            double a=c.Angle(Seconds);
            double lat=Math.Sin(a)*Math.Sin(c.Inclination);
            double lon=Math.Atan2(Math.Sin(a)*Math.Cos(c.Inclination),Math.Cos(a));
            int cell=(int)Math.Round(lat*180)*4096+(int)Math.Round((lon+Math.PI)*160);
            if(!occupied.Add(cell))continue;
            if(c.Online)effective++;
            if(Math.Abs(lat)<.055&&Math.Cos(lon-direction)>.998)shadow+=c.Online?4:2;
        }
        int oldShade=p.Shade;
        p.Shade=Math.Min(28,shadow);
        int intercepted=(int)Math.Round(effective*100d*p.Light/1000*EffectiveLuminosity);
        int electricity=intercepted*6/10;
        int opening=p.Battery;
        int incoming=p.InTransit,loss=incoming/10;
        bool receive=p.Receiver&&p.Dock.Online;
        int usable=receive?incoming-loss:0;
        int rejected=incoming-loss-usable;
        int sent=receive?Math.Min(electricity+opening,effective*50):0;
        p.Battery=Math.Min(960,electricity+opening-sent);
        int dumped=opening+electricity-sent-p.Battery;
        int conversion=intercepted-electricity;
        p.InTransit=sent;p.Output=usable;p.Received+=usable;
        p.Grid.Add(new(Seconds,p.Light,(int)Math.Round(direction*1000),p.Shade,p.Panels.Count,p.Online,intercepted,conversion,
            opening,sent,p.Battery,dumped,incoming,loss,usable,rejected,conversion+dumped+loss+rejected));
        if(p.FirstPower==0&&usable>0)
        {
            p.FirstPower=Seconds;EmberNote(p,"Power",$"首束电能抵港，线路损耗 {loss} 份，可用于工业和温室的有 {usable} 份。",p.Dock.Id);
        }
        if(!p.Stress&&oldShade!=p.Shade)
        {
            // A forecast opened before this transit used the previous flux.
            // Drop its projected trips, keeping already committed work cuts.
            RefreshCold();
            InvalidateIndustry();
        }
        // Electrical silence does not remove a frame from its orbit. Keep
        // sampling directional shade while physical panels can still transit.
        bool dormant=p.Extinct!=0&&sent==0&&!p.Panels.Any(c=>c.Built!=0&&c.Retired==0&&c.Scrapped==0);
        p.NextPower=dormant?long.MaxValue:Seconds+30*DaySeconds;
    }
}
