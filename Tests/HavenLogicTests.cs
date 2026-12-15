using Cosmos.Core;

namespace Cosmos.Tests;

internal static class HavenLogicTests
{
    private const long Day=World.DaySeconds,Year=World.YearSeconds;
    private static void Check(bool ok,string problem)
    {
        if(!ok)throw new InvalidOperationException("旋城 · "+problem);
    }

    private static void Audit(World w)
    {
        var h=w.Haven!;
        Check(w.NextHavenEvent>w.Seconds&&h.Sites.All(s=>s.Food>=0&&s.Parts>=0&&s.Ore>=0&&
            s.Food>=h.Traffic.Where(f=>f.Leg==HavenLeg.Reserved&&f.From==s.Id).Sum(f=>f.Food)&&
            s.Parts>=h.Traffic.Where(f=>f.Leg==HavenLeg.Reserved&&f.From==s.Id).Sum(f=>f.Parts)),"库存或预约超限");
        Check(h.ImportedFood+h.Harvest==h.FoodAccounted&&h.ImportedParts+h.LocalParts==h.PartsAccounted&&
            h.Consumed==h.People.Sum(p=>p.Meals)&&h.UsedParts==h.Installed+h.Repairs&&
            h.Generated==h.Draw+h.Battery+h.Curtailed&&h.Battery is >=0 and <=6,"材料、餐次或供电账不平");
        Check(h.Stock.Sum(l=>l.Units)==h.Parts&&h.Sites[1].UsedParts==h.Modules.Sum(m=>m.Units)+h.Maintenance.Sum(l=>l.Units),
            "旋城分批库存、建材或检修材料不平");
        Check(h.Traffic.Select(f=>f.Ship).Distinct().Count()==h.Active&&h.Active<=h.Ships.Count&&
            h.Traffic.Where(f=>f.Berth>=0).GroupBy(f=>(f.To,f.Berth)).All(g=>g.Count()==1)&&
            h.Traffic.Count(f=>f.Type==HavenTrip.Freight&&f.From==1)<=1,"船体、码头或共享货运航线被重复预约");
        Check(h.Departures+h.Births-h.Deaths-h.Returns==h.Present+h.InTransit&&
            h.TotalRiders==h.Present+h.InTransit&&h.People.Count(p=>p.Alive)==h.Sites.Sum(s=>s.Residents)&&
            h.Sites.All(s=>s.Population==h.People.Count(p=>p.Location==s.Id)&&s.Workers==h.People.Count(p=>p.OnDuty&&p.Location==s.Id))&&
            h.InTransit==h.Traffic.Count(f=>f.Person!=0&&f.Departed>0),"常住、在途、到港或出勤人口重复");
        Check(h.People.All(p=>w.Person(p.Id) is {} r&&r.Worker==p.Worker&&r.Name==p.Name&&r.Alive==p.Alive&&
            (!p.Alive||p.Location==0||r.Home==0&&r.Kind<0&&r.Position<0)&&
            (p.Location!=-1||h.Flight(p.Ticket) is {Active:true,Departed:>0} f&&f.Person==p.Id)),"地表居民与船舱成员不一致");
        Check(h.Modules.All(m=>m.Occupants<=m.Capacity&&m.Occupants==h.People.Count(p=>p.Location==1&&p.Module==m.Id)),
            "住户数超过有效床位或仍住在停用舱");
    }

    private static void AuditHistory(World w)
    {
        var h=w.Haven!;
        var issued=h.Stock.Concat(h.Maintenance).Concat(h.Modules.SelectMany(m=>m.Lots))
            .Concat(h.Flights.SelectMany(f=>f.Lots)).ToLookup(l=>l.Flight);
        Check(h.Flights.Where(t=>t.To==1&&t.Arrived>0).All(f=>issued[f.Id].Sum(l=>l.Units)==f.Parts)&&
            issued.All(g=>h.Flight(g.Key) is {To:1,Arrived:>0}),"同一批零件被重复签收、安装或外运");
        Check(h.Modules.All(m=>m.StartedAt<m.InstalledAt&&m.InstalledAt<m.OnlineAt&&m.Units==3&&
            m.Lots.All(l=>l.Units>0&&h.Flight(l.Flight) is {To:1,Arrived:>0} f&&f.Arrived<=m.StartedAt)),
            "无货开工、试运行前入住或覆盖了最初的建造日期");
        Check(h.Balances.All(row=>row.Opening+row.Departures+row.Births-row.Returns-row.Deaths==row.Present+row.InTransit)&&
            h.Balances.Sum(b=>b.Departures)==h.Departures&&h.Balances.Sum(b=>b.Births)==h.Births&&
            h.Balances.Sum(b=>b.Deaths)==h.Deaths&&h.Balances.Sum(b=>b.Returns)==h.Returns,"人口收支明细不平");
        var imports=w.GoodsBook.Where(e=>e.Reason.StartsWith("旋城专仓",StringComparison.Ordinal)).ToArray();
        Check(-imports.Where(e=>e.Item is Goods.Grain or Goods.Rations).Sum(e=>e.Delta)==h.ImportedFood&&
            -imports.Where(e=>e.Item is Goods.Boards or Goods.Tools or Goods.Carry).Sum(e=>e.Delta)==h.ImportedParts&&
            imports.All(e=>e.Place==h.Source.Town&&e.Office==h.Owner),"地表仓与旋城专仓交割不符");
        Check(h.Flights.Select(t=>t.Manifest.Batch).Distinct().Count()==h.Flights.Count&&
            h.Flights.All(t=>t.Arrived==0||t.Ordered<t.Departed&&t.Departed<t.Locked&&t.Locked<t.Arrived),"批号重复或未交接即签收");
        foreach(var group in h.Flights.GroupBy(t=>t.Vessel))
        {
            HavenFlight? prev=null;
            foreach(var f in group)
            {
                if(prev!=null)Check(prev.Manifest.Sortie+1==f.Manifest.Sortie&&prev.Since<=f.Ordered&&
                    (prev.Leg==HavenLeg.Cancelled?prev.From:prev.To)==f.From,"原船未到港就异地复飞");
                prev=f;
            }
        }
        Check(h.History.Select((e,i)=>e.Id==i+1&&e.Previous==i&&e.At<=w.Seconds).All(v=>v),"履历因果编号断裂");
    }

