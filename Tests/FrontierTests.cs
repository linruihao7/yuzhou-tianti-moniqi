using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string FrontierOrigins()
    {
        var normal=FrontierStory.Start();
        var closed=FrontierStory.Start();
        var control=FrontierStory.Start();
        var before=normal.Digest();
        var bay=normal.Place(0,0)!;
        for(int i=0;i<12;i++)
        {
            var survey=normal.Survey(0,0);
            Check(survey.Count==3 && survey[0].Available && survey[0].RegionId==4 &&
                survey[0].Capacity==240 && survey.Skip(1).All(x=>x.Reason.Length>0),"可达邻区及落选理由");
            Check(normal.Forecast().Rows.Single(x=>x.CivId==0).Choice.Kind=="Pioneer","可行行动预测");
        }
        Equal(before,normal.Digest(),"勘察、预览均只读");
        Check(FrontierStory.Change(closed) && closed.Survey(0,0).All(x=>!x.Available),"矿道封闭后留守");
        Check(control.SetRoadClosed(1,1,0,true),"仅关闭另一座城林道");
        normal.FinishYear();closed.FinishYear();control.FinishYear();
        var expedition=normal.Expeditions.Single();
        Check(expedition.ParentId==bay.Id && expedition.Origin==0 && expedition.Target==4 &&
            !closed.Expeditions.Any() && control.Expeditions.Single()==expedition,"通行改变选择，异地林道没有改变它");
        var cautious=new World(Seed,CivSettings.Partnership with {Ecological=true,Frontier=true,BayPreference=.05});
        cautious.Step(8*Year);
        Check(cautious.Expeditions.Count==0 && cautious.FrontierLog.Any(e=>e.Kind=="Survey" &&
            e.CivId==0 && e.Text.Contains("留守")),"低迁徙倾向选择留守");
        var limit=new World(Seed,CivSettings.Partnership with {Ecological=true,Frontier=true,ValleyCapacity=0});
        limit.Step(8*Year);
        Check(!limit.Expeditions.Any() && limit.Survey(0,0).All(s=>!s.Available),"无容量可留守");
        var a=FrontierStory.Create();var b=FrontierStory.Create();_ = a.Place(0,0);
        Check(a.Confirm(a.PreviewAid(0,0,30)) && b.Confirm(b.PreviewAid(0,0,30)) &&
            a.Digest()==b.Digest() && a.Place(0,0)!.Stock==30,"登记读取顺序不影响赠粮");
        return $"白湾城号 {bay.Id}，第 8 年初余矿 18。矿道通行时前往南谷，关矿道、无名额或降低迁徙倾向均留守。关闭石脊林道后仍派出同样的队伍。";
    }

    private static string FrontierSupply()
    {
        var w=FrontierStory.Start();
        int start=w.Civilizations.Sum(c=>c.Population);
        var r=w.FinishYear();
        var q=w.Expeditions.Single();
        var home=r.Rows.Single(s=>s.CivId==q.CivId && s.RegionId==q.Origin);
        Check(home.Outgoing==q.People && home.Outgoing*10<=home.Population*3 && home.Choice.Kind=="Pioneer" &&
            home.Initial+home.Aid+home.Harvest+home.FoodReceived-home.FoodSent-home.Demand-home.Remaining==q.Food,
            "实际口粮、人员和母城结存");
        Check(w.DevelopmentHistory.Count(e=>e.CivId==q.CivId && e.Year==r.Year &&
            e.Kind=="Equip" && e.Spent==q.Tools && e.MaterialsBefore-e.MaterialsAfter==q.Tools)==1 &&
            !w.DevelopmentHistory.Any(e=>e.CivId==q.CivId && e.Year==r.Year &&
                e.Kind is "Research" or "Complete" or "Contribute"),"工具只领用一次，当年不另立项目");
        Equal(start+r.Rows.Sum(s=>s.Births-s.Deaths),w.Settlements.Sum(s=>s.Population)+w.PioneerPopulation,
            "包含在途人口");
        Equal(w.Civilizations.Sum(c=>c.Population),w.Settlements.Sum(s=>s.Population)+w.PioneerPopulation,
            "文明显示人口包含在途");
        var narrow=new World(Seed,CivSettings.Partnership with {Ecological=true,Frontier=true,ValleyCapacity=17});
        narrow.Step(8*Year);
        Equal(17,narrow.Expeditions.Single().People,"按实际可接纳人数裁减");
        Equal(6,narrow.Expeditions.Single().Food,"按实际出发人数领取食物");
        Check(World.Allocate(10,8,8).SequenceEqual(new[]{5,5}),"旧迁移和拓荒共享的比例分配");
        return $"母城 {home.Population} 人，出生 {home.Births}，派 {q.People} 人携 {q.Food} 粮、{q.Tools} 份工具，留下 {home.FinalPopulation} 人、{home.Remaining} 粮。另将南谷容量限为 17，随队粮食仅领 6 份。";
    }

    private static string FrontierCamp()
    {
        var w=FrontierStory.Start();
        w.FinishYear();
        var q=w.Expeditions.Single();
        w.Step(q.Arrival-w.Seconds-1);
        Equal(TrailStage.Travel,w.Expeditions.Single().Stage,"到达前一秒仍在途");
        w.Step(1);
        foreach(var stage in new[]{TrailStage.Tents,TrailStage.Store,TrailStage.Water,TrailStage.Road,TrailStage.Homes})
        {
            if(stage!=TrailStage.Tents)w.Step(35*Day);
            var now=w.Expeditions.Single();
            var receipt=w.FrontierBalances.Single();
            Check(now.Stage==stage && now.Food+receipt.FoodUsed==q.Food && now.Tools+receipt.ToolsUsed==q.Tools,
                "分期建设及物资去向 "+stage);
            Check(w.Place(q.CivId,q.Target)==null && w.Industry(q.CivId,q.Target,1)==null,"营地不派出生产班组");
        }
        var result=w.FinishYear();
        var arrived=result.Rows.Single(x=>x.CivId==q.CivId && x.RegionId==q.Target);
        var town=w.Place(q.CivId,q.Target)!;
        Check(arrived.Population==0 && arrived.Incoming==q.People && arrived.Harvest==0 && arrived.Demand==0 &&
            w.PioneerPopulation==0 && town.ParentId==q.ParentId && town.Id!=town.ParentId,"建城登记与母城");
        var bill=w.FrontierBalances.Single();
        Check(bill.FoodUsed+arrived.Remaining==q.Food && bill.ToolsUsed==q.Tools && bill.NewPlaceId==town.Id &&
            w.FinishYear().Rows.Single(x=>x.CivId==q.CivId && x.RegionId==q.Target).Harvest>0,"次年才生产");
        var cold=FrontierStory.Start();
        cold.FinishYear();
        cold.Step(q.Arrival-cold.Seconds+100*Day);
        Check(cold.Confirm(cold.PreviewLight(.6)),"降温干涉");
        cold.Step(5*Day);
        var back=cold.Expeditions.Single();
        Check(back.Stage==TrailStage.Return && back.Arrival>cold.Seconds && back.Progress==0,"失宜折返");
        cold.Step(back.Arrival-cold.Seconds);
        Check(cold.Expeditions.Single().Progress==1,"实际经过返程时间");
        cold.FinishYear();
        var returned=cold.FrontierBalances.Single();
        Check(cold.Place(q.CivId,q.Target)==null && cold.PioneerPopulation==0 && returned.Result=="折返" &&
            returned.ToolsUsed+returned.ToolsReturned==q.Tools && returned.FoodDelivered+returned.FoodUsed==q.Food &&
            cold.FrontierLog.Count(e=>e.Kind=="Return")==1,"折返恢复人口和剩余物资");
        // The valley is still habitable at 29 degrees. Only the extra cost of
        // feeding this crew makes it turn back before the road can be built.
        var hot=FrontierStory.Start();
        hot.FinishYear();
        Check(hot.Confirm(hot.PreviewLight(1.25)),"高温造成营地额外消耗");
        hot.Step(q.Arrival-hot.Seconds+105*Day);
        var weather=hot.Climate(q.PlanetId,q.Target);
        var retreat=hot.Expeditions.Single();
        Check(weather.Habitable && !weather.Cold && weather.Comfort<.75 &&
            retreat.Stage==TrailStage.Return && retreat.Reason.Contains("口粮不足") &&
            hot.FrontierLog.Count(e=>e.Kind is "Arrive" or "Build" && e.Text.Contains("额外用粮"))==3,
            "仍然适居，口粮损耗触发折返");
        using var disk=new DiskCase();
        var saved=disk.Store.Load(disk.Store.Save(hot,"补给不足返程中"));
        hot.FinishYear();saved.FinishYear();
        var refund=saved.FrontierBalances.Single();
        Check(hot.Digest()==saved.Digest() && saved.FrontierLog.SequenceEqual(hot.FrontierLog) &&
            saved.Place(q.CivId,q.Target)==null && saved.PioneerPopulation==0 && refund.Result=="折返" &&
            refund.FoodUsed+refund.FoodDelivered==q.Food && refund.ToolsUsed+refund.ToolsReturned==q.Tools &&
            saved.DevelopmentHistory.Single(e=>e.Kind=="Salvage" && e.CivId==q.CivId).RegionId==q.Origin,
            "缺粮返程中存档，到账与母城正确且不重复");
        return $"启程后 {(q.Arrival-q.Departed)/Day} 天抵达，依次经过帐篷、仓库、取水点、道路及住宅。第 {town.Founded} 年末登记 {town.Population} 人，余粮 {town.Stock}。降温后折返，工具退回 {returned.ToolsReturned} 份。升温至 {weather.Temperature:0} 度仍适居，额外损耗导致缺粮折返，带回 {refund.FoodDelivered} 粮、{refund.ToolsReturned} 份工具。";
    }

    private static string FrontierIndustry()
    {
        var w=FrontierStory.Start();
        w.Step(Year);
        var miner=w.Industry(0,0,2)!.Workers[1];
        w.Step(Year);
        Check(w.Industry(0,0,1)!.Workers.Any(s=>s.Id==miner.Id && s.CareerDays>=miner.CareerDays),
            "矿脉枯竭后有工人保留工号转岗");
        Check(w.Place(0,0)!.Trade==TownTrade.Mine,"短期波动不更名");
        w.Step(2*Year);
        Check(w.Place(0,0)!.Trade==TownTrade.Port && w.Place(0,4)!.Trade==TownTrade.Mine,"同期港镇和矿镇");
        w.Step(7*Year);
        Check(w.Place(0,4)!.Trade==TownTrade.Farm,"矿镇转为农镇");
        var tide=new World(Seed,CivSettings.FarTide with
            {Ecological=true,Frontier=true,BayStock=0,ValleyCapacity=3000,BayPreference=1});
        int first=tide.Place(0,0)!.Id;
        for(int n=0;n<15 && tide.Resources(2,0).Ore>0;n++)tide.FinishYear();
        Check(tide.SetRoadClosed(0,0,2,true) && tide.Confirm(tide.PreviewLight(.7001)),"矿尽后持续寒潮");
        for(int n=0;n<80 && tide.Place(0,0)!=null;n++)tide.FinishYear();
        var abandoned=tide.Places.Single(p=>p.Id==first);
        Check(!abandoned.Active && abandoned.Population>0 && abandoned.Reason.Contains("断粮") &&
            tide.FrontierLog.Any(e=>e.Kind=="Abandon" && e.PlaceId==first),"旧址记录末次居民");
        Check(tide.Confirm(tide.PreviewLight(1.375)),"调光回暖");
        for(int n=0;n<60 && tide.Place(0,0)==null;n++)tide.FinishYear();
        var successor=tide.Place(0,0)!;
        tide.Step(200*Day);
        Check(successor.Id!=first && successor.Founded>abandoned.Ended && tide.Resources(2,0).Ore==0 &&
            !tide.RoadClosed(0,0,2) && tide.Industry(0,0,2) is {OpeningStock:0,OpeningLoad:0,Workers.Length:0} &&
            tide.FrontierLog.Any(e=>e.Kind=="Revive" && e.PlaceId==successor.Id),"同址新身份、旧工人旧货和封路不继承");
        return $"矿工 {miner.Id} 转岗保留工号。第 11 年末白湾为港镇，南谷为矿镇，第 18 年末南谷转为农镇。远汐历史里，白湾 {first} 于第 {abandoned.Ended} 年废弃，旧址第 {successor.Founded} 年重建为 {successor.Id}，余矿 0。";
    }

    private static string FrontierReplay()
    {
        var daily=FrontierStory.Create();
        var fast=FrontierStory.Create();
        fast.Step(100*Year);
        var map=FrontierStory.Create();
        for(int i=0;i<100;i++)
        {
            for(int d=0;d<365;d++)daily.Step(Day);
            int opening=map.Settlements.Sum(s=>s.Population)+map.PioneerPopulation;
            var before=map.Digest();
            foreach(var s in map.Settlements)
            {
                _=map.Survey(s.CivId,s.RegionId);
                _=map.Industry(s.CivId,s.RegionId,1);
                _=map.Resources(s.PlanetId,s.RegionId);
            }
            Equal(before,map.Digest(),"打开地图不改变状态");
            var r=map.FinishYear();
            Equal(opening+r.Rows.Sum(x=>x.Births-x.Deaths),map.Settlements.Sum(x=>x.Population)+map.PioneerPopulation,
                $"第 {i+1} 年含途中人口守恒");
            Check(r.Rows.All(x=>x.Outgoing*10<=x.Population*3 && x.Remaining>=0) &&
                map.Places.Count(p=>p.Active)==map.Settlements.Count,"迁出上限和在住城镇数");
            Check(map.AnnualDigests[i]==fast.AnnualDigests[i] && map.AnnualDigests[i]==daily.AnnualDigests[i],
                $"第 {i+1} 年摘要一致");
        }
        using var temp=new DiskCase();
        long departure=8*Year,arrive=departure+120*Day;
        long[] cuts=[departure-1,departure,departure+60*Day,arrive-1,arrive,arrive+35*Day,
            arrive+70*Day,arrive+105*Day,arrive+140*Day,9*Year-1,9*Year,10*Year,11*Year];
        var sample=FrontierStory.Create();
        var expected=FrontierStory.Create();expected.Step(12*Year);
        foreach(long t in cuts)
        {
            sample.RunTo(t);
            var resumed=temp.Store.Load(temp.Store.Save(sample,$"拓荒时刻 {t}"));
            Check(resumed.Digest()==sample.Digest() && resumed.Places.SequenceEqual(sample.Places) &&
                resumed.Expeditions.SequenceEqual(sample.Expeditions) &&
                resumed.FrontierBalances.SequenceEqual(sample.FrontierBalances),"恢复城镇、在途和领用记录");
            resumed.RunTo(12*Year);
            Check(resumed.AnnualDigests.SequenceEqual(expected.AnnualDigests) && resumed.Digest()==expected.Digest() &&
                resumed.FrontierLog.SequenceEqual(expected.FrontierLog),"相同未来和事件顺序");
        }
        return $"100 年逐日、快进与地图访问逐年一致，人口与途中队伍守恒，共 {map.Places.Count} 处城址。{cuts.Length} 个磁盘断点核对领用、到达、建设和建城，续跑到相同时刻，摘要与新闻序列均相同。";
    }
}
