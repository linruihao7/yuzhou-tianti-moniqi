using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void Rejected(Action operation, string context)
    {
        try
        {
            operation();
        }
        catch (ArgumentOutOfRangeException)
        {
            return;
        }
        throw new InvalidOperationException($"{context} 应拒绝无效输入");
    }

    private static string Limits()
    {
        var world = new World(Seed);
        var before = world.Digest();
        foreach (var (planet, min, max) in new[] { (1, .45, .92), (2, .70, 1.47), (3, 1.08, 2.00) })
        {
            var limits = world.OrbitLimits(planet);
            Near(min, limits.Min, $"行星 {planet} 内界");
            Near(max, limits.Max, $"行星 {planet} 外界");
            foreach (var input in new[] { -1d, min, (min + max) / 2, max, 3d })
            {
                var proposal = world.PreviewOrbit(planet, input);
                Near(Math.Clamp(input, min, max), proposal.Value, $"行星 {planet} 限位");
                Near(input, proposal.Requested, "保留原始请求");
                if (input is -1d or 3d) Check(proposal.Clamped, "越界轨道应标记限位");
            }
        }
        foreach (var input in new[] { .3, .6, 1.4, 1.8 })
        {
            var change = world.PreviewLight(input);
            Near(Math.Clamp(input, .6, 1.4), change.Value, "光度限位");
            Equal(input is < .6 or > 1.4, change.Clamped, "光度越界标记");
        }
        foreach (var invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Rejected(() => world.PreviewLight(invalid), "光度");
            Rejected(() => world.PreviewOrbit(2, invalid), "半径");
        }
        Rejected(() => world.PreviewOrbit(4, 1), "卫星调轨");
        Rejected(() => world.PreviewOrbit(0, 1), "恒星调轨");
        Rejected(() => world.Step(-1), "负时间");
        Rejected(() => world.Step(long.MaxValue), "超出时钟范围");
        Rejected(() => world.Farm(0, aid: -1), "负援粮");
        Rejected(() => world.Farm(0, aid: 201), "援粮超过上限");
        Equal(before, world.Digest(), "越界预览与无效输入不可写入世界");
        Check(world.Confirm(world.PreviewOrbit(2, 1.08)), "提交半径 1.08");
        Near(1, world.OrbitLimits(1).Max, "调轨后内侧相邻边界");
        Near(1.16, world.OrbitLimits(3).Min, "调轨后外侧相邻边界");
        return "复核绝对半径 0.45 至 2.00、相邻间距 0.08、调光 0.60 至 1.40 和调轨后的动态边界。非有限数值、错误目标、倒退时间均被拒绝。";
    }

    private static string Commands()
    {
        var world = new World(Seed);
        var other = new World(Seed);
        var stale = world.PreviewOrbit(2, 1.08);
        Check(!other.Confirm(stale), "不得跨世界确认");
        Check(!world.Confirm(world.PreviewLight(1)), "相同值不得重复记账");
        world.Step(74 * Day + 13);
        var before = world.Digest();
        Check(!world.Confirm(stale), "预览时刻过期应无效");
        Equal(before, world.Digest(), "过期预览不应写入");
        var rival = world.PreviewLight(1.2);
        var orbit = world.PreviewOrbit(2, 1.08);
        Check(!world.Confirm(orbit with { Value = 3 }), "确认时须重新验证半径");
        Check(!world.Confirm(orbit with { OldValue = 1.05 }), "确认时须重新验证原值");
        Equal(before, world.Digest(), "被修改的预览不得入账");
        var (x, y) = world.Position(2);
        var (mx, my) = world.Position(4);
        var (px, py) = world.Position(2, orbit);
        var (qx, qy) = world.Position(4, orbit);
        Near(x * 1.08, px, "预览保持方向 X");
        Near(y * 1.08, py, "预览保持方向 Y");
        Near(mx - x, qx - px, "预览卫星偏移 X");
        Near(my - y, qy - py, "预览卫星偏移 Y");
        Check(world.Confirm(orbit), "提交调轨");
        var planet = world.Bodies.Single(b => b.Id == 2);
        Near(1.08, planet.Radius, "调轨后半径");
        Near(365 * Math.Pow(1.08, 1.5), planet.PeriodDays, "调轨后新周期");
        CheckOrbit(world, planet, px, py);
        CheckOrbit(world, world.Bodies.Single(b => b.Id == 4), qx, qy);
        var after = world.Digest();
        Check(before != after, "调轨后摘要应改变");
        Check(!world.Confirm(orbit), "禁止重复记账");
        Check(!world.Confirm(rival), "禁止同秒过期预览");
        Equal(after, world.Digest(), "重复提交不可写入");
        var light = world.PreviewLight(.9);
        Check(world.Confirm(light), "同秒调光");
        Equal(orbit.Id + 1, light.Id, "指令连续编号");
        Equal(3, world.Events.Count, "自然、调轨、调光共三项");
        Equal("Natural", world.Events[0].Kind, "首项自然记录");
        foreach (var (index, kind, change) in new[] { (1, "Orbit", orbit), (2, "Light", light) })
        {
            var log = world.Events[index];
            Equal(world.Events[index - 1].Id + 1, log.Id, "事件有序");
            Equal(kind, log.Kind, "事件种类");
            Equal(change.Id, log.CommandId, "事件回指指令");
            Equal(change.TargetId, log.TargetId, "指令目标");
            Equal(change.Seconds, log.Seconds, "指令时刻");
            Near(change.OldValue, log.OldValue, "事件原值");
            Near(change.Value, log.Value, "事件新值");
            Check(!string.IsNullOrWhiteSpace(log.Text), "日志可读文本");
        }
        world.Step(120 * Day);
        var (sin, cos) = Math.SinCos(Math.Tau * 120 / planet.PeriodDays);
        CheckOrbit(world, planet, px * cos - py * sin, px * sin + py * cos);
        var replay = new World(Seed);
        foreach (var log in world.Events.Where(e => e.CommandId != null))
        {
            replay.Step(log.Seconds - replay.Seconds);
            var preview = log.Kind == "Orbit" ? replay.PreviewOrbit(log.TargetId, log.Value) : replay.PreviewLight(log.Value);
            Check(replay.Confirm(preview), "重放操作记录");
        }
        replay.Step(world.Seconds - replay.Seconds);
        Equal(world.Digest(), replay.Digest(), "从操作日志重放");
        return "非零时刻调轨保持行星方向和卫星局部位置，两次干涉按同秒指令号排序。拒绝过期、跨世界、重复及无变化提交。按日志重放到 120 日后，摘要一致。";
    }

    private static string Cancel()
    {
        var world = new World(Seed);
        var original = world.Digest();
        var baseline = world.Farm(0);
        var first = world.PreviewOrbit(2, 1.08);
        for (var i = 0; i < 100; i++)
        {
            var preview = world.PreviewOrbit(2, 1.08);
            Equal(first.Id, preview.Id, "取消不消耗指令号");
            Equal(42, world.Farm(0, preview).Harvest, "预览白湾收成");
            Equal(92, world.Farm(1, preview).Remaining, "预览石脊余粮");
            _ = world.Position(4, preview);
            _ = world.Climate(2, 0, world.PreviewLight(i % 2 == 0 ? .65 : 1.35));
            Equal(original, world.Digest(), "取消预览后摘要不变");
            Equal(baseline, world.Farm(0), "取消预览后恢复原收成");
        }
        Equal(1, world.Events.Count, "取消不得产生记录");
        var control = new World(Seed);
        foreach (var w in new[] { world, control })
        {
            Check(w.Confirm(w.PreviewOrbit(2, 1.08)), "提交调远");
            Equal(34, w.Farm(0).Shortage, "调远缺口");
            var back = w.PreviewOrbit(2, 1);
            Equal(baseline, w.Farm(0, back), "恢复半径预览须回到 A");
            Check(w.Confirm(back), "确认恢复");
            Equal(baseline, w.Farm(0), "恢复半径后回到 A");
            w.Step(10 * Year);
        }
        Equal(control.Digest(), world.Digest(), "预览组和无预览对照组续跑结果");
        return "连续丢弃 100 组调轨和调光预览，摘要、日志、收成与下个指令编号保持不变。调远后恢复白湾半径至 1.00，收成回到 96，续跑 10 年与无预览组一致。";
    }
}
