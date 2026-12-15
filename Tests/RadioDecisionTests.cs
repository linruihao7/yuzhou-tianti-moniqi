using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string ReplyOrSilence()
    {
        var open = FarTide();
        var wary = FarTide(cautious: true);
        Equal(open.Messages.Single(), wary.Messages.Single(), "两种议会收到相同信件");
        foreach (var world in new[] { open, wary })
        {
            world.Step(Year - 1);
            Equal(2, world.RadioHistory.Count, "合议前只有发信和收信");
            var digest = world.Digest();
            _ = world.Forecast();
            Equal(digest, world.Digest(), "预演不能批准或撤回回信");
            world.Step(1);
            var vote = world.RadioHistory.Single(e => e.Kind is "Reply" or "Silence");
            Check(vote is { Year: 1, Seconds: Year, PlanetId: 3, CivId: 1 } &&
                vote.MessageId == world.Messages[0].Id && vote.PreviousId == world.RadioHistory[1].Id &&
                !string.IsNullOrWhiteSpace(vote.Text), "收信文明年末决定并解释");
            VerifyScore(vote.Respond!);
            VerifyScore(vote.KeepSilent!);
            var winner = world.Settings.Cautious ? vote.KeepSilent! : vote.Respond!;
            var other = world.Settings.Cautious ? vote.Respond! : vote.KeepSilent!;
            Check(winner.Available && (!other.Available || winner.Score > other.Score), "议会评分须与结果相符");
            Check(vote.Kind == (world.Settings.Cautious ? "Silence" : "Reply"), "按文明倾向形成不同决定");
            world.Step(20 * Year);
            Equal(1, world.RadioHistory.Count(e => e.Kind is "Reply" or "Silence"), "下一年度不能重复表决");
            Equal(world.Settings.Cautious ? 1 : 2, world.Messages.Count, "沉默不可虚构回信，回复不可自激循环");
            Equal(long.MaxValue, world.NextMessageSeconds, "结案后无待收信件");
        }
        var yes = open.RadioHistory.Single(e => e.Kind == "Reply");
        var no = wary.RadioHistory.Single(e => e.Kind == "Silence");
        Check(yes.Text != no.Text && wary.RadioHistory.All(e => e.Kind is not ("Return" or "Receive")),
            "沉默不能有伪造的发回或接收记录");
        var compare = Comparison.Compare(open, wary);
        Check(compare.Aligned && compare.Differences.Count > 0 && compare.LastDifference.Contains("回信") &&
            compare.LastDifference.Contains("沉默"), "同秒对照需区分回信和沉默");
        return $"同一封三短光序在第 275 秒送达，两种议会都等到第 1 年末。开放组为回应 {yes.Respond!.Score:0.##} 分、沉默 {yes.KeepSilent!.Score:0.##} 分，决定回传。谨慎组为回应 {no.Respond!.Score:0.##} 分、沉默 {no.KeepSilent!.Score:0.##} 分，决定沉默。另过二十年，两组均只决定一次。";
    }

    private static string FirstContact()
    {
        var open = FarTide(false);
        var guarded = FarTide(true);
        open.Step(275);
        guarded.Step(275);
        string difference = Comparison.Compare(open, guarded).LastDifference;
        Check(difference.Contains("信任 5") && difference.Contains("警戒 10"), "同秒已送达也要显示不同外交结果");
        foreach (bool cautious in new[] { false, true })
        {
            var world = FarTide(cautious);
            var initial = world.RadioRelations;
            world.Step(274);
            Equal(initial, world.RadioRelations, "收信之前不得更新异星关系");
            world.Step(1);
            var received = world.RadioRelations;
            Check(received.Contacted && !world.Relations.Contacted, "异星接触不等于邻区接触");
            Equal(cautious ? 0 : 5, received.Trust - initial.Trust, "收信时信任变化");
            Equal(cautious ? 10 : 0, received.Alert - initial.Alert, "收信时警戒变化");
            world.Step(2 * Year);
            Check(world.Memories.Count == 0 && world.SkyHistory.Count == 0 &&
                world.ObservationLog.All(e => e.Kind is not ("Archive" or "Verify")),
                "跨星信件不能冒充地表目击");
            Check(world.Events.All(e => e.CommandId == null) && world.NextCommandId == 1,
                "自主通信不占用干涉指令编号");
            int trust = initial.Trust, alert = initial.Alert;
            foreach (var e in world.RadioHistory)
            {
                Equal(trust, e.TrustBefore, "异星信任连续");
                Equal(alert, e.AlertBefore, "异星警戒连续");
                Check(!e.Text.Contains("玩家") && !e.Text.Contains("干涉编号") && !e.Text.Contains("调轨"),
                    "不应识别操作者或猜测后台指令");
                trust = e.TrustAfter;
                alert = e.AlertAfter;
            }
            Equal(trust, world.RadioRelations.Trust, "最后一笔信任与现状一致");
            Equal(alert, world.RadioRelations.Alert, "最后一笔警戒与现状一致");
            if (!cautious) Equal(received.Trust + 10, trust, "收到回信后增加信任");
        }
        var sameSecond = FarTide();
        sameSecond.Step(275);
        var before = sameSecond.RadioHistory.ToArray();
        var signal = Submit(sameSecond, sameSecond.PreviewSignal(3, 4, 0));
        Check(signal is { Kind: "Signal", WitnessCount: 1 } && signal.CommandId.HasValue &&
            sameSecond.RadioHistory.All(e => e.Source == "Interstellar") && sameSecond.Memories.Single().PlanetId == 3 &&
            sameSecond.ObservationLog.Count(e => e.Kind == "Archive") == 1, "当地独立目击");
        Check(before.SequenceEqual(sameSecond.RadioHistory) && sameSecond.Messages.Count == 1,
            "同一秒同节奏的局部发光不写入跨星队列");
        return "首封送达时开放组信任加 5，谨慎组警戒加 10。开放组收到回信后信任再加 10。全程无干涉时没有地表目击、主动试探或操作者身份。第 275 秒另加同节奏地表发光，只增加当地观测。";
    }

    private static string EndOfCivilization()
    {
        // 先通过自然结算确定灾年，随后从相同初态重开，在该次年结前 1 秒发射。
        // 全局始终使用公开预设、轨道和光度指令，不替换居民、队列或站体状态。
        static World Loss(bool sender, bool receiver, long send)
        {
            var w = new World(Seed, CivSettings.FarTide with { FirstTransmissionSeconds = send });
            Submit(w, w.PreviewLight(.60));
            Submit(w, w.PreviewOrbit(2, sender ? 1.4 : .8));
            if (receiver) Submit(w, w.PreviewOrbit(3, 2));
            return w;
        }

        using var disk = new DiskCase();
        var years = new List<int>();
        foreach (var (sender, receiver) in new[] { (true, false), (false, true), (true, true) })
        {
            var survey = Loss(sender, receiver, 120 * Year);
            while (survey.Reports.Count < 110 && survey.Civilizations.All(c => c.Alive)) survey.FinishYear();
            Check(survey.Civilizations[0].Alive == !sender && survey.Civilizations[1].Alive == !receiver,
                $"预期消亡边界，发方消亡 {sender}，收方消亡 {receiver}");
            years.Add(survey.Reports.Count);
            var world = Loss(sender, receiver, survey.Seconds - 1);
            world.RunTo(survey.Seconds - 2);
            Equal(0, world.Messages.Count, "计划发射前没有提前发送");
            world.Step(1);
            var sent = world.Messages.Single();
            Check(sent.Status == "InFlight" && sent.ArrivalSeconds > survey.Seconds, "发信后跨越消亡年末");
            VerifyRoute(world, sent);
            world.Step(1);
            Check(world.Geological == (sender && receiver), "末城消亡后使用地质时钟");
            Equal(sent, world.Messages.Single(), "任一方消亡不能撤销在途信号");
            if (world.Geological)
            {
                var slot = disk.Store.Save(world, "无人世代的在途消息");
                world = new SaveStore(disk.Root).Load(slot);
                Equal(sent.ArrivalSeconds, world.NextMessageSeconds, "地质时钟仍需处理在途消息");
            }
            world.RunTo(sent.ArrivalSeconds + Day);
            Equal(sent with { Status = receiver ? "Unreceived" : "Delivered" }, world.Messages.Single(),
                "仅接收者消亡才无人接收");
            var end = world.RadioHistory.Last();
            Check(end.MessageId == sent.Id && end.Kind == (receiver ? "Unreceived" : "Deliver") &&
                end.Seconds == sent.ArrivalSeconds, "消息经过无人年代仍在正确时刻留下结果");
            Check(world.RadioRelations.Contacted == !receiver, "无人接收不产生外交接触");
            Equal(long.MaxValue, world.NextMessageSeconds, "消耗完毕后不再尝试交付");
        }
        string timing = years.Distinct().Count() == 1 ? $"三组均在第 {years[0]} 年末" :
            $"发信方、收信方和双方消亡三组分别在第 {years[0]}、{years[1]} 和 {years[2]} 年末";
        return $"{timing}出现消亡，各提前 1 秒发信。发送方消亡后照常送达，接收方消亡留下无人接收记录。双方消亡后，地质时期的在途存档仍按原定秒结案。";
    }
}
