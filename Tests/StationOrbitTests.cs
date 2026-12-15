using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void StationBalance(World w)
    {
        var s=w.Outpost!;
        var shipping=s.Trips.Where(t=>t.Active&&t.Delivered==0).ToArray();
        int inTransit=shipping.Sum(t=>t.Units);
        var debits=w.GoodsBook.Where(e=>e.Reason.StartsWith("合港",StringComparison.Ordinal)).ToArray();
        Check(s.Cost==s.Installed+s.Stored+s.Spares+s.UsedParts+inTransit&&
              s.FoodCost==s.Food+s.Consumed+shipping.Sum(t=>t.Food)&&
              -debits.Where(e=>e.Item!=Goods.Grain).Sum(e=>e.Delta)==s.Cost&&
              -debits.Where(e=>e.Item==Goods.Grain).Sum(e=>e.Delta)==s.FoodCost&&
              -debits.Where(e=>e.Place==s.Source.Town&&e.Item!=Goods.Grain).Sum(e=>e.Delta)==s.OwnerPaid&&
              -debits.Where(e=>e.Place==s.Partner.Town&&e.Item!=Goods.Grain).Sum(e=>e.Delta)==s.PartnerPaid,
              $"站、船、地面物粮账不平 {w.Seconds}");
        Check(s.Generated==s.UsedPower+s.Battery+s.Curtailed&&s.Heat==s.Power&&s.Power<=10&&
              s.Trips.All(t=>t.Cargo<=4&&t.Reserved<=4&&(t.Delivered==0||t.Delivered>t.LockedAt&&t.LockedAt>t.Launched))&&
              s.Trips.Where(t=>t.Berth>=0).GroupBy(t=>t.Berth).All(g=>g.Count()==1)&&
              s.Trips.Where(t=>t.Active).GroupBy(t=>t.Vessel).All(g=>g.Count()==1)&&
              s.Modules.Count(m=>m.Due!=long.MaxValue)<=1&&s.Modules.All(m=>!m.Active||m.OnlineAt>m.InstalledAt&&m.Installed),
              $"能源、负载、试运行或泊位相冲 {w.Seconds}");
        Check(s.InTransit==s.Trips.Sum(t=>t.Aboard)&&s.Crew.Where(p=>p.Returned==0)
              .All(p=>w.Person(p.PersonId) is {Alive:true,Kind:<0,Journey:0} person&&person.Worker==p.Worker&&
                  person.Home==p.Home&&person.Name==p.Name)&&s.Crew.Where(p=>p.Location!=StationLocation.Home)
              .GroupBy(p=>p.PersonId).All(g=>g.Count()==1),"地面、在途、站内人员重复或失联");
    }

    private static string StationTests()
    {
        var origin=World.StationStory();
        var first=origin.Outpost!;
        long start=first.ProposedAt;
        Check(origin.Seconds==start&&origin.StationBids.Count(b=>b.Approved)==2&&
            first.Owner!=first.Ally&&first.OwnerPaid==9&&first.PartnerPaid==20&&first.FoodCost==3&&
            first.Source.Town!=first.Partner.Town&&first.Trips.Count==8&&first.Level==0&&
            first.Trips.Where(t=>t.OrderId==first.Part(StationPart.Greenhouse).OrderId).Sum(t=>t.Reserved)==12&&
            first.Modules.All(m=>!m.Installed&&!m.Powered&&m.Capacity==0)&&origin.NextCommandId==1,
            "原城出资、拆单、空站或提案");
        StationBalance(origin);
        var delayed=Timeline.Copy(origin);
        delayed.SetStationSupply(StationSupply.Delayed);
        var s=delayed.Outpost!;
        int homePopulation=delayed.Civilizations[s.Owner].Population;
        var employee=s.Crew.Single();
        var missing=s.Part(StationPart.Greenhouse);
        var cargo=s.Trips.Single(t=>t.Id==missing.TripId);
        Check(cargo.Source==s.Partner&&s.Orders.Single(o=>o.Id==cargo.OrderId) is {Sections:3,Units:12},
            "最后一个接口未指向正确的工厂和批次");
        bool queued=false,testing=false,waiting=false;
        while(delayed.Seconds<start+52*Day)
        {
            delayed.RunTo(delayed.NextStationEvent);
            StationBalance(delayed);
            queued|=s.Trips.Any(t=>t.Phase==StationPhase.Queued)&&s.Trips.Any(t=>t.Berth==0)&&s.Berths<=1;
            testing|=s.Modules.Any(m=>m.Stage==StationStage.Testing&&m.Installed&&!m.Powered&&m.Capacity==0);
            waiting|=s.Level==3&&cargo.Missed==1&&cargo.Reserved==4&&s.Stored==0&&s.Installed==24&&
                missing.Stage==StationStage.Empty;
        }
        Check(queued&&testing&&waiting&&employee.Location==StationLocation.OnDuty&&
              s.OnDuty==1&&delayed.Civilizations[s.Owner].Population==homePopulation&&
              s.Research>0&&s.Observations>0&&s.Signals==0&&s.Reports.Count==1&&s.Throughput==0,"排队、试运行、缺件、服务或通勤统计");
        var blackout=Timeline.Copy(delayed);
        blackout.RunTo(blackout.NextStationEvent);
        var radio=blackout.Outpost!;
        Check(radio.Reports.Single() is {InTransit:true,Observed:true,Certified:true,Range:>0}&&radio.LastFix==0,
            "望远镜测距或未解译提前使用");
        blackout.SetStationModule(StationPart.Antenna,false);
        blackout.SetStationModule(StationPart.Antenna,true);
        blackout.Step(Day);
        Check(radio.Reports.Single() is {Received:0,Decoded:0,Failure.Length:>0}&&radio.LastCertificate==0,
            "重新联网自动补签了失联报告");
        blackout.SetStationModule(StationPart.Telescope,false);
        blackout.RunTo(start+100*Day);
        Check(radio.LastFix==0&&radio.LastCertificate>0&&
              radio.Trips.Single(t=>t.Kind==StationCargo.Supply).Window==start+104*Day,
              "未取得测距结果却免做地面校准");
        var stop=Timeline.Copy(delayed);
        stop.SetStationSupply(StationSupply.Stopped);
        var abandoned=stop.Outpost!;
        Check(abandoned.Trips.Single(t=>t.Id==cargo.Id).Phase==StationPhase.Cancelled&&
            abandoned.Cost==s.Cost-4&&abandoned.Food==3&&!abandoned.Conserving&&abandoned.OnDuty==1,
            "撤单退货或未消耗库存就撤离");
        while(!abandoned.Conserving&&stop.NextStationEvent<start+Year)
        {
            stop.RunTo(stop.NextStationEvent);
            StationBalance(stop);
        }
        Check(abandoned.OnDuty==1&&abandoned.Food==1&&abandoned.Part(StationPart.Habitat).Active&&
              !abandoned.Part(StationPart.Laboratory).Active&&abandoned.Part(StationPart.Laboratory).RepairCount>0,
              "封舱应从非关键服务开始，先用站存自修");
        while(!abandoned.Abandoned&&stop.NextStationEvent<start+Year)
        {
            stop.RunTo(stop.NextStationEvent);
            StationBalance(stop);
        }
        Check(abandoned.Abandoned&&abandoned.OnDuty+abandoned.InTransit==0&&abandoned.Level==0&&
              abandoned.Installed==24&&abandoned.Crew.Single().Location==StationLocation.Home&&
              stop.Person(employee.PersonId)?.Worker==employee.Worker&&abandoned.Modules.All(m=>!m.Powered)&&
              Timeline.Copy(stop).Digest()==stop.Digest(),"撤离、封存或重演");
        long abandonedAt=abandoned.AbandonedAt;
        stop.SetStationSupply(StationSupply.Normal);
        stop.Step(60*Day);
        StationBalance(stop);
        Check(abandoned.Id==first.Id&&!abandoned.Abandoned&&abandoned.OpenedAt>abandonedAt&&abandoned.OnDuty==1&&
            abandoned.Part(StationPart.Core).OnlineAt==s.Part(StationPart.Core).OnlineAt&&
            abandoned.Part(StationPart.Greenhouse).TripId!=cargo.Id,"再用覆盖原履历或沿用取消航次");

        while(s.OpenedAt==0&&delayed.NextStationEvent<start+120*Day)
        {
            delayed.RunTo(delayed.NextStationEvent);
            StationBalance(delayed);
            if(cargo.Phase==StationPhase.Locked)
            {
                var copy=Timeline.Copy(delayed);
                Check(cargo.Cargo==4&&cargo.Delivered==0&&!missing.Installed,"锁定时提前卸货");
                copy.Step(8*Day);
                StationBalance(copy);
                Check(copy.Outpost!.Installed==28&&copy.StationHistory.Count(e=>e.TripId==cargo.Id&&e.Text.Contains("签收完成"))==1,
                    "读回已锁定航次重复签收");
            }
        }
        Check(s.Reports.Single() is {} report&&report.Measured<report.Sent&&report.Sent<report.Due&&
              report.Received==report.Due&&report.Received<report.Decoded&&s.LastCertificate==report.Measured&&s.LastFix==report.Measured,
              "签收、解译与调度顺序");
        origin.RunTo(s.OpenedAt);
        Check(first.OpenedAt>start&&first.OpenedAt<s.OpenedAt&&first.Level==3&&s.Level==3&&
              s.Installed==28&&s.Stored==0&&s.Modules.All(m=>m.Active)&&origin.Civilizations[first.Owner].Population==homePopulation,
              "正常与延期终点不符");
        foreach(var part in new[]{StationPart.Telescope,StationPart.Laboratory,StationPart.Antenna,StationPart.Dock})
        {
            var comparison=Timeline.Copy(delayed);
            var port=comparison.Outpost!;
            var off=port.Part(part);
            int output=off.Output;
            comparison.SetStationModule(part,false);
            comparison.RunTo(start+112*Day);
            StationBalance(comparison);
            Check(!off.Active&&off.Output==output&&port.Modules.Where(m=>m.Part!=part).All(m=>m.Active)&&
                port.Modules.Where(m=>m.Part!=part&&m.Part is StationPart.Telescope or StationPart.Laboratory or StationPart.Antenna or StationPart.Dock)
                    .All(m=>m.Output>s.Part(m.Part).Output),"隔离改变了其他服务 "+part);
            comparison.SetStationModule(part,true);
            Check(off.Active,"恢复分区失败");
        }
        delayed.RunTo(start+106*Day);
        var divert=Timeline.Copy(delayed);
        var vessel=divert.Outpost!.Trips.Single(t=>t.Berth==1);
        divert.SetStationModule(StationPart.Dock,false);
        Check(vessel.Berth==0&&vessel.Delivered==0&&vessel.Cargo==2,"取消二号泊位未释放旧位或货物已卸下");
        divert.Step(6*Day);
        StationBalance(divert);
        Check(vessel.Delivered>0&&divert.Outpost.Throughput==0&&Timeline.Copy(divert).Digest()==divert.Digest(),"改港重演或重复中转");
        delayed.RunTo(start+316*Day);
        StationBalance(delayed);
        var lab=s.Part(StationPart.Laboratory);
        Check(lab.Damaged&&!lab.Active&&s.Spares==0&&s.Trips.Any(t=>t.Kind==StationCargo.Repair&&t.Active)&&
            employee.Returned>employee.Started&&s.Rotations>0&&s.OnDuty==1&&s.Trips.Any(t=>t.Manifest.Sortie>1)&&
            delayed.Biographies.Any(e=>e.Person==employee.PersonId&&e.Kind=="StationHome"),"返乡记录、换班、复飞或备件申请");
        delayed.Step(30*Day);
        StationBalance(delayed);
        Check(lab.Active&&!lab.Damaged&&lab.RepairCount>=3&&s.Throughput>0&&Timeline.Copy(delayed).Digest()==delayed.Digest(),
            "维修船未复机或重演不同");
        return $"两城预留 {first.OwnerPaid}+{first.PartnerPaid} 份，7 个接口。正常、延期、弃站时刻 {first.OpenedAt}、{s.OpenedAt}、{abandonedAt}。"+
            $"工号 {employee.Worker} 返乡，实验室修复 {lab.RepairCount} 次，四项隔离、改港、撤离再用、逐事件守恒与重演通过。";
    }
}
