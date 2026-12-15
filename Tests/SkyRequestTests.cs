using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World InitialSkyTrial()
    {
        var world = new World(Seed, CivSettings.FarTide);
        var first = Submit(world, world.PreviewSignal(2, 0, 0));
        var duplicate = Submit(world, world.PreviewSignal(2, 0, 0));
        Check(first.Observations.Count == 1 && duplicate.Observations.Count == 0,
            "白湾同秒两次三短只有一条独立证据");
        world.FinishYear();
        Equal(0, world.SkyHistory.Count, "只有一条证据时不能发问");
        Submit(world, world.PreviewSignal(2, 0, 0));
        world.Step(Year - 1);
        Check(world.PendingSky(0) == null && world.SkyHistory.Count == 0, "议会年结前不得提前发问");
        world.Step(1);
        var request = world.SkyHistory.Single();
        Check(request is { Kind: "Request", CivId: 0, PlanetId: 2, RegionId: 0, Pattern: 0,
            ExpectedPattern: 1, Year: 2, DueYear: 3, Seconds: 2 * Year } && request.Id == request.RequestId &&
            world.PendingSky(0) == request && world.PendingSky(1) == null, "本地议会只向白湾发起下个冬天的公开试验");
        var original = world.ObservationLog.Single(o => o.Id == request.FirstObservationId);
        var repeated = world.ObservationLog.Single(o => o.Id == request.SecondObservationId);
        Check(original is { Kind: "Archive", ObservedYear: 1, Pattern: 0 } &&
            repeated is { Kind: "Archive", ObservedYear: 2, Pattern: 0 } && original.Id < repeated.Id,
            "两次来源都应是请求前的真实目击档案");
        return world;
    }

    private static string SkyRequests()
    {
        var empty = new World(Seed, CivSettings.FarTide);
        var traditional = new World(Seed);
        for (int i = 0; i < 2; i++)
        {
            Equal(0, Submit(empty, empty.PreviewSignal(2, 2, 0)).WitnessCount, "空港无人目击");
            Equal(1, Submit(traditional, traditional.PreviewSignal(2, 0, 0)).WitnessCount, "白湾居民见证");
            empty.FinishYear();
            traditional.FinishYear();
        }
        Check(empty.Memories.Count == 0 && empty.SkyHistory.Count == 0 &&
            !empty.ObservationLog.Any(o => o.Kind == "Archive"), "无人区域仅有世界操作记录");
        Check(traditional.Memories.Count == 2 && traditional.Memories[^1].Anomaly &&
            traditional.SkyHistory.Count == 0, "传统聚落只留下重复口述和异常线索");

        var active = InitialSkyTrial();
        var quiet = new World(Seed, CivSettings.FarTide);
        quiet.Step(2 * Year);
        Check(quiet.SkyHistory.Count == 0 && quiet.Memories.Count == 0 &&
            !quiet.ObservationLog.Any(o => o.Kind == "Archive"), "跨行星往返不能冒充地表目击");
        Check(quiet.Messages.SequenceEqual(active.Messages) && quiet.RadioHistory.SequenceEqual(active.RadioHistory),
            "相同光序的局部发光不能改写跨星收发记录");
        quiet.Step(30 * Year);
        Check(quiet.SkyHistory.Count == 0, "零干涉长跑不能凭空试探未知光源");

        var multiple = new World(Seed, CivSettings.FarTide);
        for (int i = 0; i < 2; i++)
        {
            Submit(multiple, multiple.PreviewSignal(2, 0, 1));
            Submit(multiple, multiple.PreviewSignal(2, 0, 2));
            multiple.FinishYear();
        }
        Check(multiple.SkyHistory.Single() is { Kind: "Request", Pattern: 1, ExpectedPattern: 2 },
            "同年有两个候选时先处理编号较小的一个，同一议会没有冲突约定");

        // 第 14 年激活，第 15 年首次欠付。第二次证据入档当年恰好离线，不可先发后停。
        var limited = LimitedStation();
        RestoreFunds(limited);
        limited.FinishYear();
        for (int i = 0; i < 2; i++)
        {
            Submit(limited, limited.PreviewSignal(2, 0, 2));
            limited.FinishYear();
        }
        Check(limited.Station(2).Status == "Offline" && limited.SkyHistory.Count == 0,
            "中继站离线时有证据也不能发出请求");
        Submit(limited, limited.PreviewLight(1));
        limited.FinishYear();
        Check(limited.PendingSky(0) is { Pattern: 2, ExpectedPattern: 0, Year: 17, DueYear: 18 },
            "恢复通信后可以使用离线时保留的档案");
        return "同一光序跨年两次出现。空港没有目击，传统白湾仅有口述和异常，远汐预设的白湾在第 2 年末请求第 3 年改发短短长。同年重复不增加证据。中继站离线时禁止发问，恢复后可利用原档案。32 年无干涉时，跨星来信未产生本地目击或公开试验。";
    }

    private static string SkyRequestBranches()
    {
        using var disk = new DiskCase();
        var source = InitialSkyTrial();
        var slot = disk.Store.Save(source, "白湾试验待答");
        var trial = source.PendingSky(0)!;
        var outcomes = new HashSet<string>();
        foreach (var (pattern, kind) in new[] { (1, "Matched"), (2, "Different"), (-1, "Silent") })
        {
            var branch = disk.Store.Load(disk.Store.Fork(slot, "试验分支 " + kind));
            Equal(trial, branch.PendingSky(0), "读档保持当前约定");
            if (pattern >= 0)
            {
                Submit(branch, branch.PreviewSignal(2, 0, pattern));
                Submit(branch, branch.PreviewSignal(2, 0, pattern));
                if (pattern == 2) Submit(branch, branch.PreviewSignal(2, 0, 1));
            }
            else
            {
                Submit(branch, branch.PreviewSignal(2, 2, 1));
                Submit(branch, branch.PreviewSignal(3, 4, 1));
            }
            branch.Step(Year - 1);
            Equal(1, branch.SkyHistory.Count, "约定年结束前不得抢先结算");
            var saved = disk.Store.Save(branch, "答复截止前一秒 " + kind);
            var resumed = new SaveStore(disk.Root).Load(saved);
            resumed.Step(1);
            branch.Step(1);
            SameState(branch, resumed, "重载后结束约定 " + kind);
            var result = resumed.SkyHistory.Single(e => e.Kind != "Request");
            Check(result.Kind == kind && result.RequestId == trial.Id && result.ReceivedPattern == pattern &&
                result.Seconds == 3 * Year && resumed.PendingSky(0) == null, "三种行为应得出各自的判读");
            if (pattern < 0) Check(result.AnswerObservationId == null, "异星和无人区的光序不能回答白湾");
            else
            {
                var answer = resumed.ObservationLog.Single(o => o.Id == result.AnswerObservationId);
                Check(answer is { Kind: "Archive", CivId: 0, PlanetId: 2, RegionId: 0, ObservedYear: 3 }
                    && answer.Pattern == pattern, "结果回指白湾实际看到的第一条独立光序");
            }
            Check(outcomes.Add(resumed.Digest()), "不同试验分支不能混同");
            var timeline = Timeline.Steps(resumed);
            var ask = timeline.Single(p => p.Key == $"Q{trial.Id:00}");
            var answerPoint = timeline.Single(p => p.Key == $"Q{result.Id:00}");
            SameState(source, Timeline.ReplayAt(resumed, ask), "请求回看不能提前带入同秒的下一年答复");
            SameState(resumed, Timeline.ReplayAt(resumed, answerPoint), "按结果重算至窗口关闭");
            var reloaded = disk.Store.Load(disk.Store.Save(resumed, "答复已结算 " + kind));
            if (kind == "Different")
            {
                Equal(4, result.DueYear, "错误序列安排次年复测");
                Submit(reloaded, reloaded.PreviewSignal(2, 0, 1));
                reloaded.FinishYear();
                Check(reloaded.SkyHistory[^1] is { Kind: "Retest", Year: 4, ReceivedPattern: 1, AnswerObservationId: not null },
                    "重新载入后按时复测一次");
            }
            reloaded.Step(30 * Year);
            Equal(kind == "Different" ? 3 : 2, reloaded.SkyHistory.Count, "窗口关闭后不重复发问或判读");
            Check(reloaded.SkyHistory.All(e => e.RequestId == trial.Id && !e.Text.Contains("玩家") &&
                !e.Text.Contains("指令") && !e.Text.Contains("调轨")), "试验不泄露操作者或未观察的事情");
            Check(reloaded.ObservationLog.Any(o => o.Id == trial.FirstObservationId) &&
                reloaded.ObservationLog.Any(o => o.Id == trial.SecondObservationId), "沉默不删除证据");
            SameState(reloaded, Timeline.Copy(reloaded), "本地试验逐条重算 " + kind);
        }
        SameState(source, disk.Store.Load(slot), "共同起点保持不变");
        return "在第 2 年末的同一个待答档分支。第 3 年短短长更新猜测，长短长引发第 4 年复测，异星或无人区闪光仍判当地沉默并暂停。截止前一秒和判读后分别读档，30 年后均未重复判读，最初两份目击仍可查。";
    }
}
