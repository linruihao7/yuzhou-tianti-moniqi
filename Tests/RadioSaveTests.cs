using Cosmos.Core;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string RadioTimeline()
    {
        var world = FarTide();
        world.Step(275);
        var beforeSignal = world.Digest();
        var local = Submit(world, world.PreviewSignal(3, 4, 0));
        var afterSignal = world.Digest();
        world.RunTo(Year);
        var beforeAid = world.Digest();
        Submit(world, world.PreviewAid(0, 0, 7));
        world.RunTo(2 * Year);
        var original = world.Digest();
        var steps = Timeline.Steps(world);
        var points = steps.Where(p => p.Key.StartsWith('B')).ToArray();
        Equal(5, points.Length, "应能定位发出、送达、决定、回传和收到回信");
        Check(points.Select(x => x.Kind).SequenceEqual(world.RadioHistory.Select(e => e.Kind)),
            "逐项回看顺序");
        foreach (var (point, entry) in points.Zip(world.RadioHistory))
        {
            Check(point.Key == $"B{entry.Id:00}" && point.Seconds == entry.Seconds && point.PlanetId == entry.PlanetId &&
                point.RegionId == entry.RegionId && point.CivId == entry.CivId && point.Year == entry.Year &&
                point.Text == entry.Text && !point.IsCommand && point.ThroughCommandId == 0, "通信事件的定位和来源");
            var frame = Timeline.ReplayAt(world, point);
            Check(frame.RadioHistory.Contains(entry), "回放点应已发生");
            if (entry.Kind == "Deliver") Equal(beforeSignal, frame.Digest(), "当秒先交付再处理地表发光");
            if (entry.Kind is "Reply" or "Return") Equal(beforeAid, frame.Digest(), "同秒先表决、回传，再处理赐粮");
        }
        var command = steps.Single(p => p.Key == $"W{local.Id:00}");
        Equal(afterSignal, Timeline.ReplayAt(world, command).Digest(), "同秒本地光序只在对应指令后生效");
        Equal(original, world.Digest(), "逐条重放不改变原局");

        var early = FarTide();
        early.Step(274);
        var late = FarTide();
        late.Step(10 * Year);
        var synced = Comparison.Compare(early, late, align: true);
        Check(synced.Aligned && synced.Differences.Count == 0 && early.Seconds == 274 &&
            early.Messages.Single().Status == "InFlight", "只对齐跨星通信的临时副本");
        SameState(late, synced.Left, "在途档对齐到十年后");
        var fast = FarTide();
        fast.Paused = false;
        fast.Advance(10 * Year);
        SameState(late, fast, "连续加速跨越收信、决定和回传");
        var daily = FarTide();
        for (int i = 0; i < 3650; i++) daily.Step(Day);
        SameState(late, daily, "逐日经过全部秒级信号");
        CheckAnnualArrival();
        return "时间轴五步逐项定位。首封送达同秒发光、回传同秒赐粮，均能还原指令前后的差别。另将来信安排在年界整秒到达，议会等到再下一次年结才决定。十年加速、逐日单步、在途档副本对齐均一致。";
    }

    private static void CheckAnnualArrival()
    {
        // 先用两个开局轨道的周期直接求出能让信号在年界整秒送达的发射时刻。
        var initial = FarTide();
        double Angle(int planet, long t)
        {
            var b = initial.Bodies[planet];
            return b.Phase + Math.Tau * (t - b.EpochSeconds) / (b.PeriodDays * Day);
        }
        int flight = Enumerable.Range(275, 1001).Single(delay =>
        {
            long tick = Year - delay;
            double angle = Angle(2, tick) - Angle(3, tick);
            return Math.Ceiling(Math.Sqrt(1 + 1.55 * 1.55 - 3.1 * Math.Cos(angle)) * 500) == delay;
        });
        var late = new World(Seed, CivSettings.FarTide with { FirstTransmissionSeconds = Year - flight });
        late.RunTo(Year - flight);
        VerifyRoute(late, late.Messages.Single());
        Equal(Year, late.NextMessageSeconds, "年界送达夹具");
        late.Step(flight);
        Check(late.RadioHistory.Last() is { Kind: "Deliver", Seconds: Year, Year: 2 } &&
            late.Messages.Count == 1 && late.Reports.Count == 1, "年界先结算，再交付");
        Equal(late.Digest(), late.AnnualDigests.Single(), "年度摘要包含同秒交付");
        late.FinishYear();
        Equal(2 * Year, late.RadioHistory.Single(e => e.Kind == "Reply").Seconds, "下一年才答复年界整秒的来信");
    }

    private static string RadioIntegrity()
    {
        using var disk = new DiskCase();
        var world = FarTide();
        world.RunTo(Year);
        var slot = disk.Store.Save(world, "回传途中");
        var path = disk.Store.PathFor(slot.Id);
        var original = File.ReadAllBytes(path);
        using (var data = JsonDocument.Parse(original))
        {
            var queue = data.RootElement.GetProperty("State").GetProperty("Scheduler");
            Equal(world.NextMessageSeconds, queue.GetProperty("NextMessageSeconds").GetInt64(), "调度器最近到达秒");
            Equal(world.Messages[1].Id, queue.GetProperty("InFlight").EnumerateArray().Single().GetInt64(), "只保存回传在途编号");
            Equal(world.Messages[1].Id + 1, queue.GetProperty("NextMessageId").GetInt64(), "新信编号");
        }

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

        Reject("队列内重复回传", s => s["Scheduler"]!["InFlight"]!.AsArray().Add(2));
        Reject("已消费消息重入", s => s["Scheduler"]!["InFlight"]!.AsArray().Add(1));
        Reject("过期表决重入", s => s["Scheduler"]!["AwaitingDecision"]!.AsArray().Add(1));
        Reject("消息编号回退", s => s["Scheduler"]!["NextMessageId"] = 2);
        Reject("下一投递秒错误", s => s["Scheduler"]!["NextMessageSeconds"] = Year - 1);
        Reject("发射坐标不符", s => s["Messages"]![1]!["FromX"] = 101);
        Reject("改写到达秒", s => s["Messages"]![1]!["ArrivalSeconds"] = Year);
        Reject("伪造消息来源", s => s["Messages"]![1]!["ReplyToId"] = 2);
        Reject("证据链循环", s => s["RadioHistory"]![2]!["PreviousId"] = 3);
        Reject("关系超限", s => s["RadioRelations"]!["Trust"] = 9999);
        File.WriteAllBytes(path, original);
        var branch = disk.Store.Load(disk.Store.Fork(slot, "回传副本"));
        branch.RunTo(branch.NextMessageSeconds);
        Check(branch.Messages.Count == 2 && branch.Messages.All(m => m.Status == "Delivered"), "分支回传只送达一次");
        SameState(world, disk.Store.Load(slot), "原档仍在回传途中");
        Check(File.ReadAllBytes(path).SequenceEqual(original), "副本续跑不更改原档");
        return "在测试副本中重算完整性校验值，仍能阻止已交付消息重入、重复回传、重复表决、调度器与证据链损坏等十种异常。原始回传档另开分支后，分支送达，原档保持在途。";
    }

    private static string RadioSaves()
    {
        using var disk = new DiskCase();
        var baseline = FarTide();
        baseline.RunTo(275);
        string delivered = baseline.Digest();
        baseline.RunTo(Year);
        long arrival = baseline.Messages[1].ArrivalSeconds;
        baseline.RunTo(arrival);
        var silent = FarTide(cautious: true);
        silent.RunTo(arrival);
        Check(silent.RadioHistory.Last().Kind == "Silence" && silent.Messages.Count == 1 &&
            silent.Digest() != baseline.Digest(), "谨慎组同一秒终点");
        var checkpoints = new[]
        {
            (0L, "开局发出"), (1L, "发射后一秒"), (274L, "送达前一秒"), (275L, "首封送达"),
            (276L, "到达后一秒"), (Year - 1, "决定前一秒"), (Year, "决定与回传"),
            (Year + 1, "回传后一秒"), (arrival - 1, "回信到达前一秒"), (arrival, "收到回信")
        };
        var rows = new StringBuilder();
        var run = FarTide();
        int count = 0;
        foreach (var (tick, name) in checkpoints)
        {
            run.RunTo(tick);
            var slot = disk.Store.Save(run, name);
            var reopened = new SaveStore(disk.Root).Load(slot);
            SameState(run, reopened, $"{name} 原状态");
            SameState(run, Timeline.ReplayAt(baseline, tick), $"{name} 同秒回放");
            Equal(tick < Year ? 1 : 2, run.Messages.Count, "此刻发射数");
            int received = run.Messages.Count(m => m.Status == "Delivered");
            Equal(tick < 275 ? 0 : tick < arrival ? 1 : 2, received, "此刻已送达数");
            reopened.RunTo(arrival);
            SameState(baseline, reopened, $"{name} 续跑至收到回信");
            Check(reopened.Messages.Count == 2 && reopened.Messages.Count(m => m.ReplyToId.HasValue) == 1 &&
                reopened.RadioHistory.Count(e => e.Kind == "Reply") == 1 &&
                reopened.RadioHistory.Count(e => e.Kind == "Receive") == 1, "开局至回信只允许一次表决与一次回传");
            rows.AppendLine($"| {++count} | {tick} | {name} | {run.Messages.Count} | {received} | {reopened.Digest()[..12]} |");
            reopened.Step(3 * Year);
            Check(reopened.Messages.Count == 2 && reopened.RadioHistory.SequenceEqual(baseline.RadioHistory),
                "续跑三年无重复或循环回复");
        }
        var quietCopy = new SaveStore(disk.Root).Load(disk.Store.Save(silent, "沉默后续跑"));
        quietCopy.Step(3 * Year);
        Check(quietCopy.Messages.Count == 1 && quietCopy.RadioHistory.SequenceEqual(silent.RadioHistory),
            "沉默读回后不能再次表决");
        Equal(10, count, "通信磁盘断点数量");
        return $"""
            <!-- M7_RADIO_BEGIN -->
            M7_RADIO_OK seed={Seed} checkpoints={count} send=0 deliver=275 decision={Year} receive={arrival} replies=1 duplicates=0
            M7_RESULTS delivered={delivered} replied={baseline.Digest()} silent={silent.Digest()}

            | 断点 | 时刻（秒） | 节点 | 总信数 | 已送达数 | 续跑至回信到达时的摘要前 12 位 |
            |---:|---:|---|---:|---:|---|
            {rows.ToString().TrimEnd()}

            每个断点通过新存档器读入，与同秒回放逐项核对。续跑至收信后比对原始坐标、消息编号、关系、决策、历史及世界摘要。再过三年无重复表决或重复回信。沉默组在相同终点另存后继续三年也没有回传。
            <!-- M7_RADIO_END -->
            """;
    }
}