    private static void Routes(World w)
    {
        var h=w.Haven!;
        void Switch(HavenControl control,int value,HavenRoute route)
        {
            w.SetHaven(control,value);
            Check(h.Route==route&&h.Choices.Last().Candidates.Select(c=>c.Route).Distinct().Count()==7&&
                h.Choices.Last().Reason.Length>0,"路线条件未生效 "+route);
        }
        Switch(HavenControl.Freight,0,HavenRoute.Colony);
        Switch(HavenControl.Freight,1,HavenRoute.Habitat);
        Switch(HavenControl.Freight,9,HavenRoute.Automation);
        w.SetHaven(HavenControl.Freight,2);
        Switch(HavenControl.Prospect,1,HavenRoute.DeepSpace);
        w.SetHaven(HavenControl.Prospect,0);
        Switch(HavenControl.Protection,1,HavenRoute.Ecology);
        w.SetHaven(HavenControl.Protection,0);
        int beds=h.Capacity;
        Switch(HavenControl.Life,0,HavenRoute.Home);
        Check(h.Capacity<beds&&h.Modules[0].Occupants==0&&h.People.Where(p=>p.Location==1).All(p=>p.Module>=5),
            "维生舱停用没有降低容量或转移住户");
        w.SetHaven(HavenControl.Life,1);
        Switch(HavenControl.Power,0,HavenRoute.Energy);
        Check(!h.DockActive&&h.Capacity==0&&h.OnDuty==0,"断电后仍然开放床位和港口");
        w.SetHaven(HavenControl.Power,1);
        w.SetHaven(HavenControl.Water,0);w.RunTo(h.Review);
        Check(h.Sites[3] is {Role:HavenRole.Research,Lab:true,Farm:false,Research:>0},"失去水源仍然按农业产出");
        w.SetHaven(HavenControl.Water,1);w.RunTo(h.Review);
        Check(h.Sites[3] is {Role:HavenRole.Farm,Farm:true},"恢复水源未复产");
        Audit(w);
    }

    private static void Disruption(World w)
    {
        var h=w.Haven!;
        int opened=h.Parts;
        w.SetHaven(HavenControl.Parts,0);
        Check(h.Parts==opened&&h.DockActive&&!h.MaintenanceDue,"停发命令凭空清仓或立刻停工");
        w.RunTo(h.Start+1200*Day);
        var letter=h.Letters.Single();
        Check(letter.Sent==w.Seconds&&letter.Due>w.Seconds&&letter.Adopted==0&&h.Cooperation&&h.Parts<opened,"议案尚未投递即生效");
        w.RunTo(letter.Due);
        Check(h.Cooperation&&h.Letters.Single() is {Received:>0,Adopted:0},"收到议案跳过表决");
        w.Step(Day);
        Check(!h.Cooperation&&h.Letters.Single().Adopted==w.Seconds,"议案未按期表决");
        w.RunTo(h.Start+1380*Day);
        Check(h.ExpansionPaused&&!h.MaintenanceDue&&!h.Autonomous&&h.Letters.Last().Pact==HavenPact.Charter,"先暂停扩建，再等待自治");
        var agreement=h.Letters.Last();
        w.RunTo(agreement.Due+Day-1);Check(!h.Autonomous,"协定提前生效");w.Step(1);
        Check(h.Autonomous&&h.Id==w.Outpost!.Id&&h.Flights[0].Person==h.Founder,"自治换了港号或清除了历史");
        w.RunTo(h.Start+1560*Day);
        Check(h.MaintenanceDue&&h.Waiting>0&&!h.DockActive&&h.Modules[0].Stage==HavenStage.Sealed&&
            h.Flight(h.SuspendedFlight) is {Leg:HavenLeg.Cancelled,Parts:>0,Departed:0},"维修欠项未影响住户或找不到停航的零件运单");
        w.RunTo(h.Start+1740*Day);Audit(w);
        Check(h.Person(h.Mate) is {Home:3,Location:3}&&h.Person(h.Founder) is {Home:1,Location:1}&&
            h.Flights.Any(t=>t.Person==h.Mate&&t.Type==HavenTrip.Evacuate&&t.Arrived>0),"没有实际撤离船或家庭没有分居");
        w.RunTo(h.Start+9*Year);
        int due=h.Unrepaired;w.SetHaven(HavenControl.Parts,1);
        Check(due>0&&h.Unrepaired==due&&h.Autonomous,"复航时抹掉了欠修或自治状态");
        w.RunTo(h.Start+16*Year);Audit(w);AuditHistory(w);
        Check(h.Cooperation&&!h.Autonomous&&h.Unrepaired==0&&h.Level==6&&h.Modules[0].Repairs>0&&
            h.Letters.Last() is {Pact:HavenPact.Reconnect,Adopted:>0},"恢复供给后未逐件维修和重联");
        Check(w.Digest()==Timeline.Copy(w).Digest(),"断供修复与指令重演出现分歧");
    }

