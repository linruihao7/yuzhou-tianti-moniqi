using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World Distant(CivSettings settings)
    {
        var world = new World(Seed, settings);
        Check(world.Confirm(world.PreviewOrbit(2, 1.08)), "调至 1.08");
        return world;
    }

    private static string Allocation()
    {
        foreach (var (stock, capacity, expected) in new[]
                 { (38, 240, 240), (39, 240, 0), (24, 0, 0), (24, 1, 1), (24, 10000, 300) })
        {
            var world = Distant(new CivSettings(BayStock: stock, ValleyCapacity: capacity));
            var report = world.FinishYear();
            var bay = Row(report, 0, 0);
            Equal(58 - stock, bay.Shortage, "迁移门槛实测缺口");
            Equal(expected, bay.Outgoing, $"库存 {stock}、容量 {capacity} 的迁出人数");
            Equal(expected == 0 ? -1 : 4, bay.TargetId, "迁移落点");
            Equal(expected, report.Rows.Sum(r => r.Incoming), "应迁人数等于迁入人数");
            Equal(expected == 0 ? 0 : 1, report.Events.Count(e => e.Kind == "Migrate"), "无落点不得生成迁徙");
        }

        // 两座初始城不共享邻区，直接对结算器使用的分配函数构造竞争。
        Check(World.Allocate(240, 300, 100).SequenceEqual(new[] { 180, 60 }), "按 3:1 比例分配");
        Check(World.Allocate(241, 300, 300).SequenceEqual(new[] { 121, 120 }), "按固定编号分配余数");
        Check(World.Allocate(17, 0, 100, 100).SequenceEqual(new[] { 0, 9, 8 }), "零请求不可获配余数");
        Check(World.Allocate(0, 0, 0).SequenceEqual(new[] { 0, 0 }), "空申请");
        Check(World.Allocate(int.MaxValue, int.MaxValue, int.MaxValue)
            .SequenceEqual(new[] { 1_073_741_824, 1_073_741_823 }), "大额请求的比例计算不得溢出");
        Rejected(() => World.Allocate(-1, 1), "负容量");
        Rejected(() => World.Allocate(1, -1), "负迁出请求");
        for (var a = 0; a <= 12; a++)
        for (var b = 0; b <= 12; b++)
        for (var capacity = 0; capacity <= 24; capacity++)
        {
            var actual = World.Allocate(capacity, a, b);
            Equal(2, actual.Length, "分配结果数量");
            Equal(Math.Min(capacity, a + b), actual.Sum(), "分配总量");
            Check(actual[0] >= 0 && actual[0] <= a && actual[1] >= 0 && actual[1] <= b, "分配不可超出请求");
            if (a + b > capacity)
            {
                Equal(capacity * b / (a + b), actual[1], "低优先级请求取整");
                Equal(capacity - actual[1], actual[0], "固定顺序分配余数");
            }
        }
        return "缺口 19% 不迁，20% 可迁。南谷容量 0、1、240、10,000 时分别迁出 0、1、240、300 人。直接复核分配函数的 4,225 组双请求和三方余数案例。";
    }

    private static void VerifyScore(DecisionOption option)
    {
        Check(!string.IsNullOrWhiteSpace(option.Reason), $"{option.Kind} 缺少理由");
        Check(option.Score is >= 0 and <= 100, $"{option.Kind} 超出评分区间");
        if (!option.Available || option.Kind == "Arrive") return;
        Check(new[] { option.Survival, option.Preference, option.Experience, option.Cost }
            .All(x => x is >= 0 and <= 1), $"{option.Kind} 评分因子应归一");
        var expected = Math.Clamp(10 + option.Survival * 50 + option.Preference * 25
            + option.Experience * 15 - option.Cost * 10, 0, 100);
        Near(expected, option.Score, $"{option.Kind} 行动评分");
    }

    private static string Culture()
    {
        var original = Winter('B').FinishYear();
        var bay = Row(original, 0, 0);
        var ridge = Row(original, 1, 1);
        Equal("Migrate", bay.Choice.Kind, "白湾选择迁徙");
        Equal("Open", ridge.Choice.Kind, "石脊开仓");
        Check(bay.Alternative.Available && bay.Choice.Score > bay.Alternative.Score, "白湾须有被否决的可行备选");
        Check(!ridge.Alternative.Available && ridge.Alternative.Kind == "Migrate", "石脊足粮，迁徙不满足条件");
        var swapped = Distant(new CivSettings(false, 150, 24, .15, .85)).FinishYear();
        var swappedBay = Row(swapped, 0, 0);
        var swappedRidge = Row(swapped, 1, 1);
        Equal("Open", swappedBay.Choice.Kind, "交换后白湾应开仓");
        Equal(92, swappedBay.Remaining, "交换后白湾余粮");
        Equal("Migrate", swappedRidge.Choice.Kind, "交换后石脊应迁徙");
        Equal(5, swappedRidge.TargetId, "石脊应选邻区麦野");
        Equal(swappedRidge.Outgoing, Row(swapped, 1, 5).Incoming, "石脊迁徙守恒");

        // 独立改变文化，保持同一处的储备和环境不变，避免仅验证仓储差异。
        var low = Row(Distant(new CivSettings(false, BayPreference: 0)).Forecast(), 0, 0);
        var high = Row(Distant(new CivSettings(false, BayPreference: 1)).Forecast(), 0, 0);
        DecisionOption MigrationOption(SettlementReport r) => r.Choice.Kind == "Migrate" ? r.Choice : r.Alternative;
        var lowMove = MigrationOption(low);
        var highMove = MigrationOption(high);
        Check(lowMove.Available && highMove.Available, "偏好不应改变迁徙资格");
        Check(highMove.Score > lowMove.Score, "仅改变迁徙偏好应改变评分");
        var tie = Row(Distant(new CivSettings(false, BayPreference: .34)).Forecast(), 0, 0);
        Near(tie.Choice.Score, tie.Alternative.Score, "首年同分样例");
        Equal("Open", tie.Choice.Kind, "首年同分按固定编号");
        var repeat = Distant(new CivSettings(false, BayPreference: .33, ValleyCapacity: 370));
        Equal(300, Row(repeat.FinishYear(), 0, 0).Outgoing, "迁徙同分样例首年");
        var repeatTie = Row(repeat.FinishYear(), 0, 0);
        Near(repeatTie.Choice.Score, repeatTie.Alternative.Score, "次年同分样例");
        Equal(70, repeatTie.Outgoing, "同分沿用上年迁徙方案");
        foreach (var row in new[] { bay, ridge, swappedBay, swappedRidge, low, high })
        {
            VerifyScore(row.Choice);
            VerifyScore(row.Alternative);
        }
        return $"默认白湾迁往南谷、石脊开仓。对换储备和偏好后白湾留守，石脊迁往麦野。仅将白湾迁徙偏好由 0 调至 1，迁徙评分由 {lowMove.Score:F2} 变为 {highMove.Score:F2}。";
    }

    private static string Parameters()
    {
        var defaults = new CivSettings();
        var original = new World(Seed);
        var initial = original.Digest();
        foreach (var settings in new[]
        {
            defaults with { BayStock = -1 }, defaults with { RidgeStock = 1_000_001 },
            defaults with { BayStock = 1_000_001 }, defaults with { RidgeStock = -1 },
            defaults with { BayAid = -1 }, defaults with { RidgeAid = 201 },
            defaults with { BayAid = 201 }, defaults with { RidgeAid = -1 },
            defaults with { ValleyCapacity = -1 }, defaults with { ValleyCapacity = 10_001 },
            defaults with { RidgePreference = double.NaN }, defaults with { BayPreference = double.PositiveInfinity },
            defaults with { RidgePreference = -.01 }, defaults with { BayPreference = 1.01 }
        }) Rejected(() => _ = new World(Seed, settings), "非法开局参数");

        var legal = new CivSettings(false, 0, 1_000_000, 0, 1, 10_000, 200, 200);
        var changed = new World(Seed, legal);
        Equal(legal, changed.Settings, "边界参数保真");
        var first = changed.FinishYear();
        Equal(400, first.Rows.Sum(r => r.Aid), "两地首年独立援粮");
        Equal(196, Row(first, 0, 0).Remaining, "初粮 0 加援粮");
        Equal(1_000_196, Row(first, 1, 1).Remaining, "初粮上限只作用于开局");
        Equal(0, changed.FinishYear().Rows.Sum(r => r.Aid), "援粮只生效一次");
        foreach (var setting in new[]
        {
            defaults with { BayPreference = .23 }, defaults with { RidgePreference = .8 },
            defaults with { BayAid = 1 }, defaults with { RidgeAid = 1 },
            defaults with { NaturalPopulation = false }, defaults with { ValleyCapacity = 0 }
        }) Check(initial != new World(Seed, setting).Digest(), "影响未来结果的参数应进入摘要");
        Equal(defaults, original.Settings, "不同世界参数不可串改");
        Equal(initial, original.Digest(), "试验对照组未被其他世界改写");
        return "14 组非法参数被拒绝，验证储备、首年援粮、偏好和南谷容量边界。相同种子不同规则的世界分别记账，预设改动进入摘要。";
    }
}
