using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void MustRefuseWrite(Action operation, string label)
    {
        try { operation(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            Check(!string.IsNullOrWhiteSpace(ex.Message), $"{label} 缺少失败说明");
            return;
        }
        throw new InvalidOperationException($"{label} 写入应被拒绝");
    }

    private static string RotateSnapshots()
    {
        using var disk = new DiskCase();
        var world = Winter('A');
        var command = world.PreviewOrbit(2, 1.08);
        var before = world.Digest();
        var obstruction = Path.Combine(disk.Root, "这里是文件");
        File.WriteAllText(obstruction, "保存失败用例");
        MustRefuseWrite(() => new SaveStore(obstruction).Snapshot(world, "无法写入的快照"), "目录被同名文件占用");
        Equal(before, world.Digest(), "快照失败不能执行待提交指令");
        Check(world.CanConfirm(command), "快照失败后仍应允许玩家选择取消或继续");
        Equal("保存失败用例", File.ReadAllText(obstruction), "错误路径中的文件不得被覆盖");

        var store = disk.Store;
        var named = store.Save(world, "命名档");
        var first = store.Snapshot(world, "调轨前");
        Submit(world, command);
        var child = store.Fork(first.Id, "保留的历史");
        var originalBytes = File.ReadAllBytes(store.PathFor(named.Id));
        using (var lockFile = File.Open(Path.Combine(disk.Root, ".cosmos.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Throws<IOException>(() => new SaveStore(disk.Root).Save(world, "模拟并发写入", named.Id), "并发写入应互斥");
        if (OperatingSystem.IsWindows())
        {
            using (var readLock = File.Open(store.PathFor(named.Id), FileMode.Open, FileAccess.Read, FileShare.Read))
                MustRefuseWrite(() => store.Save(world, "应被占用拦截", named.Id), "目标不允许替换");
            Check(originalBytes.SequenceEqual(File.ReadAllBytes(store.PathFor(named.Id))), "替换失败后原档须可用");
            Check(!Directory.EnumerateFiles(disk.Root, "*.tmp").Any(), "失败后不应遗留临时文件");
        }
        Equal(before, store.Load(first.Id).Digest(), "自动快照必须是调轨前世界");
        var history = new List<(string Id, string Digest)> { (first.Id, before) };
        for (int i = 1; i <= 11; i++)
        {
            world.Step(1);
            var old = world.Digest();
            var proposed = world.PreviewAid(0, 0, i);
            SaveSlot slot;
            if (i == 10 && OperatingSystem.IsWindows())
            {
                using var occupied = File.Open(store.PathFor(first.Id), FileMode.Open, FileAccess.Read, FileShare.Read);
                slot = store.Snapshot(world, $"赐粮前 {i}");
                Equal(old, store.Load(slot).Digest(), "最旧档占用不影响新快照");
                Check(!string.IsNullOrWhiteSpace(store.MaintenanceWarning), "轮换受阻需保留清理提示");
            }
            else slot = store.Snapshot(world, $"赐粮前 {i}");
            history.Add((slot.Id, old));
            Submit(world, proposed);
        }
        Check(string.IsNullOrEmpty(store.MaintenanceWarning), "下次写盘重试轮换应清除警告");
        var reopened = new SaveStore(disk.Root);
        var retained = reopened.List().Where(s => s.Valid && s.Kind == "Auto" && !s.IsBackup).ToArray();
        Equal(10, retained.Length, "自动快照最多保留十份");
        foreach (var (id, digest) in history.TakeLast(10)) Equal(digest, reopened.Load(id).Digest(), "保留干涉前快照");
        foreach (var old in history.Take(2)) Check(!File.Exists(reopened.PathFor(old.Id)), "旧自动快照应轮换");
        Equal(before, reopened.Load(named.Id).Digest(), "轮换不能删命名档");
        Equal(before, reopened.Load(child.Id).Digest(), "轮换不能删显式分支");
        MustRefuseWrite(() => reopened.Save(world, "不允许覆盖快照", history[^1].Id), "自动快照不可就地覆盖");
        Equal(history[^1].Digest, reopened.Load(history[^1].Id).Digest(), "禁止的更新不影响原快照");
        return "用同名文件模拟目录写入失败，核对世界与待确认指令。创建 12 个干涉前存档，重开后核对最后 10 个摘要，命名档和显式分支均保留。"
            + (OperatingSystem.IsWindows() ? "Windows 文件占用导致替换失败时原档字节一致。最旧快照被占用时新快照仍可读，下次写入重试清理成功。" : "");
    }

    private static string ForkHistory()
    {
        using var disk = new DiskCase();
        var store = disk.Store;
        var parent = Winter('A');
        var snapshot = store.Snapshot(parent, "共同起点");
        var original = File.ReadAllBytes(store.PathFor(snapshot.Id));
        var left = store.Fork(snapshot.Id, "B · 调远");
        var right = store.Fork(snapshot.Id, "C · 补粮");
        Equal(3, new[] { snapshot.BranchId, left.BranchId, right.BranchId }.Distinct().Count(), "父和两个子分支应有独立身份");
        foreach (var child in new[] { left, right })
        {
            Equal("Branch", child.Kind, "子分支类型");
            Equal(snapshot.Id, child.ParentId, "共同父档");
            Equal(snapshot.RevisionId, child.ParentRevisionId, "共同父修订");
        }
        var b = store.Load(left.Id);
        var c = store.Load(right.Id);
        SameState(parent, b, "B 分歧前");
        SameState(parent, c, "C 分歧前");
        Submit(b, b.PreviewOrbit(2, 1.08));
        SameState(parent, c, "B 操作不可触及 C");
        Submit(c, c.PreviewOrbit(2, 1.08));
        SameState(b, c, "仅调轨时应相同");
        Submit(c, c.PreviewAid(0, 0, 60));
        Equal(24, Village(b, 0, 0).Stock, "C 投放不能改写 B 库存");
        b.FinishYear();
        c.FinishYear();
        store.Save(b, left.Name, left.Id);
        store.Save(c, right.Name, right.Id);
        var reopened = new SaveStore(disk.Root);
        var reloadedB = reopened.Load(left.Id);
        var reloadedC = reopened.Load(right.Id);
        SameState(b, reloadedB, "B 年结读回");
        SameState(c, reloadedC, "C 年结读回");
        Equal(760, Village(reloadedB, 0, 0).Population, "B 首年旧港");
        Equal(240, Village(reloadedB, 0, 4).Population, "B 首年南谷");
        Equal(92, Village(reloadedB, 1, 1).Stock, "B 石脊余粮");
        Equal(1000, Village(reloadedC, 0, 0).Population, "C 首年旧港");
        Equal(26, Village(reloadedC, 0, 0).Stock, "C 白湾余粮");
        Equal(92, Village(reloadedC, 1, 1).Stock, "C 石脊余粮");
        MustRefuseWrite(() => reopened.Save(reloadedB, "跨分支覆盖", right.Id), "分支身份校验");
        Submit(reloadedB, reloadedB.PreviewSignal(2, 4, 0));
        reloadedB.FinishYear();
        SameState(c, reloadedC, "B 继续演化不能改写 C 内存");
        SameState(c, reopened.Load(right.Id), "B 继续演化不能改写 C 磁盘");
        SameState(parent, reopened.Load(snapshot.Id), "父快照保持共同起点");
        Check(original.SequenceEqual(File.ReadAllBytes(store.PathFor(snapshot.Id))), "父快照字节一致");
        return "同一份快照分出 B、C，调轨后仍一致，只有 C 追加 60 粮。重载后 B 旧港与南谷分别 760、240 人，C 旧港 1,000 人、余 26 粮，两局石脊各余 92。父档字节不变，跨分支覆盖被拒绝。";
    }

    private static string AlignCopies()
    {
        using var disk = new DiskCase();
        var early = Winter('A', true);
        var late = Winter('B', true);
        Submit(late, late.PreviewAid(0, 0, 60));
        Submit(late, late.PreviewSignal(2, 0, 0));
        early.Step(Year);
        late.FinishYear();
        Submit(late, late.PreviewSignal(2, 0, 0));
        late.Step(9 * Year);
        var one = disk.Store.Save(early, "A 第一年");
        var ten = disk.Store.Save(late, "C 第十年");
        var a = disk.Store.Load(one.Id);
        var c = disk.Store.Load(ten.Id);
        var unequal = Comparison.Compare(a, c);
        Check(!unequal.Aligned && unequal.Message.Length > 0, "年份不齐时应明确提示");
        Equal(0, unequal.LeftMetrics.Count + unequal.RightMetrics.Count, "未对齐不能给出两组指标");
        var aligned = Comparison.Compare(a, c, true);
        Check(aligned.Aligned, "应能显式对齐副本");
        Equal(10 * Year, aligned.Left.Seconds, "A 副本推进至第十年末");
        Equal(10 * Year, aligned.Right.Seconds, "C 副本保留原时刻");
        Check(aligned.FirstDifference.Length > 0 && aligned.LastDifference.Length > 0, "应指出分歧和最终差异");
        Check(aligned.Differences.Count >= 4, "两次发光、调轨与赠粮均应单列");
        var control = Winter('A', true);
        control.Step(10 * Year);
        SameState(control, aligned.Left, "A 副本与独立十年参照");
        SameState(late, aligned.Right, "C 副本与参照");
        void Metrics(World reference, IReadOnlyList<CivMetrics> rows)
        {
            Equal(2, rows.Count, "应列出两个文明");
            foreach (var civ in reference.Civilizations)
            {
                var result = rows.Single(m => m.CivId == civ.Id);
                Equal(civ.Population, result.Population, "对照人口");
                Equal(civ.Stock, result.Stock, "对照库存");
                Equal(civ.Migrated, result.Migrated, "对照迁出");
                Equal(civ.ShortageYears, result.ShortageYears, "对照缺粮年数");
                Equal(reference.Memories.Count(m => m.CivId == civ.Id && m.Anomaly), result.Anomalies, "对照异常");
                foreach (var place in reference.Settlements.Where(s => s.CivId == civ.Id))
                    Check(result.Locations.Contains(reference.Regions(2)[place.RegionId].Name), "缺少聚落位置");
            }
        }
        Metrics(control, aligned.LeftMetrics);
        Metrics(late, aligned.RightMetrics);
        var same = Comparison.Compare(control, aligned.Left);
        Check(same.Aligned && same.Differences.Count == 0, "相同操作和结算点不应出现虚假差异");
        var plain = Winter('B');
        var extra = Winter('B');
        foreach (var pair in new[] { plain, extra })
        {
            Submit(pair, pair.PreviewSignal(2, 0, 0));
            if (pair == extra) Submit(pair, pair.PreviewAid(0, 0, 60));
            Submit(pair, pair.PreviewSignal(2, 1, 2));
            Submit(pair, pair.PreviewAid(0, 0, 1));
            Submit(pair, pair.PreviewSignal(2, 0, 0));
        }
        var change = Comparison.Compare(plain, extra);
        Check(change.Differences.Single().Contains("60"), "同秒插入一笔赐粮不应错位后续相同操作");
        Equal(60, change.RightMetrics[0].Stock - change.LeftMetrics[0].Stock, "同秒即时库存差额");
        plain.Step(1);
        Check(!Comparison.Compare(plain, extra).Aligned, "同一年相差一秒也要明确对齐");
        var oneSecond = Comparison.Compare(plain, extra, true);
        Equal(1L, oneSecond.Right.Seconds, "右侧较早时应推进右副本");
        Equal(0L, extra.Seconds, "右侧原件未推进");
        aligned.Left.Step(1);
        aligned.Right.Step(1);
        SameState(early, a, "原世界未被对齐或修改");
        SameState(late, c, "对照副本独立");
        SameState(early, disk.Store.Load(one.Id), "原 A 档未改写");
        SameState(late, disk.Store.Load(ten.Id), "原 C 档未改写");
        return "不同年份先显示提示，确认后仅将 A 的副本推进至 C 的第十年末。逐文明比对人口、库存、累计迁出、缺粮年数、聚落及异常，列出四次不同操作。两侧原世界和磁盘存档均未推进。";
    }
}
