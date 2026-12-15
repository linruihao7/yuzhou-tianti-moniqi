using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string Observatory()
    {
        var world = Partnership();
        foreach (var id in new[] { 0, 1 })
        {
            var state = world.Development(id);
            Check(state.Workshop && !state.Observatory && !state.Communication && !state.OrbitalEngineering,
                "工业合作开局只能预置工坊");
            Equal(3, state.ProjectId, "先研究天文");
            Equal(70, state.Materials, "合作预设的每方期初材料");
            Check(state.Required == 20 && state.MaterialCost == 20, "天文项目门槛");
        }
        world.Step(2 * Year - 1);
        Check(world.Developments.All(d => !d.Observatory && d.Progress == 10),
            "第一年研究十点，第二年最后一秒仍待验收");
        Check(world.ObservationLog.Count == 0, "未建成观测台不得产出任务");
        world.Step(1);
        foreach (int id in new[] { 0, 1 })
        {
            var state = world.Development(id);
            Check(state.Observatory && state.ProjectId == 4 && state.Progress == 0, "验收天文后解锁通信");
            Equal(50, state.Materials, "无自产盈余的前两年只扣天文材料");
            var project = world.DevelopmentHistory.Single(d => d.CivId == id && d.Kind == "Complete");
            Check(project.Spent == 20 && project.ProjectId == 3 && project.Year == 2 && project.Progress == 20,
                "天文完工一次扣除 20 材料");
            var built = world.ObservationLog.Single(e => e.CivId == id && e.Kind == "Observatory");
            Check(built.Year == 2 && built.Seconds == project.Seconds && built.PlanetId == 2,
                "建台时刻与研究完工一致");
            Equal(project.Id, built.DevelopmentId, "观测台回查天文材料支出");
        }
        world.Step(20 * Year);
        Check(world.ObservationLog.All(e => e.Kind is "Observatory" or "Survey"),
            "无玩家信号的自动观测不得产生虚假目击");
        foreach (int civ in new[] { 0, 1 })
            Check(world.ObservationLog.Any(e => e.Kind == "Survey" && e.CivId == civ && e.PlanetId == 2),
                "无玩家信号时也须产生天文观测任务");
        Equal(0, world.Memories.Count, "天文观测不冒充口述");
        Equal(0, world.Events.Count(e => e.CommandId.HasValue), "自然建台无玩家指令");
        Check(world.ObservationLog.All(e => !string.IsNullOrWhiteSpace(e.Text)
            && !e.Text.Contains("玩家") && !e.Text.Contains("指令")), "天文记录不泄漏玩家身份或指令");
        return "合作双方从工坊起步，每方持有 70 材料。第 2 年末各消耗 20 完成天文，建成观测台并转入通信研究。无玩家干涉时仍能独立观测，没有虚构口述、光序或操作者。";
    }

    private static string ArchiveSignals()
    {
        using var disk = new DiskCase();
        var world = Partnership();
        var story = Submit(world, world.PreviewSignal(2, 0, 1)).Observations.Single();
        Submit(world, world.PreviewSignal(2, 0, 1));
        Submit(world, world.PreviewSignal(2, 5, 1));
        world.FinishYear();
        Check(world.ObservationLog.Count == 0, "第一年只有口述，没有提前建台");
        world.FinishYear();
        var first = world.ObservationLog.Single(e => e.Kind == "Archive");
        Check(first.CivId == 0 && first.PlanetId == 2 && first.RegionId == 0 && first.Pattern == 1,
            "建台时只收录同文明同地点的目击");
        Check(first.ObservedSeconds == story.Seconds && first.ObservedYear == story.Year && first.Year == 2,
            "保留目击时间和实际收入档案时间");
        Check(!world.ObservationLog.Any(e => e.Kind == "Verify"), "不能以一次重复目击建立验证任务");
        var slot = disk.Store.Snapshot(world, "第二次独立目击前");
        var preview = world.PreviewSignal(2, 0, 1);
        var before = world.Digest();
        _ = world.Forecast(preview);
        Equal(before, world.Digest(), "预览发光不写入观测档案");
        var second = Submit(world, preview).Observations.Single();
        for (int i = 0; i < 5; i++) Submit(world, world.PreviewSignal(2, 0, 1));
        Equal(2, world.ObservationLog.Count(e => e.Kind == "Archive"), "同年重复照射不刷档案");
        var verify = world.ObservationLog.Single(e => e.Kind == "Verify");
        Equal(5, verify.DueYear, "第一年、第三年同节奏目击应预报第五年复测");
        Check(verify.Pattern == 1 && verify.CivId == 0 && verify.RegionId == 0 && verify.PlanetId == 2,
            "复测对象、位置与光序");
        Check(second.Anomaly && verify.Seconds == second.Seconds, "第二份独立目击引发复测");
        Equal(first.Id, verify.PreviousObservationId, "回查第一份证据");
        Equal(world.ObservationLog.Last(e => e.Kind == "Archive").Id, verify.SourceObservationId, "回查第二份证据");
        Submit(world, world.PreviewSignal(2, 1, 1));
        Submit(world, world.PreviewSignal(2, 0, 2));
        Submit(world, world.PreviewSignal(3, 0, 1));
        Equal(1, world.ObservationLog.Count(e => e.Kind == "Verify"), "另一文明、其他节奏与异星空区不合并证据");
        Equal(4, world.ObservationLog.Count(e => e.Kind == "Archive"), "归档条目与独立目击一致");
        var evidence = world.ObservationLog.Where(e => e.Kind is "Archive" or "Verify").ToArray();
        Check(evidence.All(e => !e.Text.Contains("玩家") && !e.Text.Contains("指令") && !e.Text.Contains("调轨")),
            "观测证据只含文明可感知的事实");
        var quiet = disk.Store.Load(disk.Store.Fork(slot, "未重现"));
        quiet.Step(31 * Year);
        Check(quiet.ObservationLog.Contains(first) && !quiet.ObservationLog.Any(e => e.Kind == "Verify"),
            "未重现分支保留原档案且不产生复测");
        var expected = Timeline.Copy(world);
        expected.Step(2 * Year);
        Equal(5, expected.Year, "复测约定窗口");
        Submit(expected, expected.PreviewSignal(2, 0, 1));
        expected.FinishYear();
        var seen = expected.ObservationLog.Single(e => e.Kind == "Result" && e.SourceObservationId == verify.Id);
        Check(seen.PreviousObservationId != null && seen.Year == 5, "如期复现应回指实际证据");
        world.Step(31 * Year);
        var missing = world.ObservationLog.Single(e => e.Kind == "Result" && e.SourceObservationId == verify.Id);
        Check(missing.PreviousObservationId == null && missing.Year == 5, "未复现应如实归档，不可虚构新证据");
        Check(evidence.All(world.ObservationLog.Contains), "超过口述有效期后档案仍完整");
        Check(world.IsFaded(story), "独立档案不延长未重现口述的有效期");
        var late = Timeline.Copy(world);
        var recovered = Submit(late, late.PreviewSignal(2, 0, 1)).Observations.Single();
        Check(!recovered.Anomaly && recovered.PreviousYear == 0, "口述过期后独立形成新证据");
        var followUp = late.ObservationLog.Last(e => e.Kind == "Verify");
        Check(followUp.Id > verify.Id && followUp.PreviousObservationId == verify.SourceObservationId,
            "建台档案跨越三十年仍能比较同一地点的原始记录");
        var point = Timeline.Steps(world).Single(p => p.Key == $"A{verify.Id:00}");
        var replay = Timeline.ReplayAt(world, point);
        Check(replay.ObservationLog.Contains(verify) && replay.ObservationLog.Count(e => e.Kind == "Archive") == 2,
            "定位复测时只还原至同秒触发该任务的光序");
        SameState(world, disk.Store.Load(disk.Store.Save(world, "三十一年后档案")), "数十年后观测档案读回");
        return "建台时收录第 1 年旧目击，第 3 年同区同节奏再现，预报第 5 年复测。同年重复、不同光序、另一文明与无人区互不混入。未重现分支无复测。31 年后档案和来源仍可读回。";
    }
}
