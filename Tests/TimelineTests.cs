using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string JumpEvents()
    {
        var observer = Winter('A');
        observer.Paused = false;
        var original = observer.Digest();
        var cold = Timeline.Jump(observer, "Cold", 1, 0, 0);
        Check(cold.Found && cold.Point is { Kind: "Cold", RegionId: 0, CivId: 0 } && cold.State.Paused, "定位白湾寒潮并暂停");
        Equal(0L, cold.State.Seconds, "开局已有寒潮，不能额外消耗一年");
        var thaw = Timeline.Jump(observer, "Thaw", 2, 0, 0);
        Check(thaw.Found && thaw.State.Paused && !thaw.State.Climate(2, 0).Cold, "两年后应回暖");
        Equal(2 * Year, thaw.State.Seconds, "自然恢复准确秒数");
        var shortLook = Timeline.Jump(observer, "Thaw", 1);
        Check(!shortLook.Found && shortLook.Point is null && shortLook.Message.Length > 0, "不到恢复时刻不得命中");
        Equal(original, observer.Digest(), "查找事件不能改写原世界");
        Check(!observer.Paused, "查找时不能更改原播放状态");

        var distant = Winter('B');
        distant.Step(19 * Day);
        var at = distant.Digest();
        var move = Timeline.Jump(distant, "Migrate", 1, 0, 0);
        Check(move.Found && move.State.Paused && move.Point is { IsAnnual: true, RegionId: 0, CivId: 0 },
            "年内转到白湾迁徙并停表");
        Equal(Year, move.State.Seconds, "只补足年末剩余时间");
        Equal(240, Village(move.State, 0, 4).Population, "快进迁徙到账");
        Check(Timeline.Jump(distant, "Shortage", 1, 0, 0).Found, "白湾缺口");
        Check(Timeline.Jump(distant, "Open", 1, 1, 1).Found, "石脊开仓");
        Check(!Timeline.Jump(distant, "Migrate", 1, 1, 1).Found, "筛选石脊不可命中白湾迁徙");
        Check(!Timeline.Jump(distant, "Cold", 1, 0, 0).Found, "持续低温不重复记作寒潮开始");
        Equal(at, distant.Digest(), "未命中不改写当前档");
        Rejected(() => Timeline.Jump(observer, "Cold", 0), "零年搜索");
        Rejected(() => Timeline.Jump(observer, "Cold", 1001), "超范围搜索");
        Rejected(() => Timeline.Jump(observer, "Cold", 1, 2), "未知文明");
        Rejected(() => Timeline.Jump(observer, "Cold", 1, 0, 12), "未知区域");

        // 同一秒先回暖再变冷，最后赐粮。跳到寒潮时须保留该秒所有已入账操作。
        var sameSecond = Winter('A');
        sameSecond.Step(1);
        Submit(sameSecond, sameSecond.PreviewLight(1.2));
        Submit(sameSecond, sameSecond.PreviewLight(.9));
        Submit(sameSecond, sameSecond.PreviewAid(0, 0, 10));
        var latest = Timeline.Jump(sameSecond, "Cold", 1, 0, 0);
        Check(latest.Found && latest.Point != null, "同秒最终有效的转折");
        SameState(sameSecond, latest.State, "快进保留同秒指令");
        SameState(sameSecond, Timeline.ReplayAt(sameSecond, latest.Point!), "从命中点重放不漏同秒援粮");
        return "开局寒潮停在第 0 秒，自然恢复停在第 63,072,000 秒。年内快进补足当年，分别定位白湾缺粮、迁徙和石脊开仓。未命中不改变原局，持续寒潮不重复触发。";
    }

    private static string ReplaySteps()
    {
        var source = Winter('A');
        source.Paused = false;
        source.Step(19);
        var states = new List<string> { source.Digest() };
        void Record(Preview p)
        {
            Submit(source, p);
            states.Add(source.Digest());
        }
        Record(source.PreviewOrbit(2, 1.08));
        Record(source.PreviewAid(0, 0, 60));
        Record(source.PreviewSignal(2, 0, 0));
        Record(source.PreviewLight(1.01));
        source.FinishYear();
        var atYear = source.Digest();
        Submit(source, source.PreviewSignal(2, 0, 0));
        source.FinishYear();
        var atThaw = source.Digest();
        Submit(source, source.PreviewSignal(2, 1, 1));
        var end = source.Digest();
        var points = Timeline.Steps(source);
        Equal(points.Count, points.Select(p => p.Key).Distinct().Count(), "重放点编号唯一");
        Check(points.Select(p => p.Seconds).SequenceEqual(points.Select(p => p.Seconds).Order()), "重放按秒排序");
        var commands = points.Where(p => p.IsCommand).ToArray();
        Equal(6, commands.Length, "年报中的输入不重复计入指令");
        Equal(3, points.Count(p => p.Kind is "Witness" or "Anomaly"), "独立口述不重复");
        for (int i = 0; i < commands.Length; i++)
        {
            var point = commands[i];
            Equal((long)i + 1, point.ThroughCommandId, "同秒指令顺序");
            var expected = source.Events.Single(e => e.CommandId == i+1);
            Equal($"W{expected.Id:00}", point.Key, "干涉点对应原始记录");
            Equal(expected.Kind, point.Kind, "干涉点类型");
        }
        for (int i = 0; i <= 4; i++)
        {
            var replay = Timeline.ReplayAt(source, 19, i);
            Equal(states[i], replay.Digest(), $"第 19 秒执行前 {i} 条指令");
            Check(replay.Paused, "回放必须暂停");
            if (i > 0)
                Equal(states[i], Timeline.ReplayAt(source, commands[i-1]).Digest(), "按事件和按指令重放结果一致");
        }
        foreach (var point in points.Where(p => p.IsAnnual))
        {
            long year = point.Year;
            Equal(year * Year, point.Seconds, "年报位于结算边界");
            Equal(year == 1 ? atYear : atThaw, Timeline.ReplayAt(source, point).Digest(), "年结点不含新年同秒指令");
        }
        var boundary = points.Where(p => p.Seconds == 2 * Year).ToArray();
        Check(boundary[0].IsAnnual, "年结应排在新年自然变化前");
        Check(boundary.Where(p => !p.IsAnnual).Select(p => p.Kind).SequenceEqual(new[] { "Natural", "Signal", "Witness" }),
            "自然恢复、玩家干涉与目击的同秒顺序");
        var copy = Timeline.Copy(source);
        SameState(source, copy, "完整副本");
        Check(!copy.Paused, "副本保留播放状态");
        copy.FinishYear();
        Equal(end, source.Digest(), "回放与推进副本不影响源世界");
        Rejected(() => Timeline.ReplayAt(source, -1), "不可回放负秒");
        Rejected(() => Timeline.ReplayAt(source, source.Seconds+1), "不可回放未来");
        Rejected(() => Timeline.ReplayAt(source, 19, -1), "负指令号");
        return $"共 {points.Count} 个有序重放点。逐个复原同一秒内四条干涉的前后状态，核对 6 个干涉点、3 条口述与跨年自然恢复的先后顺序。";
    }
}
