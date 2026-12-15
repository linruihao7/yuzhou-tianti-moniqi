using Cosmos.Core;

namespace Cosmos.Tests;

internal static class ForgeLogicTests
{
    private const long Day=World.DaySeconds;
    private static void Check(bool ok,string problem)
    {
        if(!ok)throw new InvalidOperationException("锻星 · "+problem);
    }

    private static void Balance(World w)
    {
        var f=w.Forge!;
        Check(f.Deposit==f.Accounted&&f.Bin<=f.BinCapacity&&f.Ore>=0&&f.Pit is >=0 and <=4&&
            f.Excavation.Sum(s=>s.Extracted)==f.Extracted&&f.Excavation.Sum(s=>s.Spoil)==f.Spoil&&
            f.Cover+f.Spoil==f.InitialCover&&f.Spoil>=0&&f.Cover>=0,"采出、剥离或料仓不守恒");
        Check(f.Extracted==f.Batches.Sum(b=>b.Extracted)&&f.Batches.All(b=>b.Accounted==b.Extracted&&
            b.Mine==f.Mine&&b.Mass<=b.Requested&&b.Extracted<=b.Mass&&b.Extracted>=0&&
            b.Reserved>=0&&b.Reserved<=b.Mass)&&f.Stored+f.Reserved<=f.Capacity,"货批、矿权或仓位重复");
        Check(f.Transit==f.Ships.Sum(s=>s.Cargo)+f.LiftCargo&&
            f.Modules.Sum(m=>m.Received)==f.Batches.Where(b=>b.Delivered>0).Sum(b=>b.Extracted),"中转交接或签收不符");
        Check(f.Generated==f.Battery+f.Draw+f.Curtailed&&f.Battery>=0&&
            f.HeatOutput==f.Radiated+f.Heat&&f.Heat>=0,"电力或废热不平");
        Check(f.InitialFeed==f.Feed+f.Produced&&f.Tank+f.FuelUsed+f.Ships.Sum(s=>s.Fuel)==f.Produced&&
            f.Fills.All(v=>v.After-v.Before==v.TankBefore-v.TankAfter&&v.After>v.Before)&&
            f.Feed>=0&&f.Tank>=0&&f.Ships.All(s=>s.Fuel>=0),"制备、加注或航段耗油重复");
        Check(f.Ships.Select(s=>s.Vessel).Distinct().Count()==f.Ships.Count&&
            f.Ships.Where(s=>s.Active).GroupBy(s=>s.Batch).All(g=>g.Key>0&&g.Count()==1)&&
            f.Ships.Where(s=>s.Berth>=0).GroupBy(s=>s.Berth).All(g=>g.Key<f.Berths&&g.Count()==1),
            "同一船号同时在两地、重复占泊或运单冲突");
        Check(f.Cost==f.ConstructionReserve+f.LaunchCost+f.ConstructionTransit+f.AssemblyStore+
            f.InstalledKits+f.FuelStock&&f.Product==f.Pieces.Sum(p=>p.Mass)&&f.Pieces.All(p=>
                p.Hull==f.Hull&&f.Trace(p.Batch) is {Refined:>0} b&&b.Delivered<b.Refined&&
                b.Refined<p.At&&b.Mine==f.Mine),"建造物资不平或船籍丢失");
        Check(!f.Mining||f.Powered&&!f.Evacuated,"停电或封矿后仍采掘");
        Check(w.NextForgeEvent>w.Seconds,"模拟调度没有前进");
    }

    private static void Finish(World w)
    {
        var f=w.Forge!;
        for(int i=0;!f.Finished&&i<350&&w.NextForgeEvent<long.MaxValue;i++)
        {
            w.RunTo(w.NextForgeEvent);Balance(w);
        }
        Check(f.Finished&&f.Active==0&&f.Reserved==0&&f.Transit==0&&f.Descent==0&&
              f.History.Select((e,i)=>e.Id==i+1&&e.Previous==i&&e.At>=f.Start&&e.At<=w.Seconds).All(x=>x),
            $"任务未结清 {f.Scenario} {f.Phase} {f.Reason}");
    }

