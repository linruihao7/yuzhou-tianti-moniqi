using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void WeatherBalance(WeatherMission m)
    {
        Check(m.Reserved+m.Transit+m.Installed+m.Spent+m.Inspection+m.Wreckage+m.Returned==m.Cost,
            "运载器质量不守恒 "+m.Status);
    }

    private static string OrbitalProgram()
    {
        var w=new World(Seed,CivSettings.Partnership.Extend());
        for(int i=0;i<750&&!w.Geological&&w.WeatherSatellite==null;i++)w.FinishYear();
        var m=w.WeatherSatellite??throw new InvalidOperationException(w.WeatherReason);
        int id=m.Order.BuilderCiv,town=m.Order.Source.Town,region=m.Order.Source.Region;
        long order=m.Order.Ordered;
        int year=w.Year;
        Check(w.NextCommandId==1&&w.Development(id).Communication&&!w.Station(2).Active&&
            w.WeatherBids.Any(b=>b.Town==town&&b.Available&&b.Score>b.Wait),"普通发展未自然提出首星");
        Check(m.Reserved==m.Cost&&w.GroundSupport(town)==3&&m.Crew==3&&
            w.Capital(id)==w.Development(id).Materials&&m.Dispatched==0,"预留与地勤账");
        WeatherBalance(m);
        int free=w.Inventory(town)!.Available;
        var cancel=Timeline.Copy(w);
        cancel.RunTo(order+Day);
        var cancelled=cancel.WeatherSatellite!;
        Check(cancelled.Dispatched==cancel.Seconds&&cancelled.Transit==m.Cost&&cancelled.Reserved==0,"装车转在途");
        Check(cancel.SetRoadClosed(id,region,4,true),"去往发射场中途封路");
        cancel.RunTo(order+5*Day);
        Check(cancelled.Cancelled&&cancelled.Launch==0&&cancel.GroundSupport(town)==0&&
            cancel.Inventory(town)!.Available==free+m.Cost&&cancel.Capital(id)==cancel.Development(id).Materials,
            "撤单未原物退还或未释放工位");
        WeatherBalance(cancelled);

        w.RunTo(m.IgnitionDue-1);
        Check(m.Loaded==order+5*Day&&m.Launch==0,"提前点火");
        var late=Timeline.Copy(w);
        var delayed=late.WeatherSatellite!;
        Check(late.SetRoadClosed(id,region,4,true),"点火前封路");
        late.Step(2);
        Check(delayed.Missed==1&&delayed.Launch==0&&delayed.IgnitionDue==m.IgnitionDue+OrbitalMotion.Period,
            "错过窗口未重排");
        Check(late.SetRoadClosed(id,region,4,false),"窗口重排后通车");
        late.RunTo(delayed.IgnitionDue+3*Day);
        Check(delayed.Split==late.Seconds&&delayed.Order==m.Order,"延后发射改写了货批");
        Check(late.SetRoadClosed(id,region,4,true),"停用回收区");
        late.Step(6*Day);
        Check(delayed.Lost&&!delayed.Recovered&&delayed.Returned==0&&delayed.Orbit>0&&
            !late.GoodsBook.Any(e=>e.Reason=="助推级到厂验收入库"),"失联件入库");
        WeatherBalance(delayed);

        w.Step(1);
        Check(m.Launch==m.IgnitionDue&&m.Crew==0&&w.GroundSupport(town)==0,"当秒点火和释放工位");
        WeatherBalance(m);
        w.Step(1);w.RunTo(m.Launch+3*Day);
        Check(m.Split==w.Seconds&&m.Orbit==0&&!m.Recovered,"级间分离时刻");
        WeatherBalance(m);
        w.RunTo(m.Split+3*Day);
        Check(m.Orbit==w.Seconds&&m.Recovered&&m.Inspection==2&&m.Returned==0,"回收待检");
        WeatherBalance(m);
        w.Step(1);
        Check(w.WeatherHistory.Count(h=>h.Text.Contains("独立入轨"))==1,"重复入轨");
        w.RunTo(m.Orbit+2*Day);
        Check(m.Inspection==0&&m.Returned==2&&w.GoodsBook.Count(e=>e.Reason=="助推级到厂验收入库")==1,
            "回收返厂重复记账");
        WeatherBalance(m);
        long pass=OrbitalMotion.NextPass(m.Orbit,m.Orbit);
        Check(m.Next==pass,"首圈过境");
        w.RunTo(pass-1);
        Check(m.Observed==0,"过境前采集");
        w.Step(1);
        Check(m.Observed==pass&&m.Powered&&OrbitalMotion.Covers(pass,m.Orbit)&&m.Sent==0,"过境未采集");
        var quiet=Timeline.Copy(w);
        var q=quiet.WeatherSatellite!;
        Check(quiet.Confirm(quiet.PreviewPort(PortControl.Weather,false)!),"断开下传");
        w.RunTo(m.Next);
        Check(m.Sent==w.Seconds&&m.ArrivalDue>m.Sent&&m.Received==0&&m.KnownAt==0,"先知海况");
        w.RunTo(m.ArrivalDue);
        Check(m.Received==w.Seconds&&m.Decoded==0&&m.Decision==0,"收到即采用");
        w.RunTo(m.Next);
        Check(m.Decoded==w.Seconds&&m.KnownAt==m.Observed&&m.Decision==0,"解译前后知识时刻");
        w.RunTo(m.Next);quiet.RunTo(w.Seconds);
        Check(m.Decision==q.Decision&&m.Decision==m.FirstDecision&&m.Sheltered&&m.HeldBoats>0&&
            m.SeaState==q.SeaState&&!q.Sheltered&&q.Received==0&&q.Sent==0&&q.KnownAt==0,
            "断链影响海况或未送达就避风");
        long decision=m.FirstDecision;
        quiet.RunTo(q.Expires+1);
        Check(quiet.Confirm(quiet.PreviewPort(PortControl.Weather,true)!)&&q.KnownAt==0&&q.Received==0,"重联补用过期报告");
        long catchAt=m.FishingSeason+20*Day;
        w.RunTo(catchAt);quiet.RunTo(catchAt);
        Check(m.LastFishing==catchAt&&q.LastFishing==catchAt&&m.LastRisk==q.LastRisk&&
            m.LastSailed==0&&q.LastSailed>0&&m.DamagedBoats==0&&q.DamagedBoats>0&&q.RepairSeasons>=q.DamagedBoats&&
            q.RepairCost==-quiet.GoodsBook.Where(e=>e.Reason=="风浪受损渔船修理").Sum(e=>e.Delta),
            $"海况 {q.LastRisk}，实捕 {m.LastSailed}/{q.LastSailed}，损伤 {m.DamagedBoats}/{q.DamagedBoats}");
        int damage=q.DamagedBoats,parts=q.RepairCost;
        w.RunTo(order+Year);quiet.RunTo(w.Seconds);
        Check(q.KnownAt>pass&&q.FirstReceived>q.FirstDecision,"恢复链路未收到新一季报告");
        var fast=Timeline.Copy(w);
        Check(fast.Digest()==w.Digest()&&fast.AnnualDigests.SequenceEqual(w.AnnualDigests)&&
            fast.WeatherHistory.SequenceEqual(w.WeatherHistory)&&Timeline.Copy(quiet).Digest()==quiet.Digest(),
            "单步、快进与断链重演");
        w.RunTo(m.ServiceEnd-1);
        Check(!m.Retired&&m.NextAction==m.ServiceEnd&&m.Next==m.ServiceEnd,"退役前一秒仍指向后续过境");
        w.Step(1);
        Check(m.Retired&&!m.Powered&&m.RetiredAt==m.ServiceEnd&&m.NextAction==long.MaxValue&&
            w.WeatherHistory.Count<=64,"到期退役与历史上限");
        w.Step(Year);
        Check(w.WeatherSatellite==m&&w.NextWeatherEvent==long.MaxValue&&
            w.GoodsBook.Count(e=>e.Reason=="助推级到厂验收入库")==1,"退役后重新释放卫星或回收件");
        return $"第 {year} 年自然立项，单步与快进重演一致。入轨后 {((decision-m.Orbit)/(double)Day):0.##} 日首决策，"+
            $"同一海况下接收线避风，断链线受损 {damage} 艘、实付修船材料 {parts} 份。另核撤单、错窗、回收待检、失联和退役。";
    }
}
