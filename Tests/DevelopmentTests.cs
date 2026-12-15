using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string Inspiration()
    {
        using var disk = new DiskCase();
        var fresh = NewCity();
        var city = fresh.Settlements.Single();
        int civ = city.CivId;
        Throws<InvalidOperationException>(() => fresh.PreviewInspire(civ), "不能跳过材料和连续盈余");
        fresh.Step(2 * Year);
        Throws<InvalidOperationException>(() => fresh.PreviewInspire(civ), "盈余未满三年");
        fresh.FinishYear();
        var original = fresh.Development(civ);
        Check(original.CanInspire && original.Required == 20, "农业研究应已符合启迪条件");
        var previous = fresh.Digest();
        var bonus = fresh.PreviewInspire(civ);
        Check(bonus.IsInspire && bonus.Amount == 5 && bonus.ProjectId == original.ProjectId, "农业启迪应提供 5 点在研进度");
        Equal(previous, fresh.Digest(), "启迪预览不影响摘要");
        Check(!fresh.Confirm(bonus with { Amount = 50 }), "拒绝篡改启迪量");
        var saved = disk.Store.Snapshot(fresh, "启迪前");
        var first = Submit(fresh, bonus);
        Equal(original.ProjectId, first.ProjectId, "指令关联研究项目");
        Equal(fresh.Civilizations[civ].Name, first.CivName, "启迪记录保存文明原名");
        Equal(original.Progress + 5, fresh.Development(civ).Progress, "农业启迪进度");
        Equal(original.Materials, fresh.Development(civ).Materials, "尚未完工不能扣材料");
        while (fresh.Development(civ).CanInspire)
        {
            var current = fresh.Development(civ);
            var proposal = fresh.PreviewInspire(civ);
            Equal(Math.Min(current.Required / 4, current.Required - current.Progress), proposal.Amount, "末次启迪不能溢出");
            Submit(fresh, proposal);
            Check(fresh.Development(civ).Progress > current.Progress, "每次启迪均应增加进度");
        }
        Equal(20, fresh.Development(civ).Progress, "满额等待年末");
        Throws<InvalidOperationException>(() => fresh.PreviewInspire(civ), "不能绕过年末验收");
        Equal(previous, disk.Store.Load(saved).Digest(), "启迪前快照未被后续操作改变");
        fresh.FinishYear();
        Equal(2, fresh.Development(civ).ProjectId, "农业通过后进入工坊");
        Equal(0, fresh.Development(civ).Progress, "当年不应同时研究工坊");
        var bay = Winter('A');
        var workshop = bay.PreviewInspire(0);
        Equal(10, workshop.Amount, "工坊启迪应为 40 的 25%");
        Submit(bay, workshop);
        Equal(0, bay.Development(1).Progress, "另一文明进度不变");
        return "未满足材料或三年盈余时不能启迪。农业每次增加至多 5 点，工坊至多 10 点。满额后等待年末验收，不提前扣料、不将多余进度转给下一项。";
    }

    private static string Industry()
    {
        var summary = new List<string>();
        foreach (bool storage in new[] { true, false })
        {
            var world = NewCity(storage);
            var site = world.Settlements.Single();
            int id = site.CivId;
            var initial = world.Development(id);
            Equal("聚落", initial.Stage, "原初首城阶段");
            Equal(storage ? 0 : 1, initial.ProjectId, "农业方向");
            Equal(0, initial.Materials, "首城没有预置材料");
            Equal(20, initial.Required, "农业研究点数");
            int agYear = 0, workshopYear = 0;
            for (int year = 1; year <= 30; year++)
            {
                var opening = world.Development(id);
                int baseline = world.Climate(site.PlanetId, site.RegionId).Harvest;
                var report = world.FinishYear();
                var row = Row(report, id, site.RegionId);
                int ratio = opening.Storage ? 10 : opening.Irrigation ? 12 : 9;
                Equal((baseline * ratio + 5) / 10, row.Harvest, "农业改良按年初阶段生效");
                var state = world.Development(id);
                var changes = world.DevelopmentHistory.Where(d => d.Year == year && d.CivId == id).ToArray();
                var progress = changes.Where(d => d.Kind is "Research" or "Complete").ToArray();
                Check(progress.Length <= 1, "每文明每年只投一项研究");
                foreach (var entry in changes)
                {
                    Equal(world.SocietyStart + year * Year, entry.Seconds, "发展事件结算秒");
                    Check(report.Events.Any(e => e.Id == entry.SourceEventId && e.CivId == id), "发展事件可定位年报");
                    Equal(entry.MaterialsBefore + entry.Produced - entry.Spent, entry.MaterialsAfter, "材料逐笔守恒");
                    Check(entry.MaterialsAfter >= 0, "材料不可为负");
                }
                Equal(opening.Materials + changes.Sum(d => d.Produced - d.Spent), state.Materials, "年度材料守恒");
                if (year < 3) Equal(0, state.Progress, "连续盈余不足不得开研");
                if (year == 3) Check(state.Progress > 0, "三个连续盈余年后应启动农业");
                if (progress.Length > 0)
                {
                    var study = progress[0];
                    Equal(opening.ProjectId, study.ProjectId, "唯一队列项目");
                    int labor = Math.Min(10, row.Population / 50);
                    Equal(Math.Min(opening.Required, opening.Progress + labor), study.Progress, "按期初人口与年度上限计算研究");
                    if (study.Kind == "Complete")
                    {
                        Equal(opening.MaterialCost, study.Spent, "完工一次扣足材料");
                        if (study.ProjectId == 2)
                        {
                            Check(agYear > 0 && year > agYear, "工坊不得跳过农业");
                            Equal(40, study.Progress, "工坊完成研究量");
                            Equal(20, study.Spent, "工坊耗材");
                            workshopYear = year;
                        }
                        else
                        {
                            Equal(20, study.Progress, "农业完成研究量");
                            Equal(10, study.Spent, "农业耗材");
                            Check(storage ? state.Storage : state.Irrigation, "农业科技落地");
                            agYear = year;
                        }
                    }
                }
                if (opening.Workshop)
                {
                    Equal("工业", state.Stage, "工业阶段");
                    Equal(20, changes.Sum(d => d.Produced), "工坊建成后的盈余材料");
                    Equal(3, state.ProjectId, "工坊完成后接续天文研究");
                    break;
                }
            }
            Check(agYear >= 3 && workshopYear > agYear && workshopYear < 30, "三十年内应自主完成农业与工业");
            summary.Add($"{initial.Project}路线在社会第 {agYear} 年完成农业，第 {workshopYear} 年建成工坊");
        }
        return string.Join("。", summary) + "。两条路线均逐年复核收成、唯一研究队列、材料与年报来源。";
    }

    private static string ResearchCosts()
    {
        var world = Winter('A');
        var initial = world.Development(0);
        Check(initial.Storage && initial.Materials == 20 && initial.Labor == 10, "农业开局与劳动力上限");
        Submit(world, world.PreviewAid(1, 1, 120));
        world.FinishYear();
        Equal(initial.Materials, world.Development(1).Materials, "外来援粮不能冒充生产盈余");
        var first = world.Development(0);
        Equal(10, first.Progress, "千人聚落每年最多 10 研究点");
        Submit(world, world.PreviewLight(.6));
        world.FinishYear();
        var famine = world.Development(0);
        Equal(first.Progress, famine.Progress, "缺粮保留已有进度");
        Equal(first.Materials, famine.Materials, "暂停研究不扣材料");
        Check(world.DevelopmentHistory.Any(d => d.CivId == 0 && d.Kind == "Pause" && d.Year == 2), "必须记录科研暂停");
        Throws<InvalidOperationException>(() => world.PreviewInspire(0), "不能绕过科研暂停");
        Submit(world, world.PreviewLight(1));
        world.FinishYear();
        var recovered = world.Development(0);
        Equal(20, recovered.Progress, "恢复足粮后从原进度继续");
        Equal(25, recovered.Materials, "单座工坊建成前每处盈余产 5 材料");
        Submit(world, world.PreviewInspire(0));
        Submit(world, world.PreviewInspire(0));
        Check(!world.Development(0).Workshop && world.Development(0).Progress == 40, "启迪满额仍待验收");
        Submit(world, world.PreviewLight(.6));
        world.FinishYear();
        Check(!world.Development(0).Workshop && world.Development(0).Progress == 40, "饥荒期间不得强行完工");
        Submit(world, world.PreviewLight(1));
        world.FinishYear();
        Check(world.Development(0).Workshop, "恢复后验收工坊");
        var completion = world.DevelopmentHistory.Single(d => d.CivId == 0 && d.Kind == "Complete");
        Equal(20, completion.Spent, "材料只在验收年扣除一次");
        Equal(10, world.Development(0).Materials, "30 材料支出 20");
        world.FinishYear();
        Equal(30, world.Development(0).Materials, "工坊次年产量提高至 20");
        return "千人聚落年度研究上限 10 点。援粮不作为自产盈余。缺粮时保留进度，即使启迪满 40 点也暂停验收，恢复后仅扣一次 20 材料，次年盈余产出由 5 提升至 20。";
    }

    private static string Territories()
    {
        var bay = Winter('B');
        Check(bay.Territory(0).SequenceEqual(new[] { 0 }), "初始白湾政区");
        bay.FinishYear();
        Check(bay.Territory(0).SequenceEqual(new[] { 0, 4 }), "迁徙后政区延伸至南谷");
        Check(bay.Territory(1).SequenceEqual(new[] { 1 }), "石脊政区保持独立");
        var expansion = bay.DevelopmentHistory.Single(d => d.Kind == "Expand");
        Equal(4, expansion.RegionId, "扩张落点");
        var world = NewCity();
        var city = world.Settlements.Single();
        int id = city.CivId;
        Submit(world, world.PreviewSignal(city.PlanetId, city.RegionId, 1));
        Submit(world, world.PreviewOrbit(2, 1.47));
        Submit(world, world.PreviewLight(.6));
        for (int i = 0; i < 150 && world.Settlements.Count > 0; i++) world.Step(Year);
        var ruin = world.Ruins.Single(r => r.CivId == id);
        Check(!world.Civilizations.Single(c => c.Id == id).Alive, "末城归零停止文明活动");
        Equal(0, world.Territory(id).Count, "遗址不再属于在住政区");
        Equal(city.RegionId, ruin.RegionId, "保留末城原址");
        Equal(world.Regions(city.PlanetId)[city.RegionId].Name, ruin.Name, "保留原地名");
        var abandoned = world.DevelopmentHistory.Single(d => d.Id == ruin.EventId);
        Equal("Ruin", abandoned.Kind, "遗址定位发展事件");
        Check(world.Reports[ruin.Year-1].Events.Any(e => e.Id == abandoned.SourceEventId), "保留最终行动");
        var lastTen = world.Reports.TakeLast(10).Select(y => Row(y, id, city.RegionId)).ToArray();
        Check(lastTen.Length == 10 && lastTen.All(r => r.Harvest == 0 && r.Shortage > 0), "末城消亡前须连续绝收断粮");
        Check(lastTen[^1].Population <= 9 && lastTen[^1].FinalPopulation == 0, "末户消亡人口");
        using var disk = new DiskCase();
        var lost = disk.Store.Save(world, "末城消亡当秒");
        SameState(world, disk.Store.Load(lost), "消亡当秒读回");
        Check(world.Geological && world.SocialEpoch == -1, "末城消亡后切回地质时钟");
        Equal(ruin.Seconds, world.Reports[^1].EndSeconds, "首段年报实际结算秒");
        Equal(ruin.Year, world.SocietyYearAt(ruin.Seconds - 1), "消亡前一秒仍属旧社会最后一年");
        Equal(0, world.SocietyYearAt(ruin.Seconds), "消亡当秒进入无人时期");
        Equal(new SocialPeriod(world.SocietyStart, ruin.Seconds, 1), world.SocialPeriods.Single(), "首个社会期正确闭合");
        Throws<InvalidOperationException>(() => world.FinishYear(), "无人地质期禁止结算空年报");
        Check(!Timeline.Jump(world, "Migrate", 100).Found, "无人地质期没有社会快进候选");
        int previous = world.DevelopmentHistory.Count;
        Equal(0, Submit(world, world.PreviewSignal(city.PlanetId, city.RegionId, 1)).WitnessCount, "遗址无人目击");
        Equal(1, world.Memories.Count, "保留聚落存在时的旧口述");
        world.Step(Year);
        Equal(previous, world.DevelopmentHistory.Count, "消亡后无新决策");
        Equal(ruin.Year, world.Reports.Count, "无人期间没有空白年报");
        var slot = disk.Store.Save(world, "末城遗址");
        SameState(world, disk.Store.Load(slot), "遗址年报读回");
        ResumeAfterCollapse(world, disk.Store, lost, ruin);
        return $"白湾迁徙后政区新增南谷。原初聚落持续绝收，在社会第 {ruin.Year} 年消亡。遗址可定位最后行动，旧口述保留，再发光无人目击。无人年代恢复地质时钟。远汐播种 400 万年后定居，接续社会第 {ruin.Year + 1} 年。跨段读档和回放均未补记空年报或复活旧聚落。";
    }

    private static void ResumeAfterCollapse(World world, SaveStore store, SaveSlot lost, Ruin ruin)
    {
        long first = world.SocietyStart;
        world.Step(211);
        Submit(world, world.PreviewOrbit(2, .70));
        Submit(world, world.PreviewLight(1));
        Submit(world, world.PreviewOrbit(3, 1.08));
        Submit(world, world.PreviewSeed(3, 4));
        long second = world.Seconds + 4 * Million;
        world.Step(3 * Million);
        Check(world.Geological && world.Life(3).Stage == LifeStage.Complex, "无人时代的另一颗行星独立演化");
        Equal(ruin.Year, world.Reports.Count, "三百万年地质时期不生成年报");
        Equal(ruin.Year, world.AnnualDigests.Count, "无人期间不记年度摘要");
        var gap = store.Save(world, "远汐演化时期");
        Check(gap.Geological && gap.SettledYears == ruin.Year, "地质间隔存档元数据保留真实年报数量");
        var afterGap = store.Load(gap);
        SameState(world, afterGap, "两个文明之间的地质期");
        world.Paused = false;
        world.Advance(Million + Year);
        Check(!world.Geological && world.Paused && world.Seconds == second, "另一颗行星定居时再次自动停表");
        Equal(first, world.SocietyStart, "历史首城时刻不改写");
        Equal(second - ruin.Year * Year, world.SocialEpoch, "只跳过无人地质年代");
        Equal(ruin.Year + 1, world.Year, "社会纪年接续");
        Equal(1, world.Day, "第二段首年从第一日开始");
        Equal(0, world.SocietyYearAt(second - 1), "再定居前一秒不属于社会年");
        Equal(world.Year, world.SocietyYearAt(second), "再定居当秒进入下一个社会年");
        Equal(2, world.SocialPeriods.Count, "第二个社会时代");
        Equal(new SocialPeriod(second, -1, ruin.Year + 1), world.SocialPeriods[1], "再定居时刻和第一年");
        Equal(3, world.Settlements.Single().PlanetId, "新城属于远汐");
        var renewed = store.Save(world, "远汐重新定居当秒");
        Check(!renewed.Geological && renewed.Year == ruin.Year + 1 && renewed.Day == 1, "再定居读档列表排除地质间隔");
        SameState(world, store.Load(renewed), "第二段起点读回");
        afterGap.Step(Million - 1);
        Check(afterGap.Geological, "最后一秒仍无居民");
        afterGap.Step(1);
        SameState(world, afterGap, "地质存档逐秒跨越再定居");
        world.Step(Year - 1);
        Equal(ruin.Year, world.Reports.Count, "新聚落须住满一年才结账");
        world.Step(1);
        var report = world.Reports[^1];
        Equal(ruin.Year + 1, report.Year, "两个社会阶段年报连续编号");
        Equal(second + Year, report.EndSeconds, "再定居后的年末绝对秒");
        Check(report.Rows.All(r => r.PlanetId == 3) && !report.Events.Any(e => e.Kind == "Signal"),
            "旧遗址空区指令和无人期记录不应进入新年账本");
        Check(world.DevelopmentHistory.Where(d => d.Year == report.Year).Any(d => d.Seconds == report.EndSeconds),
            "发展事件记入第二段的真实结算秒");
        Equal(ruin, world.Ruins.Single(), "再定居后旧遗址仍可查");
        var final = store.Save(world, "远汐复兴首个年末");
        Equal(report.Year, final.SettledYears, "存档中的实际社会年数");
        SameState(world, store.Load(final), "新社会年报读回");
        var prior = store.Load(gap);
        var aligned = Comparison.Compare(prior, world, true);
        Check(aligned.Aligned && aligned.Differences.Count == 0, "百万年地质空窗不应占用社会年对齐限额");
        SameState(world, aligned.Left, "从无人间隔对齐新社会的副本");
        Check(prior.Geological && prior.Seconds == gap.Seconds, "对齐后保留无人原档");
        var steps = Timeline.Steps(world);
        var loss = steps.Single(p => p.Kind == "Ruin");
        Equal(ruin.Seconds, loss.Seconds, "末城回放点");
        SameState(store.Load(lost), Timeline.ReplayAt(world, loss), "通过遗址反查第一段终点");
        var founding = steps.Single(p => p.Kind == "Settle" && p.PlanetId == 3);
        SameState(store.Load(renewed), Timeline.ReplayAt(world, founding), "通过远汐定居时刻回放");
        var harvest = steps.Single(p => p.Kind == "Harvest" && p.Year == report.Year);
        Equal(report.EndSeconds, harvest.Seconds, "第二段收成年报的回放秒");
        SameState(world, Timeline.ReplayAt(world, harvest), "按第二段实际年结秒回放");
        SameState(prior, Timeline.ReplayAt(world, gap.Seconds), "社会间隔定位");
    }
}
