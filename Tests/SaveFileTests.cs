using Cosmos.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    // 每组使用测试输出目录下的新子目录。故障注入只改写本组自己生成的文件。
    private sealed class DiskCase : IDisposable
    {
        private readonly string _name = "白湾 读写回归-" + Guid.NewGuid().ToString("N");
        public string Root { get; }
        public SaveStore Store { get; }

        public DiskCase()
        {
            Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, _name));
            Directory.CreateDirectory(Root);
            Store = new SaveStore(Root);
        }

        public void Dispose()
        {
            var folder = new DirectoryInfo(Root);
            if (folder.FullName != Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, _name))
                || folder.LinkTarget != null) throw new IOException("读写回归目录改变，停止清理。");
            foreach (var file in folder.EnumerateFiles()) file.Delete();
            folder.Delete();
        }
    }

    private static T Throws<T>(Action action, string context) where T : Exception
    {
        try { action(); }
        catch (T e) { return e; }
        throw new InvalidOperationException($"{context}，预期抛出 {typeof(T).Name}");
    }

    private static void SameState(World expected, World actual, string context)
    {
        Equal(expected.Seed, actual.Seed, $"{context} 种子");
        Equal(expected.Settings, actual.Settings, $"{context} 实验参数");
        Equal(expected.Seconds, actual.Seconds, $"{context} 当前秒");
        Equal(expected.SocietyStart, actual.SocietyStart, $"{context} 社会起点");
        Equal(expected.SocialEpoch, actual.SocialEpoch, $"{context} 当前社会纪年偏移");
        Check(expected.SocialPeriods.SequenceEqual(actual.SocialPeriods), $"{context} 历次社会起止时刻");
        Equal(expected.NextEvolutionSeconds, actual.NextEvolutionSeconds, $"{context} 下个地质窗口");
        foreach (var civ in expected.Civilizations)
            Equal(expected.HomePlanet(civ.Id), actual.HomePlanet(civ.Id), $"{context} 文明母星");
        Check(expected.Biospheres.SequenceEqual(actual.Biospheres), $"{context} 生命阶段、随机状态与演化时钟");
        Check(expected.EvolutionLog.SequenceEqual(actual.EvolutionLog), $"{context} 演化记录");
        Check(expected.Developments.SequenceEqual(actual.Developments), $"{context} 科研与材料");
        Check(expected.DevelopmentHistory.SequenceEqual(actual.DevelopmentHistory), $"{context} 发展事件");
        Check(expected.Ruins.SequenceEqual(actual.Ruins), $"{context} 遗址");
        Equal(expected.Relations, actual.Relations, $"{context} 文明关系");
        Check(expected.DiplomacyHistory.SequenceEqual(actual.DiplomacyHistory), $"{context} 互助历史");
        Check(expected.Stations.SequenceEqual(actual.Stations), $"{context} 轨道设施");
        Check(expected.Proposals.SequenceEqual(actual.Proposals), $"{context} 提案评分");
        Check(expected.OrbitHistory.SequenceEqual(actual.OrbitHistory), $"{context} 建设与维护");
        Check(expected.ObservationLog.SequenceEqual(actual.ObservationLog), $"{context} 观测任务与档案");
        Check(expected.Messages.SequenceEqual(actual.Messages), $"{context} 信号、传播路径与交付状态");
        Equal(expected.NextMessageSeconds, actual.NextMessageSeconds, $"{context} 下次通信事件");
        Equal(expected.RadioRelations, actual.RadioRelations, $"{context} 跨行星关系");
        Check(expected.RadioHistory.SequenceEqual(actual.RadioHistory), $"{context} 接触、决定与回传");
        Check(expected.SkyHistory.SequenceEqual(actual.SkyHistory), $"{context} 观测台请求与结果");
        Equal(expected.NextCommandId, actual.NextCommandId, $"{context} 下个指令");
        Equal(expected.AnnualDigests.Count, actual.AnnualDigests.Count, $"{context} 年度结算次数");
        for (int i = 0; i < expected.AnnualDigests.Count; i++)
        {
            Equal(expected.AnnualDigests[i], actual.AnnualDigests[i], $"{context} 第 {i + 1} 年摘要");
            Check(expected.Reports[i].Events.Select(e => e.Id).SequenceEqual(actual.Reports[i].Events.Select(e => e.Id)),
                $"{context} 第 {i + 1} 年历史事件编号或顺序改变");
        }
        Check(expected.Bodies.SequenceEqual(actual.Bodies), $"{context} 天体及参考相位");
        Check(expected.Settlements.SequenceEqual(actual.Settlements), $"{context} 聚落账本");
        Check(expected.Civilizations.SequenceEqual(actual.Civilizations), $"{context} 文明存续指标");
        Check(expected.Memories.SequenceEqual(actual.Memories), $"{context} 文明口述");
        Check(expected.Events.Select(e => (e.Id, e.Seconds, e.CommandId)).SequenceEqual(
            actual.Events.Select(e => (e.Id, e.Seconds, e.CommandId))), $"{context} 世界事件和指令顺序");
        Check(JsonSerializer.Serialize(expected.Events) == JsonSerializer.Serialize(actual.Events), $"{context} 原始指令与天象");
        Check(JsonSerializer.Serialize(expected.Reports) == JsonSerializer.Serialize(actual.Reports), $"{context} 结算年报与前因");
        Equal(expected.Digest(), actual.Digest(), $"{context} 终点摘要");
    }

    private static string SaveFormat()
    {
        using var disk = new DiskCase();
        var world = new World(-4731, new CivSettings(true, 37, 227, .7, .25, 178, 31, 7))
            { Paused = false, OpeningRadius = 1.08 };
        world.Step(173 * Day + 901);
        Submit(world, world.PreviewOrbit(2, 1.08));
        Submit(world, world.PreviewSignal(2, 0, 1));
        Submit(world, world.PreviewAid(0, 0, 9));
        var digest = world.Digest();
        var saved = disk.Store.Save(world, "岁灯初暗 · 白湾 甲");
        Equal(digest, world.Digest(), "保存不改变世界");
        Check(saved.Valid && !saved.IsBackup && !saved.Paused, "命名档标记");
        Equal("Manual", saved.Kind, "命名档类型");
        Equal(world.Seed, saved.Seed, "存档头种子");
        Equal(world.Seconds, saved.Seconds, "存档头秒数");
        Equal(world.NextCommandId, saved.NextCommandId, "存档头指令号");
        Equal(world.BranchId, saved.BranchId, "存档头分支号");
        Check(saved.BranchId.Length > 0 && saved.ParentId == "", "根分支没有父档");
        var file = disk.Store.PathFor(saved.Id);
        using var data = JsonDocument.Parse(File.ReadAllBytes(file));
        var header = data.RootElement;
        Equal(4, header.GetProperty("FormatVersion").GetInt32(), "格式版本");
        Equal(World.RuleVersion, header.GetProperty("RuleVersion").GetString(), "规则版本");
        Equal(world.Seed, header.GetProperty("Seed").GetInt32(), "文件种子");
        Equal(SaveStore.CalculateChecksum(header), header.GetProperty("Checksum").GetString(), "存档完整性");
        var reopened = new SaveStore(disk.Root);
        Equal(saved.Name, reopened.List().Single().Name, "中文名跨实例读回");
        var copy = reopened.Load(saved.Id);
        Check(!copy.Paused, "保留运行状态");
        Equal(world.BranchId, copy.BranchId, "恢复原分支");
        Near(world.OpeningRadius, copy.OpeningRadius, "保留重开参数");
        SameState(world, copy, "年中恢复");
        var oldPreview = world.PreviewLight(1.1);
        Check(!copy.CanConfirm(oldPreview) && !copy.Confirm(oldPreview), "读档后不得沿用原世界的未确认预览");
        world.Advance(4 * Year + 7);
        copy.Advance(4 * Year + 7);
        SameState(world, copy, "非默认世界续跑");
        foreach (var id in new[] { "", "..", "../slot", "not-a-slot" })
            Throws<ArgumentException>(() => reopened.PathFor(id), "非法存档编号");
        foreach (var name in new[] { "", "   ", "折\n行", new string('甲', 49) })
            Throws<ArgumentException>(() => reopened.Save(world, name), "非法存档名");
        Equal(1, reopened.List().Count, "非法请求不得新增槽位");
        var duplicate = reopened.Save(world, saved.Name);
        Check(duplicate.Id != saved.Id && reopened.List().Count == 2, "同名新档使用独立编号");
        Equal(digest, reopened.Load(saved.Id).Digest(), "同名不能覆盖初始槽位");
        return $"格式 4、规则 {World.RuleVersion}，在中文路径写入种子 {saved.Seed}、非默认参数和第 {saved.Seconds:N0} 秒状态。重建读档器后逐字段验证，继续运行 4 年零 7 秒与原局一致。";
    }

    private static string InvalidFiles()
    {
        using var disk = new DiskCase();
        var store = disk.Store;
        var world = Winter('B');
        world.FinishYear();
        var slot = store.Save(world, "仅作破损样本");
        var path = store.PathFor(slot.Id);
        var good = File.ReadAllBytes(path);
        var before = world.Digest();
        void Reject(string label, Action<JsonObject> mutate, bool reseal = false, string? version = null, string? reason = null)
        {
            var node = JsonNode.Parse(good)!.AsObject();
            mutate(node);
            if (reseal)
            {
                using var doc = JsonDocument.Parse(node.ToJsonString());
                node["Checksum"] = SaveStore.CalculateChecksum(doc.RootElement);
            }
            File.WriteAllText(path, node.ToJsonString());
            var corrupt = File.ReadAllBytes(path);
            var error = Throws<InvalidDataException>(() => store.Load(slot.Id), label);
            Check(!string.IsNullOrWhiteSpace(error.Message), $"{label} 无错误说明");
            if (reason != null) Check(error.Message.Contains(reason), $"{label} 原因不符，实得 {error.Message}");
            if (version != null)
                Check(error.Message.Contains(version) && error.Message.Contains(World.RuleVersion),
                    $"{label} 应显示原版本号和支持的规则，实得 {error.Message}");
            var listed = store.List().Single(s => s.Id == slot.Id && !s.IsBackup);
            Check(!listed.Valid && !string.IsNullOrWhiteSpace(listed.Error), $"{label} 列表应标明失效原因");
            Check(corrupt.SequenceEqual(File.ReadAllBytes(path)), $"{label} 原文件被改写");
            Equal(before, world.Digest(), $"{label} 失败后当前世界");
        }
        Reject("格式不兼容", n => n["FormatVersion"] = 9001, version: "9001");
        Reject("规则不兼容", n => n["RuleVersion"] = "M999.2", version: "M999.2");
        Reject("校验值改变", n => n["Checksum"] = new string('0', 64));
        Reject("必需字段缺失", n => n.Remove("State"));
        Reject("无世界对象", n => n["State"] = null, true);
        Reject("种子与快照矛盾", n => n["Seed"] = Seed+1, true);
        Reject("负库存", n => n["State"]!["Settlements"]![0]!["Stock"] = -1, true);
        Reject("失效原因编号", n => n["State"]!["Reports"]![0]!["Events"]![5]!["Causes"]![0] = 99999, true);
        Reject("指令号回退", n => n["State"]!["Scheduler"]!["NextCommandId"] = 1, true);
        Reject("世界时间回退", n => n["State"]!["Seconds"] = Year - 1, true);
        Reject("历史指令号缺失", n => n["State"]!["Events"]![1]!["CommandId"] = 2, true);
        Reject("演化时钟", n => n["State"]!["Scheduler"]!["NextEvolutionSeconds"] = -1, true);
        Reject("生命随机流", n => n["State"]!["Biospheres"]![0]!["RandomState"] = 0, true);
        Reject("首城纪元", n => n["State"]!["SocietyStart"] = -1, true);
        Reject("社会时间段异常", n => n["State"]!["SocialPeriods"]![0]!["EndSeconds"] = 0, true);
        Reject("少报社会年数", n =>
        {
            var state = n["State"]!;
            state["SocialEpoch"] = -1;
            state["Reports"]!.AsArray().Clear();
            state["AnnualDigests"]!.AsArray().Clear();
        }, true, reason: "超出档案记录");
        Reject("母星错置", n => n["State"]!["HomePlanets"]![0] = 3, true);
        Reject("负材料", n => n["State"]!["Developments"]![0]!["Materials"] = -1, true);
        Reject("发展来源不存在", n => n["State"]!["DevelopmentHistory"]![0]!["SourceEventId"] = 99999, true);
        return "分别核对格式、规则、校验值和缺字段。重算校验值后再测空世界、种子冲突、负库存、无效前因、指令号和时间回退。另检查地质时钟、随机流、社会纪元、母星、材料和发展记录。版本错误显示原版本号，加载与列举均保留样本和当前世界。";
    }

    private static string RecoverBackup()
    {
        using var disk = new DiskCase();
        var store = disk.Store;
        var world = Winter('B');
        var original = store.Save(world, "北岸");
        var id = original.Id;
        var main = store.PathFor(id);
        var backup = store.PathFor(id, true);
        world.FinishYear();
        var stable = store.Save(world, "第一年末", id);
        var bytes = File.ReadAllBytes(main);
        var peer = new SaveStore(disk.Root);
        var listed = peer.List();
        var previous = listed.Single(s => !s.IsBackup);
        var previousBackup = listed.Single(s => s.IsBackup);
        var baseline = peer.Load(previous);
        world.FinishYear();
        var latest = store.Save(world, "第二年末", id, stable.RevisionId);
        Check(stable.RevisionId != latest.RevisionId, "覆盖命名槽应产生新修订");
        Check(bytes.SequenceEqual(File.ReadAllBytes(backup)), "备份不是上一次有效存档");
        var latestBytes = File.ReadAllBytes(main);
        // 同一分支、同一槽位。另一个读档器仍持有第一年末列举出来的两条记录。
        foreach (var stale in new[] { previous, previousBackup })
        {
            Throws<InvalidDataException>(() => peer.Load(stale), "另一实例更新后不能误读旧选项");
            Throws<InvalidDataException>(() => peer.Fork(stale, "过期分支"), "不能从过期选项创建分支");
        }
        Throws<InvalidDataException>(() => peer.Save(baseline, "过期覆盖", id, previous.RevisionId),
            "另一实例已更新，旧修订不能覆盖同槽新档");
        Check(latestBytes.SequenceEqual(File.ReadAllBytes(main)), "过期操作不应改写最新主档");
        Check(bytes.SequenceEqual(File.ReadAllBytes(backup)), "过期操作不应改写上一有效备份");
        var refreshed = peer.List();
        Equal(2, refreshed.Count, "过期分支请求不得写入新槽");
        SameState(world, peer.Load(refreshed.Single(s => !s.IsBackup)), "刷新后读入最新修订");
        SameState(baseline, peer.Load(refreshed.Single(s => s.IsBackup)), "刷新后读入最新备份");
        var truncated = latestBytes[..^71];
        File.WriteAllBytes(main, truncated);
        var reader = new SaveStore(disk.Root);
        Throws<InvalidDataException>(() => reader.Load(id), "截断主档不能无提示读回");
        Throws<InvalidDataException>(() => reader.Save(world, "不可覆盖损坏档", id), "禁止写穿损坏主档");
        var mainInfo = reader.List().Single(s => s.Id == id && !s.IsBackup);
        var backupInfo = reader.List().Single(s => s.Id == id && s.IsBackup);
        Check(!mainInfo.Valid && mainInfo.Error.Length > 0 && backupInfo.Valid, "区分主档和可恢复备份");
        Equal(stable.RevisionId, backupInfo.RevisionId, "备份版本号");
        SameState(baseline, reader.Load(id, true), "备份独立读取");
        var branch = reader.Fork(backupInfo, "从上次年末恢复");
        Equal(id, branch.ParentId, "恢复保留父档编号");
        Equal(stable.RevisionId, branch.ParentRevisionId, "恢复应指向上一有效修订");
        var restored = reader.Load(branch.Id);
        SameState(baseline, restored, "恢复副本");
        restored.FinishYear();
        SameState(world, restored, "从备份续跑一年");
        Check(File.ReadAllBytes(main).SequenceEqual(truncated), "恢复不能覆盖原坏档");
        Check(File.ReadAllBytes(backup).SequenceEqual(bytes), "恢复不能改写备份");
        using var standalone = new DiskCase();
        File.Copy(backup, standalone.Store.PathFor(id, true));
        Check(standalone.Store.List().Single() is { Valid: true, IsBackup: true }, "主档缺失也能列出备份");
        var separate = standalone.Store.Fork(id, "仅存备份时恢复", true);
        SameState(baseline, standalone.Store.Load(separate.Id), "仅有备份文件时仍可恢复");
        return "两个读档器先后访问同一槽位。拒绝按过期修订读档、另存分支或覆盖，刷新后能读取新主档和备份。另将主档截短 71 字节，从备份另存分支并续跑一年，结果与完整基准相同。两份原文件逐字节保持不变。";
    }
}
