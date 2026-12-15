using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void CheckSurveyLedger(World world)
    {
        var weather=world.WeatherSatellite!;
        WeatherBalance(weather);
        int inventory=world.SurveyFleet.Sum(c=>c.Parts+c.InHold);
        // The weather payload comes from the preceding eight-unit manifest.
        int inherited=world.WeatherCollectedAt==0?0:2;
        int actual=world.GoodsBook.Where(e=>e.Reason.StartsWith("巡天",StringComparison.Ordinal)).Sum(e=>e.Delta);
        Check(world.SurveyCost+inherited==inventory+world.SurveySpent+world.SurveyLoaded+world.SurveyReserved+world.Salvaged&&
            actual==world.Salvaged-world.SurveyCost&&world.Capital(weather.Order.BuilderCiv)==world.Development(weather.Order.BuilderCiv).Materials,
            $"巡天物料或地面账不平，模拟秒 {world.Seconds}");
    }

    private static string SurveyTests()
    {
        var w=new World(Seed,CivSettings.Partnership.Extend());
        for(int i=0;i<750&&w.WeatherSatellite==null&&!w.Geological;i++)w.FinishYear();
        var weather=w.WeatherSatellite??throw new InvalidOperationException(w.WeatherReason);
        int town=weather.Order.Source.Town,id=weather.Order.BuilderCiv,region=weather.Order.Source.Region;
        w.RunTo(weather.Order.Ordered+16*Day);
        long orbit=weather.Orbit;
        Check(w.HasSurvey&&orbit==w.Seconds&&w.NextWeatherEvent==weather.Next&&w.NextSurveyEvent>weather.Next,
            "首发样例或独立轨道队列");
        w.RunTo(w.NextSurveyEvent);
        Check(weather.FirstReceived>0&&weather.LastFishing>0&&weather.LastSailed==0&&w.SurveyFleet.Count==0&&
            w.SurveyReserved==4&&w.GroundSupport(town)==2,"首轮出海前挪用或巡天预留错误");
        CheckSurveyLedger(w);
        w.RunTo(w.NextSurveyEvent);
        Check(w.SurveyLoaded==4&&w.SurveyReserved==0,"货批仍在原专仓");
        var cancel=Timeline.Copy(w);
        Check(cancel.SetRoadClosed(id,region,4,true),"封闭发射场");
        cancel.RunTo(cancel.NextSurveyEvent);
        Check(cancel.SurveyCost==0&&cancel.SurveyLoaded==0&&cancel.GroundSupport(town)==0&&
            cancel.SurveyFleet.Count==0,"转运中断未撤单");
        CheckSurveyLedger(cancel);
        w.RunTo(orbit+153*Day);
        var radio=w.Survey(OrbitalPart.Radio)!;
        var mapper=w.Survey(OrbitalPart.Mapper)!;
        var first=w.SurveyMail.Single();
        Check(w.NextCommandId==1&&radio.Active&&mapper.Active&&radio.Id!=mapper.Id&&radio.Launch==orbit+120*Day&&
            mapper.Launch==orbit+150*Day&&radio.Position(w.Seconds)!=mapper.Position(w.Seconds)&&
            first.Measured<first.Sent&&first.Sent==w.Seconds&&first.InTransit&&w.ChartedRegions==0&&
            w.SurveySent==1&&w.SurveyReceived==0,"自主发射、身份、测量或送信");
        var missed=Timeline.Copy(w);
        Check(missed.SetRoadClosed(id,region,7,true),"暂停地面站");
        missed.RunTo(first.Due);
        Check(missed.SetRoadClosed(id,region,7,false),"恢复地面站");
        missed.RunTo(orbit+180*Day);
        Check(missed.SurveyMail[0].Failure.Length>0&&missed.ChartedRegions==0&&
            missed.Survey(OrbitalPart.Scout)==null&&missed.SurveyBids.Last().Reason.Contains("解译"),
            "地面未收到图件却提前发射");
        w.RunTo(first.Due);
        Check(w.SurveyReceived==1&&w.ChartedRegions==0&&w.SurveyMail[0].Received==w.Seconds,"签收即采用");
        w.RunTo(w.NextSurveyEvent);
        var chart=w.SurveyCharts.Single();
        Check(chart.Learned==w.Seconds&&chart.Measured==first.Measured&&chart.Message==first.Number&&
            chart.Water==w.Regions(chart.Planet)[chart.Region].Water,"图件来源错误");
        w.RunTo(w.StormAt-1);
        var scout=w.Survey(OrbitalPart.Scout)!;
        Check(scout.Launch==orbit+180*Day&&scout.Target!=scout.Home&&w.SurveyMail.Last().InTransit&&
            radio.Active&&mapper.Active&&!w.SolarStorm,"日暴提前或探路发射时刻不符");
        w.Step(1);
        Check(w.SolarStorm&&w.WeatherOffline&&!weather.Powered&&radio.Offline&&mapper.Offline&&
            !radio.Powered&&!mapper.Active&&scout.Active,"带内停电或误伤已离开母星的船");
        w.RunTo(w.StormEnd-1);
        var lost=w.SurveyMail.Last();
        Check(lost.Sent<w.StormAt&&lost.Due>w.StormAt&&lost.Failure.Length>0&&lost.Received==0&&w.ChartedRegions==2,
            "日暴中断的信件提前入档");
        var repair=Timeline.Copy(w);
        Check(repair.SetRoadClosed(id,region,7,true),"检修前关闭地面站");
        repair.Step(1);
        Check(!repair.SolarStorm&&repair.WeatherOffline&&repair.Survey(OrbitalPart.Radio)!.Offline&&
            repair.SurveyCost==14,"未能检修却扣料或复机");
        Check(repair.SetRoadClosed(id,region,7,false),"检修前恢复地面站");
        repair.RunTo(w.StormEnd+OrbitalMotion.Period);
        Check(repair.Survey(OrbitalPart.Radio)!.RepairAt==repair.Seconds&&!repair.WeatherOffline&&repair.SurveyCost==17,"检修重试失效");
        CheckSurveyLedger(repair);
        w.Step(1);
        Check(!w.SolarStorm&&!w.WeatherOffline&&radio.RepairAt==w.Seconds&&mapper.RepairAt==w.Seconds&&
            radio.Active&&mapper.Active&&w.SurveyCost==17,"复机和检修用料");
        w.RunTo(scout.Release-1);
        Check(scout.Parts==4&&w.Survey(OrbitalPart.Probe)==null&&w.SurveyCharts.Any(c=>c.Region==lost.Region&&
            c.Measured>w.StormEnd),"提前分离或未重测");
        w.Step(1);
        var probe=w.Survey(OrbitalPart.Probe)!;
        Check(probe.Parent==scout.Id&&probe.Id!=scout.Id&&probe.Order.Batch==scout.Order.Batch&&probe.Parts+scout.Parts==4&&
            probe.Position(w.Seconds)==scout.Position(w.Seconds)&&probe.Progress(w.Seconds)==scout.Progress(w.Seconds),
            "子载荷身份、货批或分离连续性");
        CheckSurveyLedger(w);
        w.RunTo(probe.Arrival-10*Day);
        Check(probe.Position(w.Seconds)!=scout.Position(w.Seconds)&&probe.Progress(w.Seconds) is >0 and <1,
            "脱离母船后仍同轨");
        w.RunTo(probe.Arrival);
        Check(probe.Progress(w.Seconds)==1&&probe.KnownAt==0&&w.SurveyMail.Last().Sender==probe.Id,"探测器未寄信先知抵达");
        w.RunTo(probe.Arrival+4*Day);
        Check(probe.KnownAt>probe.Arrival&&probe.Position(w.Seconds).Length>1,"未收到绕飞确认");
        w.RunTo(radio.ServiceEnd-1);
        Check(radio.Active&&w.ChartedRegions==12&&w.SurveyCharts.Select(c=>c.Region).Distinct().Count()==12&&
            w.SurveyReceived==13&&w.SurveySent==14,"勘图重复或中断回执计数不符");
        w.Step(1);
        Check(!radio.Active&&radio.Visible&&radio.RetiredAt==w.Seconds&&radio.Parts==2,"退役即消失");
        w.RunTo(w.NextSurveyEvent);
        var cleaner=w.Survey(OrbitalPart.Cleaner)!;
        var hull=cleaner.Id;
        Check(cleaner.Visible&&cleaner.Victim==radio.Id&&cleaner.Order.Sortie==1&&radio.Visible,"清理船没有接近目标");
        w.RunTo(cleaner.Arrival);
        Check(!radio.Visible&&radio.CollectedAt==w.Seconds&&cleaner.Position(w.Seconds)==radio.Position(w.Seconds)&&
            cleaner.InHold==2&&w.Salvaged==0,"清理交会或在途物资提前入库");
        CheckSurveyLedger(w);
        var blocked=Timeline.Copy(w);
        Check(blocked.SetRoadClosed(id,region,4,true),"入库前封路");
        blocked.RunTo(blocked.NextSurveyEvent);
        Check(blocked.Salvaged==0&&blocked.Survey(OrbitalPart.Cleaner)!.InHold==2,"封路仍然签收");
        Check(blocked.SetRoadClosed(id,region,4,false),"签收前通路");
        blocked.RunTo(blocked.NextSurveyEvent+1);
        Check(blocked.Salvaged==2&&blocked.GoodsBook.Count(e=>e.Reason=="巡天通信星回收入库")==1,
            "再次签收时清理货物漏记或重复");
        CheckSurveyLedger(blocked);
        w.RunTo(w.NextSurveyEvent);
        Check(!cleaner.Visible&&radio.DeliveredAt==w.Seconds&&w.Salvaged==2&&radio.Recovered==2,"清理船未交接");
        w.RunTo(weather.ServiceEnd);
        Check(w.Salvaged==4&&weather.Retired&&w.WeatherCollectedAt==0&&cleaner.Id==hull&&cleaner.Order.Sortie==2&&
            mapper.DeliveredAt>mapper.CollectedAt&&mapper.CollectedAt>mapper.RetiredAt,"二次清理和气象星寿命");
        w.RunTo(weather.ServiceEnd+30*Day);
        Check(w.WeatherCollectedAt==w.Seconds&&weather.Transit==2&&weather.Installed==0,"气象载荷离轨转移");
        CheckSurveyLedger(w);
        w.RunTo(weather.ServiceEnd+Year);
        Check(w.WeatherDeliveredAt>w.WeatherCollectedAt&&w.NextSurveyEvent==long.MaxValue&&w.NextWeatherEvent==long.MaxValue&&
            cleaner.Order.Sortie==3&&cleaner.Id==hull&&w.SurveyCost==22&&w.Salvaged==6&&
            w.GoodsBook.Count(e=>e.Reason.StartsWith("巡天")&&e.Reason.EndsWith("回收入库"))==3,
            "三次回收账或编号错误");
        CheckSurveyLedger(w);
        var replay=Timeline.Copy(w);
        Check(replay.Digest()==w.Digest()&&replay.AnnualDigests.SequenceEqual(w.AnnualDigests)&&
            replay.SurveyHistory.SequenceEqual(w.SurveyHistory)&&replay.SurveyMail.SequenceEqual(w.SurveyMail)&&
            replay.SurveyCharts.SequenceEqual(w.SurveyCharts),"事件跳转与无人观察重演不一致");
        return $"通信 {w.SurveySent} 发 {w.SurveyReceived} 收，日暴断信后重测，{w.ChartedRegions} 区入图。"+
            $"独立绕飞{w.Bodies[probe.Target].Name}，同船清理 3 次，实付 {w.SurveyCost} 份、回收 {w.Salvaged} 份。"+
            "撤单、延迟维修、地面站停用、封路签收与重演通过。";
    }
}
