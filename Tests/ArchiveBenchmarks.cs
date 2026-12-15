using Cosmos.Core;
using System.Diagnostics;
using System.Security.Cryptography;

namespace Cosmos.Tests;

internal static partial class Program
{
    // 故障注入只发生在本次创建的隔离目录。目标目录拒绝复用，拷贝不覆盖已有文件。
    private static int GenerateArchiveCase(string mode, string directory)
    {
        try
        {
            string target = Path.GetFullPath(directory);
            if (Directory.Exists(target) || File.Exists(target))
                throw new IOException("需指定尚不存在的新目录，已停止生成。");
            using var staging = new DiskCase();
            if (mode == "--qa04")
            {
                var sample = BrokenWinter(staging.Store);
                Copy(sample.Id, backup: false);
                Copy(sample.Id, backup: true);
                var reader = new SaveStore(target);
                var bad = reader.List().Single(s => !s.IsBackup);
                var good = reader.List().Single(s => s.IsBackup);
                Check(!bad.Valid && good.Valid, "损坏档与备份目录标记异常");
                var winter = reader.Load(good);
                var row = Row(winter.FinishYear(), 0, 0);
                Equal(240, row.Outgoing, "恢复后首年白湾迁徙");
                Console.WriteLine($"QA04_SAMPLE_OK slot={good.Id} truncated=71 backup_s={good.Seconds} " +
                    $"outgoing={row.Outgoing} digest={winter.Digest()} error={bad.Error}");
            }
            else
            {
                var (first, second) = HistoryPair(staging.Store);
                Copy(first.Id, backup: false);
                Copy(second.Id, backup: false);
                MeasureHistoryPair(target, first, second);
            }
            return 0;

            void Copy(string id, bool backup)
            {
                Directory.CreateDirectory(target);
                var path = staging.Store.PathFor(id, backup);
                var copy = Path.Combine(target, Path.GetFileName(path));
                File.Copy(path, copy, overwrite: false);
                using var stream = File.OpenRead(copy);
                Console.WriteLine($"FILE {Path.GetFileName(copy)} bytes={stream.Length} sha256={Convert.ToHexString(SHA256.HashData(stream))}");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"生成隔离样本失败 {mode}  {ex}");
            return 1;
        }
    }

    private static SaveSlot BrokenWinter(SaveStore store)
    {
        var world = Winter('B');
        world.OpeningRadius = 1.08;
        var original = store.Save(world, "白湾·分歧前");
        world.FinishYear();
        var updated = store.Save(world, "白湾·第一年", original.Id, original.RevisionId);
        using var stream = File.Open(store.PathFor(updated.Id), FileMode.Open, FileAccess.Write, FileShare.None);
        stream.SetLength(stream.Length - 71);
        return updated;
    }

    // 与 Chronicle 保持相同的独立记录口径，排除年报指令别名、重复口述和播种副本。
    private static int HistorySize(World world) =>
        world.Events.Count + world.Memories.Count + world.EvolutionLog.Count(l => l.Kind != "Seed") +
        world.Reports.Sum(r => r.Events.Count(e => e.SourceEventId == null && e.Kind is not ("Witness" or "Anomaly"))) +
        world.DiplomacyHistory.Count + world.DevelopmentHistory.Count + world.ObservationLog.Count +
        world.OrbitHistory.Count + world.RadioHistory.Count + world.SkyHistory.Count;

    private static (SaveSlot First, SaveSlot Second) HistoryPair(SaveStore store)
    {
        // 每年由两个在轨文明结算并形成收支、观测、维护与研究历史。不会向快照注入伪造记录。
        var rules = CivSettings.FarTide with { NaturalPopulation = false,
            Ecological = Environment.GetEnvironmentVariable("COSMOS_ECOLOGY_ARCHIVE")=="1" ||
                Environment.GetEnvironmentVariable("COSMOS_FRONTIER_ARCHIVE")=="1",
            Frontier = Environment.GetEnvironmentVariable("COSMOS_FRONTIER_ARCHIVE")=="1" };
        if(Environment.GetEnvironmentVariable("COSMOS_CHAPTER_ARCHIVE") is {} phase)rules=rules.Extend(int.Parse(phase));
        var world = new World(Seed,rules);
        while (HistorySize(world) < 100_000)
        {
            Check(world.Year < 20_000 && !world.Geological, "远汐长期历史未能形成");
            world.Step(100 * Year);
        }
        Console.WriteLine($"QA06_WORLD seed={Seed} years={world.Reports.Count} history={HistorySize(world)} digest={world.Digest()}");
        var first = store.Save(world, "十万·原档");
        var parent = store.Fork(first, "十万·待变更");
        var branch = store.Load(parent);
        Submit(branch, branch.PreviewAid(0, 0, 60));
        var second = store.Save(branch, "十万·分支", parent.Id, parent.RevisionId);
        return (first, second);
    }

    private static void MeasureHistoryPair(string target, SaveSlot first, SaveSlot second)
    {
        var reader = new SaveStore(target);
        var clock = Stopwatch.StartNew();
        var single = reader.Load(first);
        var loadMs = clock.Elapsed.TotalMilliseconds;
        var pairReader = new SaveStore(target);
        clock.Restart();
        var pair = Comparison.CompareSlots(pairReader,first,second);
        var pairMs = clock.Elapsed.TotalMilliseconds;
        int left = HistorySize(pair.Left), right = HistorySize(pair.Right);
        Check(left >= 100_000 && right == left + 1, "两侧独立历史记录数");
        Check(pair.Aligned && pair.Differences.Count == 1 && second.ParentId == first.Id &&
            second.ParentRevisionId == first.RevisionId, "同年分支与唯一差异");
        Equal(single.Digest(), pair.Left.Digest(), "重复读盘与对照副本");
        Equal(60, pair.RightMetrics[0].Stock - pair.LeftMetrics[0].Stock, "左、右白湾的库存差");
        Console.WriteLine($"QA06_CORE left={left} right={right} delta=60 load_ms={loadMs:F1} pair_ms={pairMs:F1} " +
            $"within_budget={loadMs < 5000 && pairMs < 10000} left_digest={single.Digest()} right_digest={pair.Right.Digest()}");
        Check(loadMs < 5000 && pairMs < 10000, "QA06 内核读档或双分支对照超过预算");
    }
}
