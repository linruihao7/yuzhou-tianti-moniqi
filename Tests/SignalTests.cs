using Cosmos.Core;
using System.Text.Json;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string SignalCoverage()
    {
        var world = Winter('A');
        var initial = world.Digest();
        Check(World.SignalPatterns.SequenceEqual(new[] { "三短", "短短长", "长短长" }), "光序名称和顺序");
        foreach (var (planet, region, pattern) in new[]
                 { (0, 0, 0), (4, 0, 0), (2, -1, 0), (2, 12, 0), (2, 0, -1), (2, 0, 3) })
            Rejected(() => world.PreviewSignal(planet, region, pattern), "非法发光目标或节奏");
        Equal(initial, world.Digest(), "非法信号不消耗编号");
        for (int planet = 1; planet <= 3; planet++)
        for (int region = 0; region < 12; region++)
        for (int pattern = 0; pattern < 3; pattern++)
        {
            int witnesses = planet == 2 && region is 0 or 1 ? 1 : 0;
            var proposal = world.PreviewSignal(planet, region, pattern);
            Near(pattern - 1, proposal.OldValue, "上次光序应按星球和区域隔离");
            Near(pattern, proposal.Value, "当前光序");
            Check(proposal.IsSignal && !proposal.IsLight && !proposal.IsAid && !proposal.IsOrbit, "局部发光类型");
            Equal(witnesses, proposal.WitnessCount, $"行星 {planet} 区 {region} 目击预览");
            Equal(world.Climate(planet, region), world.Climate(planet, region, proposal), "局部发光不应成为调光或调轨");
            Equal(world.Position(planet), world.Position(planet, proposal), "局部发光不可改变位置");
            var entry = Submit(world, proposal);
            Equal(pattern, entry.Pattern, "实发光序");
            Equal(witnesses, entry.WitnessCount, "在场文明数量");
            Equal(witnesses, entry.Observations.Count, "独立证据数");
            if (witnesses == 0)
            {
                Check(entry.Text.Contains("没有目击者"), "空区需要明确的失败反馈");
                continue;
            }
            var memory = entry.Observations.Single();
            Equal(2, memory.PlanetId, "目击目标星");
            Equal(region, memory.RegionId, "目击区域");
            Equal(region, memory.CivId, "目击文明");
            Equal(pattern, memory.Pattern, "目击节奏");
            Check(!memory.Anomaly, "首年三种节奏不能组成跨年线索");
        }
        Equal(6, world.Memories.Count, "首年独立口述条数");
        Equal(108, world.Events.Count(e => e.Kind == "Signal"), "每次实发均有玩家侧记录");
        Equal(102, world.Events.Count(e => e.Kind == "Signal" && e.WitnessCount == 0), "空区只留世界侧记录");
        var report = world.FinishYear();
        var signals = report.Events.Where(e => e.Kind == "Signal").ToArray();
        Equal(108, signals.Length, "年报保留全部发光尝试");
        foreach (var signal in signals)
        {
            var source = world.Events.Single(e => e.Id == signal.SourceEventId);
            Equal(source.TargetId, signal.PlanetId, "历史可定位发光行星");
            Equal(source.RegionId, signal.RegionId, "历史可定位发光区域");
            Equal(source.Pattern, signal.Pattern, "历史光序保真");
            Equal(source.WitnessCount, report.Events.Count(e => e.Causes.Contains(signal.Id)),
                "每次首次发光只链接其产生的目击");
        }
        Equal(6, report.Events.Count(e => e.Kind == "Witness"), "年报独立目击条数");
        Equal(0, report.Events.Count(e => e.Kind == "Anomaly"), "年报无跨年异常");
        Equal(96, Row(report, 0, 0).Harvest, "局部信号不改变作物生产");
        return "对三颗行星的 36 区逐一发出三种光序。108 次操作中 102 次无目击者，白湾和石脊各留 3 条独立记录。所有光序均未改变气候、位置和收成。";
    }

    private static string SignalEvidence()
    {
        var world = Winter('A');
        var first = Submit(world, world.PreviewSignal(2, 0, 0)).Observations.Single();
        Equal(1, first.Year, "首条目击年份");
        Equal(0L, first.Seconds, "首条目击时刻");
        Check(!first.Anomaly && first.PreviousYear == 0, "首次独立证据不可推断异常");
        for (int i = 0; i < 10; i++)
        {
            world.Step(Day);
            var again = Submit(world, world.PreviewSignal(2, 0, 0));
            Equal(1, again.WitnessCount, "重复发送仍有目击者");
            Equal(0, again.Observations.Count, "同年同地同节奏不增加独立证据");
        }
        Equal(1, world.Memories.Count, "首年去重数量");
        world.Step(Year - world.Seconds - 1);
        var lastSecond = Submit(world, world.PreviewSignal(2, 0, 0));
        Equal(0, lastSecond.Observations.Count, "最后一秒仍属同年");
        world.Step(1);
        var otherPattern = Submit(world, world.PreviewSignal(2, 0, 2)).Observations.Single();
        Check(!otherPattern.Anomaly, "跨年变更节奏不应误判");
        var againNextYear = Submit(world, world.PreviewSignal(2, 0, 0)).Observations.Single();
        Check(againNextYear.Anomaly, "同一节奏跨年重现应形成异常");
        Equal(1, againNextYear.PreviousYear, "关联上次同地同节奏年份");
        Equal(2, againNextYear.Year, "跨年记录年份");
        Equal(Year, againNextYear.Seconds, "跨年记录精确到秒");
        Equal(0, Submit(world, world.PreviewSignal(2, 0, 0)).Observations.Count, "同年异常线索同样去重");
        var second = world.FinishYear();
        Equal(1, second.Events.Count(e => e.Kind == "Anomaly"), "第二年只产生一条异常事件");
        Equal(1, second.Events.Count(e => e.Kind == "Witness"), "第二年新节奏只产生目击事件");
        Equal(3, world.Memories.Count, "两年新证据总数");
        CheckHistory(world);

        var longGap = Winter('A');
        var old = Submit(longGap, longGap.PreviewSignal(2, 0, 1)).Observations.Single();
        longGap.Step(29 * Year);
        Check(!longGap.IsFaded(old), "相隔 29 年的记录仍有效");
        longGap.Step(Year - 1);
        Check(!longGap.IsFaded(old), "三十周年前一秒口述仍有效");
        longGap.Step(1);
        Check(longGap.IsFaded(old), "相隔 30 年未重现的记录应衰减");
        var rediscovered = Submit(longGap, longGap.PreviewSignal(2, 0, 1)).Observations.Single();
        Check(!rediscovered.Anomaly, "衰减后再次目击应重新积累证据");
        Equal(0, rediscovered.PreviousYear, "已衰减的口述不参与新假设");
        Check(longGap.IsFaded(old) && !longGap.IsFaded(rediscovered), "旧口述保持衰减，新记录单独计时");
        Equal(old, longGap.Memories[0], "衰减不得抹除原始记录");

        var repeated = Winter('A');
        var record = Submit(repeated, repeated.PreviewSignal(2, 0, 0)).Observations.Single();
        repeated.Step(1);
        Submit(repeated, repeated.PreviewSignal(2, 0, 0));
        Equal(1, repeated.Memories.Count, "一秒后的同年重现不产生独立证据");
        repeated.Step(30 * Year - 1);
        Check(!repeated.IsFaded(record), "衰减应从末次实际目击计时");
        repeated.Step(1);
        Check(repeated.IsFaded(record), "距重复目击满 30 年后衰减");
        return "第一年同一光序 12 次仅构成一条证据。跨过年界，换节奏只留目击，原节奏再现形成一条异常。单独核对间隔 29 年和 30 年的口述可信度边界。";
    }

    private static string LocalMemory()
    {
        var world = Winter('B');
        Submit(world, world.PreviewLight(1.001));
        Submit(world, world.PreviewAid(1, 1, 1));
        Equal(0, world.Memories.Count, "调轨、调光和赐粮都不应伪造闪光记忆");
        var before = Submit(world, world.PreviewSignal(2, 4, 2));
        Equal(0, before.WitnessCount, "南谷尚无居民");
        var port = Submit(world, world.PreviewSignal(2, 0, 2)).Observations.Single();
        var first = world.FinishYear();
        Equal(240, Row(first, 0, 4).Incoming, "年末迁入南谷");
        Equal(1, world.Memories.Count, "迁徙不可倒填之前的空区目击");
        var valley = Submit(world, world.PreviewSignal(2, 4, 2)).Observations.Single();
        Equal(0, valley.CivId, "南谷居民归属白湾");
        Equal(4, valley.RegionId, "南谷目击位置");
        Check(!valley.Anomaly, "不能借用旧港的异地记录");
        var ridge = Submit(world, world.PreviewSignal(2, 1, 2)).Observations.Single();
        Check(ridge.CivId == 1 && !ridge.Anomaly, "石脊不能借用白湾目击记录");
        var portNext = Submit(world, world.PreviewSignal(2, 0, 2)).Observations.Single();
        Check(portNext.Anomaly && portNext.PreviousYear == port.Year, "白湾本地的跨年证据仍有效");
        Equal(4, world.Memories.Count, "不同地点的目击记录数");
        foreach (var evidence in world.Memories)
        {
            Check(!string.IsNullOrWhiteSpace(evidence.Text), "缺少文明口述文本");
            Check(!new[] { "玩家", "上帝", "调轨", "调光", "指令", "赐粮", "1.08" }.Any(evidence.Text.Contains),
                "口述文本泄露了文明看不到的干涉");
        }
        var serialized = JsonSerializer.Serialize(world.Memories);
        Check(!new[] { "CommandId", "SourceEventId", "Intervention", "Player" }.Any(serialized.Contains),
            "文明记忆不应存放玩家指令信息");
        var idle = Winter('A');
        idle.Step(100 * Year);
        Equal(0, idle.Memories.Count, "无发光对照不得积累信号知识");
        return "南谷在迁入前无人目击，迁入后可单独记录。旧港、南谷与石脊按地点和文明隔离证据。无干涉对照推进 100 年未出现信号记忆。";
    }
}