    public static string Run()
    {
        var w=World.HavenStory();var h=w.Haven!;
        var port=w.ResolvePort(h.Source)!;
        Check(h.Ships[0].Vessel==w.Forge!.Hull&&h.Id==w.Outpost!.Id&&w.Person(h.Founder)?.Home==port.Id&&
            h.Person(h.Founder) is {Location:0,Ticket:1}&&h.Flights[0].Leg==HavenLeg.Reserved,"没有从地表家人和原站、原船启程");
        w.Step(2*Day);Audit(w);
        Check(w.ResolvePort(h.Source)!.Population==port.Population-1&&h.InTransit==1&&h.Present==0&&
            h.Person(h.Founder) is {Home:0,Location:-1},"未扣除地表乘员或把登船当作入住");
        w.Step(6*Day);Audit(w);
        Check(h.Flights[0].Arrived==w.Seconds&&h.Person(h.Founder) is {Home:1,Location:1,Job:"温室安装"},"第一班没有交割到真实工位");
        bool shift=false;
        while(w.Seconds<h.Start+3*Year)
        {
            w.RunTo(Math.Min(h.Start+3*Year,w.NextHavenEvent));Audit(w);
            if(h.Person(h.Mate) is {Location:2,Home:1,OnDuty:true})shift=true;
        }
        Check(shift&&h.Level==6&&w.Outpost!.Level==6&&h.Modules.Select(m=>m.Style).Distinct().Count()>1&&
            h.Modules.All(m=>m.Active)&&h.Births==1&&h.Person(h.Child) is {Birthplace:1}&&w.ChildrenOf(h.Founder).Any(p=>p.Id==h.Child),
            "通勤、在轨出生、六级或旧舱造型缺失");
        Check(h.Requests.GroupBy(r=>r.At).Any(g=>g.Count()>=2&&g.Count(x=>x.Flight>0)==1)&&
            h.Requests.All(r=>r.Flight==0||h.Flight(r.Flight)!.Food<=r.Available),"两地未共用有限货源和运力");
        AuditHistory(w);
        Routes(Timeline.Copy(w));Disruption(Timeline.Copy(w));
        var lost=Timeline.Copy(w);var l=lost.Haven!;
        lost.SetHaven(HavenControl.Representation,1);lost.SetHaven(HavenControl.Supply,0);lost.RunTo(l.Start+1200*Day);
        lost.SetHaven(HavenControl.Signal,0);lost.RunTo(l.Start+1500*Day);
        Check(l.Letters.Single().Failure.Length>0&&l.Cooperation&&!l.Autonomous,"失联时采用了未送达的协议");
        lost.SetHaven(HavenControl.Signal,1);lost.RunTo(l.Start+2100*Day);
        Check(!l.Autonomous&&l.Letters.Last() is {Pact:HavenPact.Appeal,Adopted:>0},"有代表权的聚落未选择合作求援");
        Audit(lost);
        long origin=h.Start;
        w.RunTo(origin+46*Year);Audit(w);AuditHistory(w);
        Check(h.Births==2&&h.Person(h.Founder) is {Alive:false}&&h.Person(h.Grandchild) is {Home:2,Birthplace:1} grand&&
            h.Flight(grand.Ticket) is {From:1,To:2,Arrived:>0}&&w.Descendants(h.Founder).Any(p=>p.Id==h.Grandchild),
            "首代逝世后未能追到第三代及其矿湾船票");
        string digest=w.Digest();
        Check(digest==w.Digest()&&Timeline.Copy(w).Digest()==digest,"重复读取摘要改变状态或年界重演不一致");
        w.RunTo(origin+100*Year);Audit(w);AuditHistory(w);
        Check(h.History.Any(e=>e.Kind=="Relief")&&h.People.Any(p=>p.Alive&&p.OnDuty),"老工人退休后无实际接班人");
        return $"地表居民 {h.Founder} → 在轨孩子 {h.Child} → 碎银第三代 {h.Grandchild}，百年 {h.Flights.Count} 航次、{h.Births} 次出生、{h.Deaths} 次离世。七种条件、补给和信号中断、撤离、逐件维修与重联通过。";
    }
}
