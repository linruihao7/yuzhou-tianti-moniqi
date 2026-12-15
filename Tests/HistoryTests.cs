using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void CheckHistory(World world)
    {
        long last = 0;
        foreach (var report in world.Reports)
        {
            var known = new HashSet<long>();
            foreach (var e in report.Events)
            {
                Equal(report.Year, e.Year, "事件归属年份");
                Check(e.Id > last, $"事件 {e.Id} 编号须全局递增");
                Check(!string.IsNullOrWhiteSpace(e.Text), $"事件 {e.Id} 缺少说明");
                Check(double.IsFinite(e.OldValue) && double.IsFinite(e.Value), $"事件 {e.Id} 证据数值无效");
                var parents = e.Causes.Concat(e.Influences).ToArray();
                Check(parents.Distinct().Count() == parents.Length, $"事件 {e.Id} 重复引用前因");
                Check(parents.All(known.Contains), $"事件 {e.Id} 引用了缺失、未来或本身的记录");
                if (e.SourceEventId is long source)
                {
                    var input = world.Events.Single(entry => entry.Id == source);
                    Equal(input.Kind, e.Kind, $"原始记录 {source} 来源类型");
                    Check(input.Seconds < report.Year * Year, "不能读取晚于结算的指令");
                    Check(input.Kind != "Orbit" || input.TargetId == 2, "其他行星的轨道不影响岬海");
                }
                known.Add(e.Id);
                last = e.Id;
            }
            foreach (var row in report.Rows)
            {
                var action = report.Events.Single(e => e.Id == row.EventId);
                Equal(row.CivId, action.CivId, "行动归属");
                Equal(row.RegionId, action.RegionId, "行动地点");
                Equal(row.Choice.Kind, action.Kind, "账本与历史决策类型");
            }
        }
    }

    private static string Causes()
    {
        var world = Winter('B');
        var report = world.FinishYear();
        var events = report.Events;
        Check(events.Take(6).Select(e => e.Kind).SequenceEqual(
            new[] { "Natural", "Orbit", "Cold", "Harvest", "Shortage", "Migrate" }), "白湾事件顺序");
        for (int i = 0; i < 6; i++) Equal((long)i + 1, events[i].Id, "首年白湾事件编号");
        Near(.94, events[0].Value, "E01 自然系数");
        Near(1.08, events[1].Value, "E02 调轨半径");
        Equal(1L, events[0].SourceEventId, "自然变暗的来源");
        Equal(2L, events[1].SourceEventId, "调轨的来源");
        Check(events[2].Influences.Order().SequenceEqual(new long[] { 1, 2 }), "寒潮应同时列出自然与玩家输入");
        Near(9 + 40 * (.94 / (1.08 * 1.08) - 1), events[2].Value, "E03 温标");
        Near(42, events[3].Value, "E04 收成");
        Near(34, events[4].Value, "E05 缺口");
        Near(240, events[5].Value, "E06 迁徙人数");
        for (int i = 3; i <= 5; i++)
            Check(events[i].Causes.Contains(events[i - 1].Id), $"E0{i + 1} 必须能追溯直接前因");
        Check(!events[5].Causes.Intersect(new long[] { 1, 2 }).Any(), "迁徙不可直接归因于调轨或自然变暗");
        var bay = Row(report, 0, 0);
        Equal(events[5].Id, bay.EventId, "白湾账本定位 E06");
        Near(9, events[2].OldValue, "E03 原温标");
        Check(events.Single(e => e.Kind == "Arrive").Causes.SequenceEqual(new long[] { 6 }), "南谷接收人口须可回查 E06");
        Equal(24, bay.Initial, "E05 储备证据");
        Equal(100, bay.Demand, "E05 需求证据");
        var frozen = JsonSerializer.Serialize(report);
        Check(world.Confirm(world.PreviewLight(1.05)), "下一年调光");
        world.Step(3 * Year);
        Equal(frozen, JsonSerializer.Serialize(world.Reports[0]), "后续操作不可改写第一年证据");
        CheckHistory(world);

        var other = Winter('A');
        Check(other.Confirm(other.PreviewOrbit(1, .65)), "调动烬砂作为无关对照");
        Check(other.Confirm(other.PreviewLight(.95)), "调光作为有效输入");
        var control = other.FinishYear();
        CheckHistory(other);
        Check(control.Events.Any(e => e.Kind == "Light" && e.SourceEventId == 3), "应保留调光来源");
        Check(control.Events.All(e => e.SourceEventId != 2), "烬砂调轨不可被误记为北岸减产原因");
        var assisted = Winter('C').FinishYear();
        var aid = assisted.Events.Single(e => e.Kind == "Aid");
        Equal(0, aid.CivId, "援粮归属");
        Near(60, aid.Value, "C 局援粮证据");
        var food = assisted.Events.Single(e => e.CivId == 0 && e.Kind == "Balance");
        Check(food.Causes.Contains(aid.Id), "C 局期末余粮应关联援粮");
        Check(assisted.Events.Where(e => e.CivId == 1).All(e => !e.Causes.Contains(aid.Id)),
            "石脊不可把白湾援粮记录为前因");
        return "E06 迁出 240 人可沿 E05 缺粮 34、E04 收成 42、E03 寒潮回看 E01 自然变暗与 E02 岬海调轨。排除烬砂调轨对照，后续调光和推进不改写第一年证据。";
    }

    private static string Rehearsal()
    {
        var table = new StringBuilder();
        table.AppendLine("| 试验 | 白湾文明人口 | 白湾余粮 | 缺粮年数 | 累计迁出 | 聚落数 | 石脊文明人口 | 末年摘要前 16 位 |")
             .AppendLine("|---|---:|---:|---:|---:|---:|---:|---|");
        var endings = new HashSet<string>();
        foreach (char mode in "ABC")
        {
            var worlds = Enumerable.Range(0, 3).Select(_ => Winter(mode, true)).ToArray();
            foreach (var world in worlds)
            {
                for (int i = 1; i <= 10; i++)
                {
                    var predicted = world.Forecast();
                    var actual = world.FinishYear();
                    Equal(i, actual.Year, "第十年对照的结算年份");
                    Equal(JsonSerializer.Serialize(predicted.Rows), JsonSerializer.Serialize(actual.Rows), "逐年预演账本");
                    Equal(world.Digest(), world.AnnualDigests[i - 1], "复现面板年度摘要");
                }
                CheckHistory(world);
            }
            var first = worlds[0];
            var reports = JsonSerializer.Serialize(first.Reports);
            foreach (var replay in worlds.Skip(1))
            {
                Check(first.AnnualDigests.SequenceEqual(replay.AnnualDigests), $"试验 {mode} 逐年摘要");
                Check(reports == JsonSerializer.Serialize(replay.Reports), $"试验 {mode} 年报与事件顺序应一致");
            }
            var bay = first.Civilizations.Single(c => c.Id == 0);
            var ridge = first.Civilizations.Single(c => c.Id == 1);
            var digest = first.Digest();
            endings.Add(digest);
            table.AppendLine($"| {mode} | {bay.Population} | {bay.Stock} | {bay.ShortageYears} | {bay.Migrated} | {bay.SettlementCount} | {ridge.Population} | {digest[..16]} |");
        }
        Equal(3, endings.Count, "三组操作的末年摘要应可区分");
        return table.AppendLine().Append("每组以自然人口规则重开三次，核对全部 10 份年报、事件顺序和逐年摘要。").ToString();
    }

    private static string Ledgers()
    {
        var daily = Winter('C', true);
        var annual = Winter('C', true);
        var fast = Winter('C', true);
        fast.Paused = false;
        fast.Advance(100 * Year);
        Equal(100, fast.Reports.Count, "一次快进 100 年仍须每年结算");
        int checkedRows = 0;
        for (int i = 0; i < 100; i++)
        {
            for (var d = 0; d < 365; d++)
            {
                daily.Step(Day);
                _ = daily.Position(d % 5);
                _ = daily.Climate(d % 3 + 1, d % 12);
                if (d % 73 == 0) _ = daily.Forecast();
            }
            var opening = annual.Settlements.ToArray();
            var report = annual.FinishYear();
            VerifyFoodLedger(report);
            Equal(i + 1, report.Year, "逐年编号");
            Equal(daily.AnnualDigests[i], annual.AnnualDigests[i], $"第 {i + 1} 年日步与年步");
            Equal(daily.AnnualDigests[i], fast.AnnualDigests[i], $"第 {i + 1} 年日步与百年快进");
            var snapshot = JsonSerializer.Serialize(report);
            Check(snapshot == JsonSerializer.Serialize(daily.Reports[i]) && snapshot == JsonSerializer.Serialize(fast.Reports[i]),
                $"第 {i + 1} 年三条路径的全部账本与事件");
            Check(report.Civilizations.SequenceEqual(annual.Civilizations), "年末存续报告与实时数据");
            Equal(report.Rows.Count, report.Rows.Select(r => (r.CivId, r.RegionId)).Distinct().Count(), "同一聚落一年至多记账一次");
            foreach (var farms in report.Rows.GroupBy(row => row.RegionId))
            {
                var harvest = farms.Any(r => r.Population > 0) ? farms.First().Climate.Harvest : 0;
                Equal(harvest, farms.Sum(r => r.Harvest), "同区农地不得因多文明重复收获");
            }
            foreach (var row in report.Rows)
            {
                var origin = opening.SingleOrDefault(s => s.CivId == row.CivId && s.RegionId == row.RegionId);
                var end = annual.Settlements.SingleOrDefault(s => s.CivId == row.CivId && s.RegionId == row.RegionId);
                var label = $"第 {report.Year} 年文明 {row.CivId} 区域 {row.RegionId}";
                Equal(origin?.Population ?? 0, row.Population, $"{label} 期初人口");
                Equal(origin?.Stock ?? 0, row.Initial, $"{label} 期初库存");
                Equal((row.Population + 9) / 10, row.Demand, $"{label} 需求向上取整");
                Check(row.Harvest >= 0 && (row.Population != 0 || row.Harvest == 0), $"{label} 新落点不提前收获");
                Equal(Math.Clamp(row.Demand - row.Harvest - row.Aid - row.FoodReceived, 0, row.Initial), row.Used, $"{label} 开仓");
                var net = row.Initial + row.Harvest + row.Aid + row.FoodReceived - row.FoodSent - row.Demand;
                Equal(Math.Max(0, net), row.Remaining, $"{label} 余粮");
                Equal(Math.Max(0, -net), row.Shortage, $"{label} 缺口");
                Equal(end?.Stock ?? 0, row.Remaining, $"{label} 粮仓与账本");
                Equal(row.Population + row.Births - row.Deaths + row.Incoming - row.Outgoing,
                    row.FinalPopulation, $"{label} 人口守恒");
                Equal(end?.Population ?? 0, row.FinalPopulation, $"{label} 实际人口");
                var births = row.Shortage == 0 ? (int)Math.Round(row.Population * .01m, MidpointRounding.AwayFromZero) : 0;
                var deaths = row.Shortage > 0 && origin?.HungryYears >= 1
                    ? (int)Math.Round(row.Population * .05m, MidpointRounding.AwayFromZero) : 0;
                Equal(births, row.Births, $"{label} 年增长人数");
                Equal(deaths, row.Deaths, $"{label} 饥荒减员");
                Check(row.Births >= 0 && row.Deaths >= 0 && row.Incoming >= 0 && row.Outgoing >= 0, $"{label} 人口各项非负");
                Check(row.Outgoing * 10 <= row.Population * 3, $"{label} 迁出超过 30%");
                Equal(report.Rows.Where(r => r.CivId == row.CivId && r.TargetId == row.RegionId).Sum(r => r.Outgoing),
                    row.Incoming, $"{label} 迁入有对应迁出");
                if (row.Outgoing > 0)
                {
                    Check(row.Shortage * 5 >= row.Demand, $"{label} 迁徙未达缺口门槛");
                    Check(annual.Regions(2)[row.RegionId].Neighbors.Contains(row.TargetId), $"{label} 非邻区迁移");
                }
                if (row.Population > 0)
                {
                    VerifyScore(row.Choice);
                    VerifyScore(row.Alternative);
                }
                checkedRows++;
            }
            foreach (var civ in report.Civilizations)
            {
                var rows = report.Rows.Where(r => r.CivId == civ.Id).ToArray();
                Equal(rows.Sum(r => r.Outgoing), rows.Sum(r => r.Incoming), "文明年度净迁移应为零");
                Equal(rows.Sum(r => r.FinalPopulation), civ.Population, "文明汇总人口");
                Equal(rows.Sum(r => r.Remaining), civ.Stock, "文明汇总余粮");
                Equal(rows.Count(r => r.FinalPopulation > 0), civ.SettlementCount, "文明聚落数");
                Equal(civ.Population > 0, civ.Alive, "存续标记");
                Equal(annual.Reports.Count(y => y.Rows.Any(r => r.CivId == civ.Id && r.Shortage > 0)),
                    civ.ShortageYears, "同文明同年多地缺粮只记一年");
                Equal(annual.Reports.Sum(y => y.Rows.Where(r => r.CivId == civ.Id).Sum(r => r.Outgoing)),
                    civ.Migrated, "文明累计迁出");
            }
        }
        CheckHistory(fast);
        Equal(60, fast.Reports.Sum(y => y.Rows.Sum(r => r.Aid)), "百年援粮仅入账一次");
        Check(fast.Civilizations.Sum(c => c.Migrated) > 0, "百年对照须发生迁徙");
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", fast.AnnualDigests))));
        return $"C 局自然人口。按日单步并切换只读查询、逐年结算、一次快进百年，逐年比对全部事件、人口和粮食。复核 {checkedRows:N0} 行聚落账本与 {fast.Reports.Sum(r => r.Events.Count):N0} 条历史记录，援粮累计 60。\n\n100 条摘要以 LF 连接后的 SHA-256 为 {fingerprint}。";
    }
}
