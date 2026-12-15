using Cosmos.Core;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string NaturalBalance()
    {
        var rows = new StringBuilder();
        void Measure(string label, World world, string settled)
        {
            var hunger = world.Reports.FirstOrDefault(y => y.Rows.Any(r => r.Shortage > 0));
            var people = world.Civilizations.Sum(c => c.Population);
            int migrations = world.Civilizations.Sum(c => c.Migrated);
            Equal(migrations, world.Reports.Sum(r => r.Rows.Sum(s => s.Outgoing)), "平衡表累计迁徙");
            var state = world.SocietyStart < 0 ? "未定居" : people == 0 ? "消亡" : "存续";
            var station = "—";
            if (!world.Geological)
            {
                var longer = Timeline.Copy(world);
                while (!longer.Geological && longer.Reports.Count < 100 && !longer.OrbitHistory.Any(e => e.Kind == "Launch"))
                    longer.FinishYear();
                var launched = longer.OrbitHistory.FirstOrDefault(e => e.Kind == "Launch");
                if (launched != null)
                {
                    Equal(launched.Year, longer.Station(launched.PlanetId).LaunchYear, "首次激活年与在轨项目一致");
                    station = launched.Year.ToString();
                }
            }
            rows.AppendLine($"| {label} | {world.Seed} | {settled} | {hunger?.Year.ToString() ?? "—"} | {migrations} | {station} | {people} | {state} | {world.Digest()[..12]} |");
        }

        var count = 0;
        for (int seed = Seed; seed < Seed + 10; seed++)
        {
            var world = Primordial(seed);
            world.Paused = false;
            Check(world.Life(2).Habitable, $"种子 {seed} 须有宜居区");
            world.Advance(Limit);
            // 一次长快进和逐窗口推进使用独立世界，不能靠跨过有效环境事件加速。
            var byWindow = Primordial(seed);
            while (byWindow.Geological && byWindow.Seconds < Limit)
            {
                long next = Math.Min(Limit, byWindow.NextEvolutionSeconds);
                Check(next > byWindow.Seconds, "地质时钟必须向前运行");
                byWindow.Step(next - byWindow.Seconds);
            }
            SameState(world, byWindow, $"自然样本 {seed} 逐窗口复算");
            Equal(0, world.Events.Count(e => e.CommandId != null), "自然平衡样本不含任何玩家干涉");
            Check(world.Seconds <= Limit && world.Reports.Count == 0, "到达首城或完整三千万年时停下");
            Check(!world.EvolutionLog.Any(e => e.PlanetId == 2 && e.Kind is "Dormant" or "Interrupt" or "Extinct"),
                "宜居样本不应经历失宜中断");
            if (world.Geological)
            {
                Equal(Limit, world.Seconds, "未定居组必须完整观察三千万年");
                Measure("宜居", world, "—");
                continue;
            }
            count++;
            long first = world.SocietyStart;
            Check(first == world.Seconds && world.Paused && world.Settlements.Count > 0, "首城未自动暂停");
            Check(world.EvolutionLog.Any(e => e.Kind == "Settle" && e.Seconds == first), "首城缺少定居记录");
            world.Step(30 * Year);
            for (int i = 0; i < 30; i++) byWindow.FinishYear();
            SameState(world, byWindow, $"自然样本 {seed} 逐年复算");
            Equal(30, world.Reports.Count, "首城后只观察三十个完整社会年");
            Measure("宜居", world, (first / Year).ToString());
        }
        Check(count >= 8, $"10 个固定宜居种子只有 {count} 个在 3,000 万年内定居，未达到 8 个的门槛");

        // 干热对照单独使用第 11 个种子。先给出微生物，再让所有行星失宜以检查退化。
        var hot = Primordial(Seed + 10);
        Submit(hot, hot.PreviewSeed(2, 4));
        Submit(hot, hot.PreviewOrbit(3, 2));
        Submit(hot, hot.PreviewOrbit(2, .70));
        Submit(hot, hot.PreviewLight(1.20));
        Check(hot.Biospheres.All(l => !l.Habitable), "干热实验须排除其他行星定居");
        Check(hot.Life(2).Dormant && hot.Climate(2, 4).Temperature > 30, "南谷播种后转入过热休眠");
        hot.Step(Limit);
        Check(hot.Geological && hot.Seconds == Limit && hot.Biospheres.All(l => l.Stage == LifeStage.Barren),
            "持续失宜三千万年仍应无城市、无活动生命");
        Check(hot.EvolutionLog.Any(e => e.Kind == "Extinct" && e.PlanetId == 2), "持续失宜应有灭绝记录");
        Measure("干热", hot, "—");

        var scarce = new World(Seed + 11, new CivSettings(BayStock: 0, RidgeStock: 0));
        scarce.Step(30 * Year);
        Equal(30, scarce.Reports.Count, "紧缺样本观察期");
        Check(scarce.Reports[0].Rows.All(r => r.Shortage == 4), "零库存组首年两地应各缺 4 粮");
        Measure("紧缺", scarce, "0");
        return $"""
            <!-- M6_BALANCE_BEGIN -->
            M6_BALANCE_OK seeds=10 settled={count} limit=30000000 followup=30

            | 组别 | 种子 | 首次定居年 | 首次缺粮年 | 迁出人次 | 首次建站年 | 末期人口 | 存续 | 摘要前 12 位 |
            |---|---:|---:|---:|---:|---|---:|---|---|
            {rows.ToString().TrimEnd()}

            规则 {World.RuleVersion}。十个连续种子均从原初星海无干涉起步，限时 3,000 万年，自然定居 {count}/10，门槛 8/10。每个种子分别做一次长快进和一次逐窗口复算，核对社会阶段的逐年摘要与事件编号。首次定居年按开局后经过的整年数计算。首城出现后再观察 30 个社会年，首次缺粮从社会第 1 年起计，横线表示观察期内未发生。人口和迁出汇总各文明。

            对照组不计入定居率。干热组在南谷播种后将岬海调至 0.70、远汐调至 2.00、基础光度调至 1.20，观察 3,000 万年，确认休眠与灭绝。紧缺组从白湾预设的两座已有聚落开始，期初储备均为零，观察 30 年。首次建站年取中继站首次在轨的社会年，该列单独跟踪至第 100 年。人口、迁出、存续与摘要仍取原 30 年观察终点。
            <!-- M6_BALANCE_END -->
            """;
    }

    private static string LegacyFiles()
    {
        VerifyOldFiles("M4", 1, "0.4.0", 4);
        VerifyOldFiles("M5", 2, "0.5.0", 2);
        VerifyOldFiles("M6", 3, "0.6.0", 2);
        return "核对四份 M4 格式 1、两份 M5 格式 2 和两份 M6 格式 3 样档的 SHA-256，在独立副本上尝试读入、派生和覆盖。八份均被拒绝并分别提示使用 0.4.0、0.5.0 或 0.6.0，原文件字节保持不变。";
    }

    private static void VerifyOldFiles(string stage, int format, string build, int count)
    {
        using var disk = new DiskCase();
        string oldRule = stage + ".1";
        var folder = Path.Combine(AppContext.BaseDirectory, stage + "样本");
        var manifest = File.ReadAllLines(Path.Combine(folder, "SHA256.txt"));
        Equal(count, manifest.Length, $"{stage} 原始存档样本数");
        foreach (string line in manifest)
        {
            var pair = line.Split("  ", StringSplitOptions.RemoveEmptyEntries);
            Equal(2, pair.Length, $"{stage} 样本摘要格式");
            var id = Path.GetFileNameWithoutExtension(pair[1]);
            var path = disk.Store.PathFor(id);
            var bytes = File.ReadAllBytes(Path.Combine(folder, id + ".json"));
            Equal(pair[0], Convert.ToHexString(SHA256.HashData(bytes)), $"{stage} 样本完整性");
            using var data = JsonDocument.Parse(bytes);
            Equal(format, data.RootElement.GetProperty("FormatVersion").GetInt32(), "旧档格式");
            Equal(oldRule, data.RootElement.GetProperty("RuleVersion").GetString(), "旧档规则");
            File.WriteAllBytes(path, bytes);
            var error = Throws<InvalidDataException>(() => disk.Store.Load(id), $"禁止将 {stage} 档按 {World.RuleVersion} 规则直接读入");
            Check(error.Message.Contains(oldRule) && error.Message.Contains(build)
                && error.Message.Contains(World.RuleVersion), "必须显示旧规则、适用构建与新规则");
            Throws<InvalidDataException>(() => disk.Store.Fork(id, "旧版试验"), "禁止旧版文件直接派生新规则分支");
            Throws<InvalidDataException>(() => disk.Store.Save(Primordial(), "禁止覆写", id), "旧版原文件不得覆盖");
            Check(bytes.SequenceEqual(File.ReadAllBytes(path)), "版本检查后隔离副本原始字节不变");
        }
        var list = disk.Store.List();
        Equal(count, list.Count, "旧档均应可见");
        Check(list.All(s => !s.Valid && s.Error.Contains(build)), "旧档列表需提示可用构建");
    }
}