    public static string Run()
    {
        var initial=World.ForgeStory();
        long start=initial.Seconds;
        var opening=initial.Forge!;
        Check(initial is {Paused:true,HasForge:true,NextCommandId:1}&&initial.Ice is {Phase:IcePhase.Complete}&&
            initial.Outpost is {Level:3}&&initial.ForgeBids.Last() is {Approved:true,Demand:>0} bid&&bid.Score>bid.Wait&&
            opening.Phase==ForgePhase.Planned&&opening.Start==start&&opening.Cost==0&&opening.Ore==opening.Deposit,
            "普通世界未按真实需求提出工业计划");
        World Fork(ForgeScenario scenario=ForgeScenario.Ore)
        {
            var w=Timeline.Copy(initial);
            if(scenario!=ForgeScenario.Ore)w.SetForge(ForgeControl.Scenario,(int)scenario);
            return w;
        }
        void At(World w,int day){w.RunTo(start+day*Day);Balance(w);}
        var normal=Fork();var n=normal.Forge!;int mine=n.Mine;
        At(normal,19);
        Check(n.Bin==10&&n.Reserved==10&&n.Transit==0&&n.Stored==0&&n.Pit>0,"预约占仓前创造货物");
        At(normal,40);
        Check(n.Stored==10&&n.Transit==0&&n.Reserved==0&&n.Work==0,"锁定与签收次序错误");
        At(normal,44);
        Check(n.Metal==6&&n.Tailings==4&&n.Work==0&&n.Parts==0&&n.Ore==n.Deposit-10,"十份原料配方不符");
        Finish(normal);
        var hull=n.Pieces.Single(p=>p.Name=="船身");
        var batch=n.Trace(hull.Batch)!;
        Check(n is {Build:6,Phase:ForgePhase.Complete,Product:6,Ground:3}&&n.Hull==opening.Hull&&
            n.Pieces.Select(p=>p.Stage).SequenceEqual([1,2,3,4])&&n.Pieces.Last().At<n.TrialAt&&
            n.TrialAt<n.RegisteredAt&&n.RegisteredAt<=n.Batches.Last().Ordered&&n.Batches.Count==2&&
            batch.Mine==mine&&batch.Mined<=batch.Loaded&&batch.Loaded<batch.Arrived&&batch.Arrived<batch.Locked&&
            batch.Locked<batch.Delivered&&batch.Mass==10&&batch.Tailings==4&&batch.Installed==6,
            "船身未能按真实批次追到矿源，或试航前就接单");
        var movements=normal.GoodsBook.Where(e=>e.Reason.StartsWith("锻星",StringComparison.Ordinal)).ToArray();
        Check(-movements.Where(e=>e.Lot==n.Order.Batch).Sum(e=>e.Delta)==n.Cost&&
            movements.Where(e=>e.Item==Goods.Tools&&e.Lot==n.Batches.Last().Id).Sum(e=>e.Delta)==n.Ground&&
            movements.All(e=>e.Place==n.Source.Town&&e.Office==n.Owner),"地表工坊出库或实际签收不符");
        var direct=Fork();direct.RunTo(normal.Seconds);
        Check(normal.Digest()==direct.Digest(),"逐事件与跨段快进不同");

        var old=World.IceStory();old.Step(World.YearSeconds);
        Check(!old.HasForge&&old.Forge==null&&old.NextForgeEvent==long.MaxValue&&
            !old.CanSetForge(ForgeControl.Power,0),"旧规则误入工业提案");
        var low=Fork(ForgeScenario.Depleted);var d=low.Forge!;
        At(low,15);
        Check(d.Batches.Select(b=>b.Requested).SequenceEqual([8,8])&&d.Batches.Select(b=>b.Mass).SequenceEqual([8,2])&&
            d.Excavation.Select(s=>s.Rig).Distinct().Count()==2,"同班争采超出尾脉余量");
        Finish(low);
        Check(d is {Evacuated:true,Phase:ForgePhase.Exhausted,Ore:0,Extracted:10,Build:3,Pit:4}&&
            d.ClosedAt>0&&d.Active==0&&d.Product==5&&d.Tailings==5&&d.RegisteredAt==0,
            "耗尽后未撤场或凭空补足成船");
        var stop=Fork();At(stop,16);var f=stop.Forge!;
        int amount=f.Extracted,pit=f.Pit;
        stop.SetForge(ForgeControl.Power,0);At(stop,22);
        Check(f.Extracted==amount&&f.Pit==pit&&!f.Powered&&!f.Mining,"停电仍开采");
        stop.Step(Day/3);stop.SetForge(ForgeControl.Power,1);Finish(stop);
        Check(f.Ground==3&&Timeline.Copy(stop).Digest()==stop.Digest(),"非整日复电后错过全部窗口");
        var furnace=Fork();At(furnace,42);f=furnace.Forge!;
        int steps=f.Batches[0].SmeltSteps;
        furnace.SetForge(ForgeControl.Power,0);At(furnace,52);
        Check(f.Work==10&&f.Metal==0&&f.Tailings==0&&f.Batches[0].SmeltSteps==steps,"断电遗失在制品");
        furnace.SetForge(ForgeControl.Power,1);Finish(furnace);
        Check(f.Batches[0] is {Tailings:4,Installed:6},"重启二次扣矿或重复产出");
        var dark=Fork();At(dark,16);f=dark.Forge!;int charged=f.Battery;
        dark.SetForge(ForgeControl.Eclipse,1);At(dark,17);
        Check(f.Powered&&f.Battery<charged,"食期未先使用储电");
        At(dark,25);
        Check(!f.Powered&&f.Battery==0&&f.Modules.All(m=>!m.Active),"储能耗尽后未停工");
        dark.SetForge(ForgeControl.Eclipse,0);Finish(dark);
        var dry=Fork();dry.SetForge(ForgeControl.Fuel,0);At(dry,30);
        Check(dry.Forge is {Tank:0,Active:0,Bin:10,FuelUsed:0},"未制备燃料即离港");
        dry.SetForge(ForgeControl.Fuel,1);Finish(dry);
        Check(dry.Forge!.Batches[0].Loaded>start+30*Day,"缺油没有改期");

        var locked=Fork();At(locked,38);f=locked.Forge!;
        locked.Step(Day/3);var craft=f.Ships[0];double progress=craft.Progress(locked.Seconds);
        locked.SetForge(ForgeControl.Power,0);At(locked,46);
        Check(craft.Cargo==10&&craft.Leg==ForgeLeg.Unload&&craft.Progress(locked.Seconds)==progress&&
            f.Stored==0,"断电时卸货动作没有冻结");
        locked.SetForge(ForgeControl.Power,1);Finish(locked);
        Check(Timeline.Copy(locked).Digest()==locked.Digest(),"非整日停卸重演漂移");
        var paused=Fork();At(paused,38);paused.Step(Day/3);
        var alongside=paused.Forge!.Ships[0];
        paused.SetForge(ForgeControl.Warehouse,0);At(paused,43);
        Check(alongside.Progress(paused.Seconds)==progress&&alongside.Cargo==10,"闭仓期间卸货动作漂移");
        paused.SetForge(ForgeControl.Warehouse,1);Finish(paused);
        var stalled=Fork();At(stalled,47);f=stalled.Forge!;
        stalled.SetForge(ForgeControl.Engine,0);At(stalled,78);
        Check(f.Build==2&&f.Parts==3&&f.TrialAt==0&&f.Phase==ForgePhase.Hull,"缺动力接口仍离坞");
        stalled.SetForge(ForgeControl.Engine,1);Finish(stalled);

        var cancelled=Fork();At(cancelled,19);cancelled.SetForge(ForgeControl.Demand,0);Finish(cancelled);
        Check(cancelled.Forge is {Reserved:0,Active:0,Bin:10,Phase:ForgePhase.Cancelled},"撤单未归还仓位或丢失原矿");
        var once=Fork();At(once,24);once.SetForge(ForgeControl.Demand,0);Finish(once);f=once.Forge!;
        int trips=f.Ships[0].Trips;once.Step(90*Day);
        Check(trips==1&&f.Ships[0].Trips==trips&&f.Ships[0].Leg==ForgeLeg.Idle&&f.Fills.Count==1&&
            f.Batches.Count==1&&f.Build==6&&f.Ground==0,"已停单仍有装饰航次");
        var dock=Fork();At(dock,15);dock.SetForge(ForgeControl.Maintenance,1);At(dock,30);f=dock.Forge!;
        Check(f.Ships[0].Leg==ForgeLeg.Service&&f.Bin==10&&f.Active==0&&f.Batches[0].Owner==f.Owner,"进坞后重复派船");
        dock.SetForge(ForgeControl.Maintenance,0);Finish(dock);
        Check(f.Ships[0] is {Trips:2,Repairs:1},"修复后未按积压需求复用原船");
        var full=Fork();At(full,30);full.SetForge(ForgeControl.Warehouse,0);At(full,41);f=full.Forge!;
        Check(f.Queue==1&&f.Transit==10&&f.Stored==0&&f.Reserved==10,"满仓仍卸货");
        At(full,55);
        Check(f.Ships[0] is {Leg:ForgeLeg.Return,Cargo:10}&&f.Reserved==0,"拒收超时后未带货返运");
        full.SetForge(ForgeControl.Warehouse,1);Finish(full);
        Check(f.Batches[0] is {Returns:1,Installed:6}&&f.Ships[0].Trips==3&&f.FuelUsed==12&&
            f.Fills.Count==3,"返航货丢失或重复耗油");

        var silver=Fork(ForgeScenario.Silver);At(silver,15);silver.SetForge(ForgeControl.Shipping,0);
        At(silver,38);f=silver.Forge!;
        Check(f.Bin==10&&f.Active==0&&f.Extracted==10&&!f.Mining,"碎银停航没有积压或矿臂未停机");
        silver.SetForge(ForgeControl.Shipping,1);
        while(f.Platform==0&&silver.NextForgeEvent<start+80*Day)silver.RunTo(silver.NextForgeEvent);
        Balance(silver);
        Check(f.Platform==10&&f.Transit==0&&f.Ships[0].Cargo==0&&f.Ships[0].Leg==ForgeLeg.Transfer,
            "碎银近轨台与船舱重复持货");
        Finish(silver);
        var lunar=f.Trace(f.Pieces.Single(x=>x.Stage==2).Batch)!;
        Check(lunar.Mine==401&&lunar.Window<=lunar.Loaded&&lunar.Loaded<lunar.Transferred&&
            lunar.Transferred<lunar.Delivered&&lunar.Installed==6,"无法由船身追到碎银");
        var lift=Fork(ForgeScenario.Elevator);At(lift,21);f=lift.Forge!;
        Check(f.Elevator&&f.LiftCargo==10&&f.Climber==.5,"适建矿场没有实载电梯");
        lift.SetForge(ForgeControl.Power,0);At(lift,31);
        Check(f.LiftCargo==10&&f.Climber==.5&&f.Platform==0,"停电时缆上货物跳转");
        lift.SetForge(ForgeControl.Power,1);Finish(lift);
        var site=f.Site;
        Check(site.Allowed&&!(site with {RotationHours=100}).Allowed&&!(site with {Equatorial=false}).Allowed&&
            !(site with {CableKits=1}).Allowed&&!(site with {Maintained=false}).Allowed,"适建筛选未覆盖全部条件");
        var reject=Fork();reject.SetForge(ForgeControl.Elevator,1);Finish(reject);
        Check(reject.Forge is {Elevator:false,Build:6}&&reject.Forge.LiftReason.Contains("货船"),"不适建天体没有改走货船");

        var busy=Fork(ForgeScenario.Busy);At(busy,44);f=busy.Forge!;
        Check(f is {Active:32,Berths:8,Queue:24}&&f.Ships.Count(s=>s.Leg==ForgeLeg.Unload)==8&&
            f.Modules.Select(m=>m.Id).Distinct().Count()==128,"繁忙港泊位规模、排队或舱段不足");
        busy.SetForge(ForgeControl.Demand,0);Finish(busy);
        Check(f.Modules.All(m=>m.Batch>0&&m.Received>0)&&f.Modules.GroupBy(m=>m.Batch).All(g=>g.Count()==4&&
            g.Sum(m=>m.Received)==f.Trace(g.Key)!.Mass)&&f.Ships.All(s=>s.Trips==1&&s.Leg==ForgeLeg.Idle)&&
            f.Fills.Count==32&&f.Queue==0&&f.Active==0,"繁忙港没有按真实班次逐舱签收或未清空");
        Check(Timeline.Copy(busy).Digest()==busy.Digest(),"繁忙港重演漂移");
        var repeat=Fork(ForgeScenario.Busy);var fleet=repeat.Forge!;
        int denied=0;
        for(int day=0;day<220&&denied<2;day++)
        {
            repeat.RunTo(start+day*Day+Day/3);Balance(repeat);
            if(fleet.Warehouse&&fleet.Ships.All(s=>s.Leg==ForgeLeg.Cruise)&&fleet.Active==32)
                repeat.SetForge(ForgeControl.Warehouse,0);
            else if(!fleet.Warehouse&&fleet.Ships.All(s=>s.Leg==ForgeLeg.Return&&s.Cargo>0))
            {
                repeat.SetForge(ForgeControl.Warehouse,1);
                denied++;
            }
        }
        Check(denied==2&&fleet.FuelUsed==256,"两次整队拒收没有按航段耗油");
        repeat.SetForge(ForgeControl.Shipping,0);repeat.Step(30*Day);Balance(repeat);
        Check(fleet.Bin==320&&fleet.IncomingDrums==0&&fleet.ExtraDrums==0&&fleet.Active==0,
            "停航或船未返港就扣除了额外材料");
        repeat.SetForge(ForgeControl.Shipping,1);
        for(int i=0;i<10&&fleet.IncomingDrums==0&&repeat.NextForgeEvent<long.MaxValue;i++)
            repeat.RunTo(repeat.NextForgeEvent);
        Balance(repeat);
        Check(fleet.IncomingDrums==4&&fleet.Kits==48&&fleet.InitialFeed==256&&
              fleet.ConstructionTransit==4&&fleet.FeedDue==repeat.Seconds+4*Day&&
              -repeat.GoodsBook.Where(e=>e.Lot==fleet.FeedManifest&&e.Reason=="锻星补充原料").Sum(e=>e.Delta)==4,
            "紧急补料没有地表凭证或与安装套件重复");
        var pending=Timeline.Copy(repeat);
        Finish(repeat);pending.RunTo(repeat.Seconds);
        Check(repeat.Digest()==pending.Digest()&&fleet.IncomingDrums==0&&fleet.FuelUsed==384&&
            fleet.ExtraDrums==4&&fleet.InitialFeed==384&&fleet.Modules.Sum(s=>s.Received)==320&&
            fleet.Ships.All(s=>s.Trips==3&&s.Fuel==0),"重派重复加注、补料、入库或复用已消耗燃料");
        return $"第 {initial.Year} 年自发立项。货批 {batch.Id} 由矿体 {batch.Mine} 提供，10 份分离为 6 份船材和 4 份尾料。"+
            $"尾脉两单各 8 份，实采 {d.Extracted} 份，船台缺件停工。碎银中转、电梯、断电、停航、返运、复修和撤单通过。"+
            $"繁忙港 32 船、8 泊位、24 候泊、{f.Modules.Count} 个舱段逐舱签收，停单后在途 {f.Active}。"+
            $"另线全队两次拒收后补入 {fleet.ExtraDrums} 桶，共 {fleet.Fills.Count} 次加注，消耗 {fleet.FuelUsed} 份燃料。";
    }
}
