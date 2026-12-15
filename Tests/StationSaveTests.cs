using Cosmos.Core;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static int _testedOrbitBreaks;

    private static string StationSaves()
    {
        // 建台前口述，建台后再次目击和按期复测。发光不提供任何工程资源。
        static void Through(World w, long target)
        {
            foreach (long at in new[] { 17L, 2 * Year + 17, 4 * Year + 17 })
            {
                if (at <= w.Seconds || at > target) continue;
                w.Step(at - w.Seconds);
                Submit(w, w.PreviewSignal(2, 0, 2));
            }
            w.Step(target - w.Seconds);
        }

        using var disk = new DiskCase();
        var full = Partnership();
        Through(full, 16 * Year);
        Check(full.Station(2).Active && full.Station(2).LaunchYear == 13, "建站断点基准应已在轨");
        Check(full.ObservationLog.Any(e => e.Kind == "Result") && full.OrbitHistory.Any(e => e.Kind == "Maintenance"),
            "断点续跑需覆盖复测和维护");
        var checkpoints = new[]
        {
            (Year - 1, "互助前一秒"), (Year, "首笔运粮后"), (2 * Year, "建台和旧口述入档"),
            (2 * Year + 17, "第二次独立目击"), (6 * Year, "轨道工程研究验收"), (7 * Year, "合作提案"),
            (8 * Year, "第一期出资"), (12 * Year, "达到一百材料"), (13 * Year - 1, "激活前一秒"), (13 * Year, "首次在轨")
        };
        var run = Partnership();
        var rows = new StringBuilder();
        rows.AppendLine("| 断点 | 时刻（秒） | 节点 | 累计投入 | 续跑至第 16 年的摘要前 12 位 |")
            .AppendLine("|---:|---:|---|---:|---|");
        foreach (var (at, label) in checkpoints)
        {
            Through(run, at);
            var slot = disk.Store.Save(run, label);
            var reopened = new SaveStore(disk.Root).Load(slot);
            SameState(run, reopened, $"{label} 原状态");
            SameState(run, Timeline.ReplayAt(full, at), $"{label} 时间轴还原");
            Through(reopened, full.Seconds);
            SameState(full, reopened, $"{label} 续跑至维护期");
            Equal(1, reopened.OrbitHistory.Count(e => e.Kind == "Launch"), "只激活一次");
            Equal(3, reopened.Memories.Count, "口述不漏记或重记");
            Equal(100, reopened.OrbitHistory.Where(e => e.Kind == "Contribute").Sum(e => e.Amount), "贡献不漏扣或重扣");
            rows.AppendLine($"| {++_testedOrbitBreaks} | {at} | {label} | {run.Station(2).Invested} | {reopened.Digest()[..12]} |");
        }
        Equal(10, _testedOrbitBreaks, "建站实际磁盘断点数量");
        CheckTamperedOrbit(full);
        return rows.AppendLine().Append("各断点均通过独立存档器读取，与同秒回放一致。续跑至第 16 年核对全部年报、事件编号、观测证据、材料与摘要。重复激活、重复扣款、重复口述均为零。重新封存校验值后，篡改外交、观测或工程记录的测试档仍被拒绝。").ToString();
    }

    private static void CheckTamperedOrbit(World world)
    {
        using var disk = new DiskCase();
        var slot = disk.Store.Save(world, "仅作 M6 数据异常样本");
        string path = disk.Store.PathFor(slot.Id);
        var original = File.ReadAllBytes(path);
        void Reject(string label, Action<JsonNode> change)
        {
            var root = JsonNode.Parse(original)!;
            change(root["State"]!);
            using var document = JsonDocument.Parse(root.ToJsonString());
            root["Checksum"] = SaveStore.CalculateChecksum(document.RootElement);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(root);
            File.WriteAllBytes(path, bytes);
            Throws<InvalidDataException>(() => disk.Store.Load(slot.Id), label);
            Check(File.ReadAllBytes(path).SequenceEqual(bytes), $"{label} 不改异常档");
        }
        Reject("信任超限", state => state["Relations"]!["Trust"] = 101);
        Reject("外交金额乱改", state => state["DiplomacyHistory"]![1]!["Amount"] = 99999);
        Reject("虚构档案观测日期", state => state["ObservationLog"]![0]!["ObservedSeconds"] = -100);
        Reject("建站进度越界", state => state["Stations"]![1]!["Invested"] = 101);
        Reject("工程流水编号断裂", state => state["OrbitHistory"]![0]!["Id"] = 9999);
    }

    private static string CooperativeRuns()
    {
        var rows = new StringBuilder();
        World? baseline = null;
        for (int run = 1; run <= 3; run++)
        {
            var world = Partnership();
            world.Paused = false;
            world.Advance(13 * Year);
            var station = world.Station(2);
            Check(station.Active && station.Visible && station.Joint && station.LaunchYear == 13,
                $"合作预设第 {run} 次快进至首次激活");
            Check(world.CanTransmit(0) && world.CanTransmit(1), "双方都具备通信能力");
            Equal(0, world.Events.Count(e => e.CommandId.HasValue), "未提交玩家指令");
            var payments = world.OrbitHistory.Where(e => e.Kind == "Contribute").ToArray();
            int bay = payments.Where(e => e.CivId == 0).Sum(e => e.Amount);
            int ridge = payments.Where(e => e.CivId == 1).Sum(e => e.Amount);
            Check(bay == 50 && ridge == 50 && station.Invested == bay + ridge, "双方出资与工程进度");
            if (baseline != null) SameState(baseline, world, $"独立快进第 {run} 次");
            baseline = world;
            rows.AppendLine($"| {run} | {world.Seed} | {station.LaunchYear} | {bay} | {ridge} | {station.Invested} | {world.Digest()} |");
        }
        Equal(10, _testedOrbitBreaks, "磁盘续跑须先通过");
        return $"""
            <!-- M6_COOP_BEGIN -->
            M6_COOP_OK seed={Seed} runs=3 checkpoints={_testedOrbitBreaks}

            | 快进 | 种子 | 首次在轨年 | 白湾出资 | 石脊出资 | 累计投入 | 终点摘要 |
            |---:|---:|---:|---:|---:|---:|---|
            {rows.ToString().TrimEnd()}

            每次从合作预设独立创建世界。初始白湾存粮 0、石脊 240，双方各有一座工坊及 70 材料。未发出玩家指令，一次快进 13 年，在激活秒比对完整状态。内核已核对站体标记、所属文明与通信资格，镜头选择由客户端验证。
            <!-- M6_COOP_END -->
            """;
    }
}
