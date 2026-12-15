using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void CheckCargo(SiteWork work)
    {
        Check(work.Stock >= 0 && work.Load >= 0 && work.Delivered >= 0 && work.Produced >= 0, "不得透支货物");
        Equal(work.OpeningStock + work.OpeningLoad + work.Produced,
            work.Stock + work.Load + work.Delivered, $"{work.Unit}期初、生产、场存、在途和送达守恒");
    }

    private static string IndustryTrips()
    {
        using var disk = new DiskCase();
        var w = new World(Seed, CivSettings.Partnership);
        // Offset the opening cold spell so both sites have a genuine materials surplus.
        Submit(w, w.PreviewLight(1.12));
        static SiteWork At(World world, int kind = 2) =>
            world.Industry(1, 1, kind) ?? throw new InvalidOperationException("找不到石脊设施");
        long original = w.NextCommandId;
        Check(!w.SetRoadClosed(-1, 1, 2, true) && !w.SetRoadClosed(1, 10, 2, true) &&
              !w.SetRoadClosed(1, 1, 8, true) && !w.SetRoadClosed(1, 1, FieldNetwork.Count, true) &&
              !w.SetRoadClosed(1, 1, 2, false), "错误目标及重复通行不创建指令");
        Equal(original, w.NextCommandId, "拒绝操作不占号");

        for (int day = 0; day < 364; day++)
        {
            var truck = At(w);
            CheckCargo(truck);
            if (truck is { Moving: true, Returning: false, Load: > 0, Trip: > .12f and < .85f }) break;
            w.Step(Day);
        }
        var loaded = At(w);
        Check(loaded is { Moving: true, Returning: false, Load: > 0, Trip: > 0 and < 1 }, "开年矿车真实装货出发");
        var before = w.Digest();
        Check(w.SetRoadClosed(1, 1, 2, true), "途中封闭矿道");
        Check(!w.SetRoadClosed(1, 1, 2, true) && w.NextCommandId == original + 1, "封路仅登记一次");
        Check(At(w) is { Closed: true, Moving: false } && !w.RoadClosed(1, 1, 0) &&
              !w.RoadClosed(0, 0, 2), "同城林场及另一城矿道不受封路影响");
        Equal(before, Timeline.ReplayAt(w, w.Seconds, original - 1).Digest(), "退回封路前同一秒");
        Equal(loaded.Trip, At(w).Trip, "提交时车辆不能瞬移");
        long blockedAt = w.Seconds;
        var restored = disk.Store.Load(disk.Store.Snapshot(w, "在途封矿"));
        SameState(w, restored, "在途封路重载");
        w.RunTo(Year - 1);
        for (; restored.Seconds + Day < Year; restored.Step(Day))
        {
            var parked = At(restored);
            Equal(loaded.Trip, parked.Trip, "封路日检车位");
            Equal(loaded.Load, parked.Load, "封路日检载重");
            Equal(loaded.Delivered, parked.Delivered, "未到城不得入账");
            CheckCargo(parked);
        }
        restored.RunTo(Year - 1);
        var held = At(w);
        Check(held.Stock > loaded.Stock && held.Load == loaded.Load, "封路后后续批次积压在矿场");
        Equal(held.Trip, At(restored).Trip, "逐日重载与快进车位相同");
        Equal(held.Stock, At(restored).Stock, "逐日重载与快进积压量相同");

        int Settle(long boundary)
        {
            w.RunTo(boundary - 1);
            var mine = At(w);
            var timber = At(w, 0);
            CheckCargo(mine);
            CheckCargo(timber);
            int arrived = mine.Delivered + timber.Delivered;
            w.Step(1);
            restored.RunTo(boundary);
            SameState(w, restored, "在途跨年重演");
            var entries = w.DevelopmentHistory.Where(e => e.Kind == "Material" && e.CivId == 1 &&
                e.RegionId == 1 && e.Seconds == boundary).ToArray();
            Equal(arrived > 0 ? 1 : 0, entries.Length, "石脊年度材料最多记一笔");
            Equal(arrived, entries.Sum(e => e.Produced), "年度材料只计已送达的木材和矿料");
            var carry = At(w);
            Equal(mine.Stock, carry.OpeningStock, "年界结转场存");
            Equal(mine.Load, carry.OpeningLoad, "年界结转在途");
            Equal(mine.Delivered, carry.LastDelivered, "上年矿料送达记录");
            Equal(mine.Produced, carry.LastProduced, "上年矿料生产记录");
            Equal(0, carry.Delivered, "新年未重复收到上年货物");
            return arrived;
        }

        int first = Settle(Year);
        Check(At(w).Closed && At(w).Load == loaded.Load, "跨年保留封路及车载矿料");
        Equal(loaded.Trip, At(w).Trip, "年界保留停车位置");
        Check(w.SetRoadClosed(1, 1, 2, false) && restored.SetRoadClosed(1, 1, 2, false), "两份世界复通");
        Equal(loaded.Trip, At(w).Trip, "复通从停车处出发");
        w.Step(Day);
        Check(At(w).Trip > loaded.Trip || At(w).Delivered >= loaded.Load, "恢复运输后继续原行程");
        w.RunTo(2 * Year - 1);
        Check(At(w).Delivered >= loaded.Load, "复通后原车货物送达");
        int second = Settle(2 * Year);
        int third = Settle(3 * Year);
        SameState(w, Timeline.Copy(w), "封路与复通的完整命令回放");
        CheckHistory(w);

        // A second route tests preview invalidation and command order, independently of the mine.
        var food = new World(Seed, CivSettings.Partnership);
        int normal = Row(food.Forecast(), 1, 1).Harvest;
        Check(normal > 0 && food.SetRoadClosed(1, 1, 1, true), "封闭石脊农庄");
        int reduced = Row(food.Forecast(), 1, 1).Harvest;
        Check(reduced < normal, "当年预测即时扣除未送到的粮食");
        var closure = food.Events[^1];
        Check(food.SetRoadClosed(1, 1, 1, false), "同秒恢复道路");
        Equal(normal, Row(food.Forecast(), 1, 1).Harvest, "同秒短暂停运不损失粮食");
        var cut = Timeline.ReplayAt(food, food.Seconds, closure.CommandId!.Value);
        Check(cut.RoadClosed(1, 1, 1) && !Timeline.Copy(food).RoadClosed(1, 1, 1), "同秒操作顺序");
        var shortage = cut.FinishYear();
        Equal(reduced, Row(shortage, 1, 1).Harvest, "农庄封路时实收与预测一致");
        var road = shortage.Events.Single(e => e.SourceEventId == closure.Id);
        var crop = shortage.Events.Single(e => e.CivId == 1 && e.RegionId == 1 && e.Kind == "Harvest");
        Check(crop.Influences.Contains(road.Id), "减收共同影响可以回查到封路指令");
        CheckHistory(cut);
        return $"石脊第 {blockedAt / Day + 1} 日封矿道，车载 {loaded.Load} 份，年末场存 {held.Stock} 份。跨年复通，三年材料实账分别为 {first}、{second}、{third} 份。";
    }

    private static string IndustryContinuity()
    {
        using var disk=new DiskCase();
        var w=new World(Seed,CivSettings.Partnership);
        Submit(w,w.PreviewLight(1.12));
        w.Step(84*Day);
        static SiteWork Mine(World world)=>world.Industry(1,1,2)!;
        static void Preserved(SiteWork before,SiteWork after)
        {
            CheckCargo(after);
            Equal(before.Trip,after.Trip,"指令提交没有挪车");
            Equal(before.Stock,after.Stock,"场存未被改写");
            Equal(before.Load,after.Load,"车载未被改写");
            Equal(before.Produced,after.Produced,"既有产出保留");
            Equal(before.Delivered,after.Delivered,"已送达数量保留");
            Check(before.Workers.SequenceEqual(after.Workers),"同秒不改写已出勤工分");
        }
        var truck=Mine(w);
        Check(truck is {Moving:true,Load:>0},"有已装车的矿料");
        var close=w.PreviewRoad(1,1,1,true)!;
        string digest=w.Digest();
        int estimated=Row(w.Forecast(close),1,1).Harvest;
        Equal(digest,w.Digest(),"预览封路不提交");
        Submit(w,close);
        Equal(estimated,Row(w.Forecast(),1,1).Harvest,"路况预测与实际一致");
        Preserved(truck,Mine(w));
        Check(w.SetRoadClosed(1,1,2,true),"矿道封闭");
        Submit(w,w.PreviewLight(.6));
        Preserved(truck,Mine(w));
        w.Step(31*Day);
        Preserved(truck,Mine(w));
        Check(w.SetRoadClosed(1,1,2,false),"恢复矿道");
        var copy=disk.Store.Load(disk.Store.Snapshot(w,"年中停工"));
        w.RunTo(Year-1);copy.RunTo(Year-1);
        Equal(truck.Load,Mine(w).Delivered,"原车仍然送达");
        SameState(w,copy,"气候与道路组合重演");
        Preserved(Mine(w),Mine(copy));
        int earned=Mine(w).Workers[1].WorkDays;
        Equal(truck.Workers[1].WorkDays,earned,"停工未虚增工分");
        w.Step(1);
        var worker=Mine(w).Workers.Single(p=>p.Id==truck.Workers[1].Id);
        Equal((long)earned,worker.CareerDays,"跨年累计经验");
        Equal(earned/60,worker.Skill,"按真实出勤计算熟练度");
        Check(worker.WorkDays==0 && !worker.Driver,"新年工分归零，保留人和经验");
        var farming=new World(Seed,CivSettings.Partnership with {BayStock=0});
        Submit(farming,farming.PreviewLight(1.12));
        var poor=Timeline.Copy(farming);
        Check(poor.SetRoadClosed(0,0,1,true),"农庄全年断运");
        int price=poor.Industry(0,0,1)!.Price;
        Check(price>100,"口粮压力抬高粮价");
        poor.FinishYear(); farming.FinishYear();
        Check(poor.SetRoadClosed(0,0,1,false),"恢复送粮");
        var relief=poor.Industry(0,0,1)!;
        Check(relief.Workers.Count(p=>p.Role=="运粮工" && !p.Sick)==1,"缺粮后增派运粮工");
        Equal(farming.Industry(0,0,1)!.Runs+1,relief.Runs,"运粮工增加一次班车");
        return $"封农庄、封矿场、降温、复通与磁盘读档后，原车 {truck.Load} 份如数送达。停工前 {earned} 工日，次年保留工号和 {worker.Skill}% 熟练加成。白湾粮价 {price} 时，次年加派一人一班。";
    }

    private static string IndustryWorkers()
    {
        var fast = new World(Seed, CivSettings.Partnership);
        var daily = new World(Seed, CivSettings.Partnership);
        int workers = 0, drivers = 0, credits = 0;
        for (int year = 1; year <= 3; year++)
        {
            fast.RunTo(year * Year - 1);
            for (int i = 0; i < 364; i++) daily.Step(Day);
            daily.Step(Day - 1);
            var ids = new HashSet<int>();
            string before = daily.Digest();
            foreach (var site in daily.Settlements)
            {
                int local = 0;
                for (int kind = 0; kind < FieldNetwork.Count; kind++)
                {
                    var live = daily.Industry(site.CivId, site.RegionId, kind);
                    var quick = fast.Industry(site.CivId, site.RegionId, kind);
                    Equal(quick == null, live == null, "快进和逐日设施一致");
                    if (live == null || quick == null) continue;
                    Check(quick.Workers.SequenceEqual(live.Workers), "工人身份、岗位、工日和贡献可重演");
                    Equal(quick.Delivered, live.Delivered, "逐日与快进送达量");
                    Check(live.Workers.Count(p => p.Driver) <= 1, "一辆车最多一名司机");
                    foreach (var worker in live.Workers)
                    {
                        Check(ids.Add(worker.Id), "同年同人不能在两个岗位领取贡献");
                        Check(worker.Name.Length > 0 && worker.Role.Length > 0, "工人具名且有岗位");
                        Check(worker.WorkDays is >= 0 and <= 365 && worker.Contribution >= 0, "工日及贡献非负");
                        if (worker.Driver)
                        {
                            Equal(live.Delivered, worker.Contribution, "司机贡献按实际送达计算");
                            if (worker.Contribution > 0) drivers++;
                        }
                        else
                        {
                            Equal(worker.Sick ? 0 : worker.WorkDays, worker.Contribution, "病休不计工分，普通工分按出勤计");
                            credits += worker.Contribution;
                        }
                        local++;
                    }
                }
                Check(local <= site.Population, "派工人数不能超过本聚落在住人口");
                workers += local;
            }
            Equal(before, daily.Digest(), "查看班次不改写模拟状态");
            daily.Step(1);
            fast.Step(1);
            SameState(fast, daily, "无人工干预时年度快进与逐日账本相同");
        }
        Check(workers > 0 && credits > 0 && drivers > 0, "有实际出勤工分和司机送达记录");
        Equal(1L, daily.NextCommandId, "自然运行未生成操作日志");
        return $"双城连续三年核对 {workers} 人次，普通岗位累计 {credits} 工分，{drivers} 人次司机按送达记功。逐日和快进年结一致。";
    }
}
