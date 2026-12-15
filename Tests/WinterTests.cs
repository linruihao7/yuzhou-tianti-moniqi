using System.Text;
using System.Text.Json;
using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World Winter(char mode, bool natural = false)
    {
        var world = new World(Seed, new CivSettings(NaturalPopulation: natural, BayAid: mode == 'C' ? 60 : 0));
        if (mode is 'B' or 'C')
            Check(world.Confirm(world.PreviewOrbit(2, 1.08)), $"试验 {mode} 调远");
        return world;
    }

    private static SettlementReport Row(YearReport report, int civ, int region) =>
        report.Rows.Single(row => row.CivId == civ && row.RegionId == region);

    private static string FirstWinter()
    {
        var table = new StringBuilder();
        table.AppendLine("| 试验 | 人口规则 | 白湾收成 | 援粮 | 开仓 | 余粮 | 缺口 | 迁出 | 旧港人口 | 石脊人口 | 石脊余粮 |")
             .AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var natural in new[] { false, true })
        foreach (var mode in "ABC")
        {
            var world = Winter(mode, natural);
            var label = $"{mode} / {(natural ? "自然人口" : "固定人口")}";
            Equal(2, world.Settlements.Count, $"{label} 开局聚落数");
            Equal(2, world.Civilizations.Count, $"{label} 开局文明数");
            for (int civ = 0; civ < 2; civ++)
            {
                var status = world.Civilizations.Single(c => c.Id == civ);
                var initial = world.Settlements.Single(s => s.CivId == civ);
                Equal(civ, initial.RegionId, $"{label} 归属");
                Equal(1000, initial.Population, $"{label} 开局人口");
                Equal(civ == 0 ? 24 : 150, initial.Stock, $"{label} 期初库存");
                Equal(initial.Population, status.Population, "开局人口汇总");
                Equal(initial.Stock, status.Stock, "开局库存汇总");
                Equal(0, status.ShortageYears, "开局缺粮年数");
                Equal(0, status.Migrated, "开局累积迁徙");
                Check(status.Alive && status.SettlementCount == 1, "开局存续");
            }

            var report = world.FinishYear();
            var bay = Row(report, 0, 0);
            var ridge = Row(report, 1, 1);
            Equal(1, report.Year, "首年年报");
            Equal(mode == 'A' ? 96 : 42, bay.Harvest, $"{label} 白湾收成");
            Equal(mode == 'C' ? 60 : 0, bay.Aid, $"{label} 首年白湾援粮");
            Equal(mode switch { 'A' => 4, 'B' => 24, _ => 0 }, bay.Used, $"{label} 白湾开仓");
            Equal(mode switch { 'A' => 20, 'B' => 0, _ => 26 }, bay.Remaining, $"{label} 白湾余粮");
            Equal(mode == 'B' ? 34 : 0, bay.Shortage, $"{label} 白湾缺口");
            Equal(mode == 'B' ? 240 : 0, bay.Outgoing, $"{label} 白湾迁出");
            Equal(mode == 'B' ? 760 : natural ? 1010 : 1000, bay.FinalPopulation, $"{label} 白湾港期末人口");
            Equal(bay.Harvest, ridge.Harvest, $"{label} 石脊收成");
            Equal(0, ridge.Aid, $"{label} 援粮不串账");
            Equal(mode == 'A' ? 4 : 58, ridge.Used, $"{label} 石脊开仓");
            Equal(mode == 'A' ? 146 : 92, ridge.Remaining, $"{label} 石脊余粮");
            Equal(0, ridge.Shortage + ridge.Outgoing, $"{label} 石脊无需迁出");
            Equal(natural ? 1010 : 1000, ridge.FinalPopulation, $"{label} 石脊人口");
            table.AppendLine($"| {mode} | {(natural ? "自然" : "固定")} | {bay.Harvest} | {bay.Aid} | {bay.Used} | {bay.Remaining} | {bay.Shortage} | {bay.Outgoing} | {bay.FinalPopulation} | {ridge.FinalPopulation} | {ridge.Remaining} |");
            var second = world.FinishYear();
            Equal(0, second.Rows.Sum(r => r.Aid), "首年援粮不得延续");
            Equal(2, second.Year, "次年年报");
            Equal(bay.Remaining, Row(second, 0, 0).Initial, "次年接续余粮");
            Equal(mode == 'A' ? 96 : 42, Row(second, 0, 0).Harvest, "第二年仍按暗年收成");
            Near(1, world.NaturalFactor, "结算第二年后星光应恢复");
        }
        return table.ToString();
    }

    private static string Demography()
    {
        foreach (bool natural in new[] { true, false })
        {
            var settings = new CivSettings(NaturalPopulation: natural, BayStock: 0, RidgeStock: 0, ValleyCapacity: 0);
            var world = new World(Seed, settings);
            Check(world.Confirm(world.PreviewLight(.6)), "设置极端寒潮");
            var first = Row(world.FinishYear(), 0, 0);
            Equal(100, first.Shortage, "首轮绝收");
            Equal(0, first.Births + first.Deaths, "首次缺粮不可提前减员");
            Equal(1, world.Settlements.Single(s => s.RegionId == 0).HungryYears, "连续饥荒首次记账");
            var second = Row(world.FinishYear(), 0, 0);
            Equal(natural ? 50 : 0, second.Deaths, "连续两年挨饿后减员");
            Equal(natural ? 950 : 1000, second.FinalPopulation, "饥荒后人口");
            Check(world.Confirm(world.PreviewLight(1)), "恢复基础光度");
            var third = Row(world.FinishYear(), 0, 0);
            Equal(120, third.Harvest, "正常年收成");
            Equal(0, third.Shortage + third.Deaths, "足粮年解除饥荒");
            Equal(natural ? 10 : 0, third.Births, "950 人净增 1% 取整");
            Equal(0, world.Settlements.Single(s => s.RegionId == 0).HungryYears, "足粮重置饥荒计数");
            Check(world.Confirm(world.PreviewLight(.6)), "重新变暗");
            var fourth = Row(world.FinishYear(), 0, 0);
            Check(fourth.Shortage > 0, "复发饥荒");
            Equal(0, fourth.Deaths, "不连续缺粮不可减员");
        }
        var extreme = new World(Seed, new CivSettings(BayStock: 0, RidgeStock: 0, ValleyCapacity: 0));
        Check(extreme.Confirm(extreme.PreviewLight(.6)), "持续严寒");
        extreme.Step(150 * Year);
        foreach (var civ in extreme.Civilizations)
        {
            Equal(9, civ.Population, "不足 10 人时按 5% 四舍五入为零");
            Equal(150, civ.ShortageYears, "持续饥荒年份");
            Check(civ.Alive, "余下 9 人仍存续");
        }
        return "首年绝收不减员，次年再度绝收后 1,000 人剩 950 人。恢复足粮后增加 10 人，再次缺粮时重新计时。固定人口组不发生自然增减。连续 150 年绝收的两地各剩 9 人，按 5% 取整后年减员为 0。";
    }

    private static string Migration()
    {
        var world = Winter('A');
        world.Step(Year - 1);
        var preview = world.PreviewOrbit(2, 1.08);
        var before = world.Digest();
        var projected = world.Forecast(preview);
        Equal(240, Row(projected, 0, 0).Outgoing, "年末前一秒预览迁徙");
        Equal(0, Row(world.Forecast(), 0, 0).Outgoing, "取消后预测回到 A");
        static void InvalidForecast(World owner, Preview invalid)
        {
            var previous = owner.Digest();
            try
            {
                owner.Forecast(invalid);
                throw new InvalidOperationException("不能在错误世界、失效参数或过期时刻下预测");
            }
            catch (ArgumentException)
            {
                Equal(previous, owner.Digest(), "拒绝预测不应改变摘要");
            }
        }
        InvalidForecast(world, preview with { Value = .1 });
        InvalidForecast(world, Winter('A').PreviewOrbit(2, 1.08));
        Equal(before, world.Digest(), "取消迁徙预览");
        Equal(0, world.Reports.Count, "未结算前不可写历史");
        Check(world.Confirm(preview), "提交年内调轨");
        var forecast = world.Forecast();
        Equal(1000, world.Settlements.Single(s => s.CivId == 0).Population, "预测阶段禁扣人口");
        Equal(24, world.Settlements.Single(s => s.CivId == 0).Stock, "预测阶段禁扣粮");
        var report = world.FinishYear();
        InvalidForecast(world, preview);
        Equal(Year, world.Seconds, "补齐剩余一秒");
        Equal(JsonSerializer.Serialize(forecast.Rows), JsonSerializer.Serialize(report.Rows), "预测与结算账本应一致");
        Check(forecast.Events.Select(e => (e.Id, e.Kind)).SequenceEqual(report.Events.Select(e => (e.Id, e.Kind))),
            "预测与结算的事件标识应保持一致");
        var origin = Row(report, 0, 0);
        var arrival = Row(report, 0, 4);
        Equal(4, origin.TargetId, "目的地南谷");
        Equal(240, origin.Outgoing, "首年迁出");
        Equal(0, arrival.Population, "新落点无期初人口");
        Equal(240, arrival.Incoming, "南谷迁入");
        Equal(240, arrival.FinalPopulation, "南谷期末");
        Equal(0, arrival.Harvest + arrival.Demand + arrival.Remaining, "新落点不可提前产粮、领粮");
        var digest = world.Digest();
        world.Step(0);
        world.Advance(Year);
        _ = world.Forecast();
        Equal(digest, world.Digest(), "零步、暂停和查询不重复入账");
        Equal(1, world.Reports.Count, "首年年报只写一份");
        var second = world.FinishYear();
        var bay = Row(second, 0, 0);
        var valley = Row(second, 0, 4);
        Equal(76, bay.Demand, "白湾次年需求");
        Equal(24, valley.Demand, "南谷次年需求");
        Equal(106, valley.Harvest, "南谷次年首次收成");
        Equal(82, valley.Remaining, "南谷首次余粮");
        Equal(0, bay.Initial, "白湾首年粮仓耗尽");
        Equal(0, bay.Outgoing, "南谷满员不重复迁出");
        return "年末前一秒调轨，预测阶段保留旧港 1,000 人，结算后白湾 760 人、南谷 240 人。次年分别需粮 76 和 24，南谷收获 106，剩余 82。";
    }
}
