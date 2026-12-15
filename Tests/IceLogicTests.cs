using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void CheckIceBalances(World w)
    {
        var m=w.Ice!;
        var charges=w.GoodsBook.Where(e=>e.Lot==m.Order.Batch&&e.Reason.StartsWith("探冰",StringComparison.Ordinal)).ToArray();
        Check(m.Cost==m.Reserved+m.Loaded+m.Expended+m.AboardMother+m.FreeProbe+
            m.LandingAssembly+m.CapsuleFree+m.Wreckage&&
            -charges.Where(e=>e.Item!=Goods.Grain).Sum(e=>e.Delta)==m.Cost&&
            -charges.Where(e=>e.Item==Goods.Grain).Sum(e=>e.Delta)==m.Food&&
            charges.All(e=>e.Place==m.Source.Town&&e.Office==m.Owner),"探冰预留、装船、分离或残骸重复记账");
        Check(m.Deposit==m.Remaining+m.OnRover+m.InCapsule+m.Laboratory&&
            m.Remaining>=0&&m.OnRover>=0&&m.InCapsule>=0&&m.Laboratory>=0&&
            m.Deposit-m.Remaining<=m.Capacity&&(m.Researched==0)==(m.Laboratory==0)&&
            (m.Researched==0||m.Researched>m.Returned&&m.Returned>m.Docked&&m.Docked>m.SealedAt&&m.SealedAt>m.Sampled),
            "矿点、巡视车、舱、实验室质量或时序不符");
        Check(m.Generated==m.Draw+m.Curtailed+m.Battery&&m.Battery is >=0 and <=14&&
            m.FuelUsed<=m.Fuel&&m.LifeUsed<=m.Life&&m.ConsumedFood<=m.Food,"探冰电力或航程余量不符");
        if(m.Crew is {} crew)
        {
            var person=w.Person(crew.PersonId)!;
            Check(person.Alive&&person.Family==crew.Family&&person.Worker==crew.Worker&&
                person.Home==crew.Home&&person.Name==crew.Name&&person.Journey==0&&
                (crew.Returned>0||person.Kind<0&&w.Outpost!.Crew.All(p=>p.PersonId!=crew.PersonId||p.Returned>0)),
                "考察员重复上班或更换家庭");
        }
    }

    private static string IceLogic()
    {
        var start=World.IceStory();
        long zero=start.Seconds;
        var opening=start.Ice!;
        Check(start.Paused&&start.HasIce&&start.NextCommandId==1&&start.Outpost is {Level:3}&&
            opening.Phase==IcePhase.Planned&&opening.Start==zero&&opening.Reports.Count==0&&
            opening.Decisions.Count==2&&opening.Decisions.All(d=>d.Site==0)&&
            opening.Owner!=opening.Ally&&opening.Sites[0].Supply<opening.Sites[1].Supply,"普通世界未自主提案");
        var identities=new[]{opening.Mother,opening.Probe,opening.Lander,opening.Rover,opening.Capsule};
        Check(identities.Distinct().Count()==5&&identities.All(id=>id.Builder==opening.Source&&id.Serial==opening.Order.Batch),
            "子任务身份或来源不唯一");
        World Fork(params (IceControl Control,int Value)[] commands)
        {
            var branch=Timeline.Copy(start);
            foreach(var (control,value) in commands)branch.SetIce(control,value);
            return branch;
        }
        void At(World w,int day)=>w.RunTo(zero+day*Day);
        var normal=Fork();var m=normal.Ice!;
        int edges=0,coverage=0;
        while(!m.Finished&&normal.NextIceEvent<zero+240*Day)
        {
            Check(normal.NextIceEvent>normal.Seconds,"事件队列未前进");
            normal.RunTo(normal.NextIceEvent);edges++;
            CheckIceBalances(normal);
            Check(m.Coverage>=coverage&&m.Coverage<=12&&m.Coverage==m.Scans.Where(p=>p.Success)
                .Select(p=>p.Region).Distinct().Count(),"扫描重复或漏记足迹");
            coverage=m.Coverage;
            if(m.ScanCount==1&&m.Reports.Count==1)
            {
                string before=normal.Digest();
                foreach(int i in Enumerable.Range(0,12))
                {
                    _=normal.Regions(3)[i];_=m.OrbitAngle(normal.Seconds);_=m.RoverAt(normal.Seconds);
                    Check(m.KnownRegion(m.Owner,i,normal.Seconds)==null&&m.KnownRegion(m.Ally,i,normal.Seconds)==null,
                        "查看地图泄露未发送的足迹");
                }
                Check(before==normal.Digest(),"观察改变了知识或世界时钟");
            }
            if(m.Phase==IcePhase.Lab)Check(m.Laboratory==0&&m.InCapsule==4&&m.Researched==0,"实验室提前入账");
        }
        Check(m.Phase==IcePhase.Complete&&m.Cost==8&&m.Separated&&m.Deployed&&m.Sealed&&
            m.Laboratory==4&&m.Route.Count>5&&m.Route.Any(t=>Math.Abs(t.Point.Z)>3)&&m.RoverAt(normal.Seconds).X==2.8&&
            m.Scans.Any(p=>!p.Success&&p.Reason.Contains("遮"))&&m.Scans.Any(p=>p.Success&&p.Source==IceSource.Relay)&&
            m.Coverage is >1 and <12&&m.Coverage<m.Scans.Count(p=>p.Success)&&
            m.History.Select((entry,i)=>entry.Id==i+1&&entry.Previous==i).All(valid=>valid),"探冰航程、绕障、复扫或封存未闭合");
        Check(IceTerrain.Supported(0,0)&&!IceTerrain.Supported(6,0)&&!IceTerrain.Drivable(new(2.8,0),new(11,0))&&
            m.Route.Zip(m.Route.Skip(1)).All(pair=>IceTerrain.Drivable(pair.First.Point,pair.Second.Point)),"陡坡支撑或轮轨越界");
        Check(m.Reports.All(r=>r.Measured<r.Sent&&r.Sent<r.Due&&r.Received==r.Due&&r.Received<r.Decoded&&
            r.Decoded<r.Adopted&&r.Adopted<r.Expires&&r.Due-r.Sent==3*Day+World.TravelSeconds(r.Distance))&&
            m.Reports.Where(r=>r.Site==1).Select(r=>r.Error).Distinct().Count()>=4&&
            m.Decision(m.Owner).Site==1&&m.Decision(m.Ally).Site==0&&m.Known(m.Ally,1,normal.Seconds)==null&&
            m.Known(m.Owner,1,normal.Seconds) is {Source:IceSource.Core}&&
            Enumerable.Range(0,12).Count(i=>m.KnownRegion(m.Owner,i,normal.Seconds)!=null)==coverage,
            "传输、解译、采用顺序或知识隔离错误");
        var daily=Fork();
        while(daily.Seconds<normal.Seconds)daily.Step(Math.Min(Day,normal.Seconds-daily.Seconds));
        Check(daily.Digest()==normal.Digest()&&Timeline.Copy(normal).Digest()==normal.Digest(),"按日与事件航程重演不一致");

        var delay=Fork((IceControl.Relay,0));var held=delay.Ice!;
        delay.RunTo(normal.Seconds);
        Check(m.Scans.SequenceEqual(held.Scans)&&m.Route.SequenceEqual(held.Route)&&m.Laboratory==held.Laboratory&&
            m.Researched==held.Researched&&m.Cost==held.Cost&&held.Reports.All(r=>r.Attempts>0&&r.Sent==0)&&
            held.Decision(held.Owner).Site==0&&held.Known(held.Owner,1,delay.Seconds)==null,"关中继改变实际航程或提前改址");
        var expire=Timeline.Copy(delay);
        At(expire,302);
        Check(expire.Ice!.Reports.All(r=>r.Decoded==0&&r.Failure.Contains("有效期"))&&
            expire.NextIceEvent==long.MaxValue,"过期报告未说明失败原因或继续尝试");
        delay.SetIce(IceControl.Relay,1);
        delay.SetIce(IceControl.Share,1);
        delay.Step(12*Day);
        Check(held.Reports.Count==m.Reports.Count*2&&held.Reports.GroupBy(r=>(r.Id,r.Receiver)).All(g=>g.Count()==1)&&
            held.Reports.Where(r=>r.Receiver==held.Owner).All(r=>r.Attempts>1&&r.Decoded>r.Received)&&
            held.Reports.Where(r=>r.Receiver==held.Ally).All(r=>r.Sent>held.Reports.Single(p=>p.Id==r.Id&&p.Receiver==held.Owner).Decoded)&&
            held.Decision(held.Owner).Site==1&&held.Decision(held.Ally).Site==1&&
            Timeline.Copy(delay).Digest()==delay.Digest(),"补报、授权或去重失效");
        delay.SetIce(IceControl.Share,0);delay.SetIce(IceControl.Share,1);
        Check(held.Reports.Count==2*m.Reports.Count,"重新共享制造了第二份回执");
        At(delay,302);
        Check(held.Known(held.Owner,1,delay.Seconds)==null&&held.Decision(held.Owner).Site==0&&
            held.Decisions.Any(d=>d.Civ==held.Owner&&d.Site==1),"过期地图仍参与决策或历史被抹除");

        var retry=Fork();At(retry,85);
        var send=retry.Ice!.Reports[0];
        Check(send.InTransit,"未覆盖传输边界");
        retry.SetIce(IceControl.Relay,0);retry.RunTo(send.Due);
        Check(retry.Ice.Reports[0] is {Sent:0,Decoded:0,Received:0},"断联仍确认了在途回执");
        retry.SetIce(IceControl.Relay,1);retry.Step(8*Day);
        Check(retry.Ice.Reports[0] is {Attempts:2,Adopted:>0}&&retry.Ice.Reports.Count(r=>r.Id==send.Id)==1,
            "重试时生成新编号或多次解译");
        var dark=Fork((IceControl.Power,0));At(dark,84);
        Check(dark.Ice!.Coverage==0&&dark.Ice.Reports.Count==0&&dark.Ice.Scans.All(p=>!p.Success),"断电仍取得图件");
        dark.SetIce(IceControl.Power,1);At(dark,125);
        Check(dark.Ice.Coverage>0&&dark.Ice.Sampled>0,"复电未继续勘测");

        var cliff=Fork((IceControl.Landing,1));At(cliff,100);CheckIceBalances(cliff);
        Check(cliff.Ice is {Phase:IcePhase.Wreck,Wreckage:4,WreckedAt:>0,Landed:0,Deployed:false,Sampled:0}&&
            cliff.Ice.Route.Count==0,"陡坡迫降仍部署了车辆");
        var low=Fork((IceControl.Rover,1));At(low,130);CheckIceBalances(low);
        var flat=Fork((IceControl.Rover,2));At(flat,130);CheckIceBalances(flat);
        var sun=Fork((IceControl.Rover,3));At(sun,130);CheckIceBalances(sun);
        Check(low.Ice is {Sampled:0,Docked:>0}&&flat.Ice is {Phase:IcePhase.Stranded,Battery:0,Sampled:0}&&
            sun.Ice is {Generated:>14,Sampled:>0}&&sun.Ice.Sampled>m.Sampled,"低电返航、停驶或充电不符");

        var asteroid=Fork((IceControl.Mission,(int)IceKind.Sample));At(asteroid,215);CheckIceBalances(asteroid);
        Check(asteroid.Ice is {Target:5,Site:2,Laboratory:4,Researched:>0} a&&
            a.KnownRegion(a.Owner,0,asteroid.Seconds)==null&&a.Known(a.Owner,2,asteroid.Seconds)!=null&&
            a.Decision(a.Owner).Site==0&&Timeline.Copy(asteroid).Digest()==asteroid.Digest(),"小行星数据串入远汐或实物未返航");
        var crew=Fork((IceControl.Mission,(int)IceKind.Crew));var voyage=crew.Ice!;
        var pilot=start.Person(voyage.GuideId)!;
        At(crew,90);CheckIceBalances(crew);
        Check(voyage.Crew?.PersonId==pilot.Id&&voyage.Crew.Duty>voyage.Crew.Departed&&
            crew.Civilizations[voyage.Owner].Population==start.Civilizations[voyage.Owner].Population,"考察员身份或常住人口改变");
        At(crew,215);CheckIceBalances(crew);
        Check(voyage.Crew!.Returned==voyage.Returned&&voyage.Returned>voyage.ReturnWindow&&voyage.LifeUsed<voyage.Life&&
            voyage.Laboratory==2&&crew.Biographies.Count(e=>e.Person==pilot.Id&&e.Kind=="IceHome")==1&&
            crew.Person(pilot.Id)!.Family==pilot.Family&&Timeline.Copy(crew).Digest()==crew.Digest(),"交班与旧家谱不一致");
        At(crew,365);
        Check(!crew.WorkHistory.Any(r=>r.Person==pilot.Id&&r.Year==start.Year),"载人考察期间重复登记地面出勤");

        var fly=Fork((IceControl.Fuel,3));At(fly,120);CheckIceBalances(fly);
        var orbit=Fork((IceControl.Mission,1));At(orbit,120);CheckIceBalances(orbit);
        var window=Fork((IceControl.Window,10));At(window,7);
        Check(window.Ice is {Phase:IcePhase.Planned,Cost:0}&&window.Ice.Bids.Any(b=>b.Chosen&&b.Kind==null),"错过窗口仍预扣货物");
        At(window,17);
        var risk=Fork((IceControl.Risk,95));At(risk,2);CheckIceBalances(risk);
        var life=Fork((IceControl.Mission,4),(IceControl.Life,40));At(life,2);CheckIceBalances(life);
        Check(fly.Ice is {Kind:IceKind.Flyby,Coverage:1,Separated:false}&&fly.Ice.Reports.Single().Error==40&&
            orbit.Ice is {Kind:IceKind.Orbit,Separated:true,Released:0}&&window.Ice!.Launched==m.Launched+10*Day&&
            risk.Ice is {Phase:IcePhase.Cancelled,Cost:0}&&life.Ice is {Phase:IcePhase.Cancelled,Crew:null,Cost:0}&&
            risk.Ice.Reason.Contains("风险")&&life.Ice.Reason.Contains("维生")&&m.Bids.Count==6,"提案、飞越、等待和取消未按约束选择");
        var cancelled=Fork();At(cancelled,2);
        cancelled.SetStationModule(StationPart.Dock,false);At(cancelled,6);CheckIceBalances(cancelled);
        Check(cancelled.Ice is {Phase:IcePhase.Cancelled,Cost:0,Launched:0},"港口退出后未退回探冰专仓");
        return $"自然提案第 {start.Year} 年。逐事件 {edges} 次，覆盖 {coverage}/12，{m.Reports.Count} 份报告。"+
            $"关中继保留极辉，重试共享后两方均改荐冰穹。陡坡、断电、折返、失联、日照、飞越、环绕、窗口、风险、撤单与失效通过。"+
            $"远汐和灰帆各签收 4 克，考察员工号 {pilot.Worker} 归还 2 克，核对家谱、排班与重演。";
    }
}
