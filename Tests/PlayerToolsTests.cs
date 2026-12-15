using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static Settlement Village(World world, int civ, int region) =>
        world.Settlements.Single(s => s.CivId == civ && s.RegionId == region);

    private static WorldEvent Submit(World world, Preview command)
    {
        var count = world.Events.Count;
        Check(world.Confirm(command), $"{command.Kind} 确认失败");
        Equal(count + 1, world.Events.Count, $"{command.Kind} 只应增加一条指令记录");
        var entry = world.Events[^1];
        Equal(command.Kind, entry.Kind, "干涉类型");
        Equal(command.Id, entry.CommandId, "干涉编号");
        Equal(command.Seconds, entry.Seconds, "干涉时刻");
        Equal(command.TargetId, entry.TargetId, "干涉天体");
        Equal(command.RegionId, entry.RegionId, "干涉区域");
        Equal(command.CivId, entry.CivId, "干涉文明");
        Near(command.OldValue, entry.OldValue, "干涉前值");
        Near(command.Value, entry.Value, "干涉后值");
        var digest = world.Digest();
        Check(!world.Confirm(command), "同一编号不可确认两次");
        Equal(digest, world.Digest(), "重复确认不改写世界");
        return entry;
    }

    private static string GrantFood()
    {
        foreach (bool natural in new[] { false, true })
        {
            var world = Winter('B', natural);
            world.Step(Year - 1);
            var start = world.Digest();
            var preview = world.PreviewAid(0, 0, 60);
            Check(preview.IsAid && !preview.IsOrbit && !preview.IsLight && !preview.IsSignal, "赐粮预览类型");
            Equal(2, preview.TargetId, "目标应为岬海");
            Near(24, preview.OldValue, "白湾原库存");
            Near(84, preview.Value, "白湾预计库存");
            Equal(60, preview.Amount, "投放量");
            var prediction = Row(world.Forecast(preview), 0, 0);
            Equal(26, prediction.Remaining, "实投前预览余粮");
            Equal(0, prediction.Outgoing, "赐粮预览不再迁徙");
            Equal(240, Row(world.Forecast(), 0, 0).Outgoing, "放弃预览后还原迁徙");
            Equal(start, world.Digest(), "取消赐粮不改世界");
            var entry = Submit(world, preview);
            Equal(60, entry.Amount, "日志中的实投粮");
            Equal(84, Village(world, 0, 0).Stock, "确认后立即入白湾仓");
            Equal(84, world.Civilizations.Single(c => c.Id == 0).Stock, "文明总库存应同步更新");
            Equal(150, Village(world, 1, 1).Stock, "石脊库存不变");
            Equal(Year - 1, world.Seconds, "赐粮不消耗年份");
            var report = world.FinishYear();
            var actual = Row(report, 0, 0);
            Equal(24, actual.Initial, "年度期初不可重复包含赠粮");
            Equal(60, actual.Aid, "年报实收");
            Equal(42, actual.Harvest, "赠粮不改变自然收成");
            Equal(26, actual.Remaining, "赠粮只结算一次");
            Equal(0, actual.Used + actual.Shortage + actual.Outgoing, "足粮年留守");
            Equal(natural ? 1010 : 1000, actual.FinalPopulation, "自然人口与固定人口");
            Equal(92, Row(report, 1, 1).Remaining, "石脊独立结算");
            Equal(26, Village(world, 0, 0).Stock, "年结余粮回写");
            Equal(actual.Remaining, prediction.Remaining, "预演与年末实收一致");
            var next = Row(world.FinishYear(), 0, 0);
            Equal(26, next.Initial, "次年年初结转");
            Equal(0, next.Aid, "上次赠粮次年不可再用");
            Equal(natural ? 33 : 32, next.Shortage, "赐粮未解决次年寒潮");
            Equal(240, next.Outgoing, "援粮仅将迁徙推迟一年");
        }
        return "年末前一秒实投 60 粮，两种人口规则下白湾库存均由 24 增至 84，结余 26。石脊独立开仓后剩 92。次年未再投放，两组均迁出 240 人。";
    }

    private static string GrantTargets()
    {
        var world = Winter('C');
        var initial = world.Digest();
        foreach (int invalid in new[] { int.MinValue, -1, 0, 201, int.MaxValue })
            Rejected(() => world.PreviewAid(0, 0, invalid), "赐粮数量越界");
        foreach (var (civ, region) in new[] { (-1, 0), (2, 1), (0, -1), (1, 12), (1, 0), (0, 1), (0, 4) })
            Rejected(() => world.PreviewAid(civ, region, 1), "聚落不属于受赠文明或尚无人居住");
        Equal(initial, world.Digest(), "非法赐粮不可入账");
        Submit(world, world.PreviewAid(0, 0, 1));
        Submit(world, world.PreviewAid(1, 1, 10));
        var third = world.PreviewAid(0, 0, 200);
        Near(25, third.OldValue, "多笔赠粮使用实时库存");
        Submit(world, third);
        Equal(225, Village(world, 0, 0).Stock, "赠粮立即到账，开局预设留至年末");
        var report = world.FinishYear();
        var bay = Row(report, 0, 0);
        Equal(261, bay.Aid, "开局 60 与同年两笔赐粮合计");
        Equal(227, bay.Remaining, "同年赠粮与年初库存分别记一次");
        Equal(102, Row(report, 1, 1).Remaining, "石脊单独赐粮");
        Equal(0, world.FinishYear().Rows.Sum(r => r.Aid), "第二年不继承赠粮指令");

        var moved = Winter('B');
        moved.FinishYear();
        Submit(moved, moved.PreviewAid(0, 4, 21));
        Equal(21, Village(moved, 0, 4).Stock, "新落点库存");
        Equal(0, Village(moved, 0, 0).Stock, "原港不可分享定向赠粮");
        Equal(21, moved.Civilizations.Single(c => c.Id == 0).Stock, "分区与总仓一致");
        var second = moved.FinishYear();
        Equal(103, Row(second, 0, 4).Remaining, "南谷次年收成与赠粮");
        Equal(0, Row(second, 0, 0).Aid, "源区不重复计入");
        return "单笔 1、200 粮均可投放，越界数量、空区及错误归属均被拒绝。首年预设与多笔赐粮分开入账。迁徙后的南谷独收 21 粮，次年末余 103。";
    }

    private static string FourTools()
    {
        var world = Winter('A');
        var original = world.Digest();
        Preview[] Proposals(World w) =>
        [
            w.PreviewLight(1.02), w.PreviewOrbit(2, 1.08), w.PreviewAid(0, 0, 60), w.PreviewSignal(2, 0, 1)
        ];
        var stale = Proposals(world);
        var foreign = Proposals(Winter('A'));
        for (var i = 0; i < 100; i++)
        {
            foreach (var preview in Proposals(world))
            {
                Equal(1L, preview.Id, "取消预览不能消耗编号");
                _ = world.Forecast(preview);
                _ = world.Climate(2, 0, preview);
                _ = world.Position(2, preview);
            }
        }
        Equal(original, world.Digest(), "四工具循环预览后摘要");
        Equal(0, world.Memories.Count, "发光预览不能制造目击");
        foreach (var invalid in foreign) Check(!world.Confirm(invalid), "不能接受另一局的同号预览");
        Check(!world.Confirm(stale[2] with { Amount = 201 }), "拒绝篡改投放量");
        Check(!world.Confirm(stale[3] with { Pattern = 3 }), "拒绝篡改光序");
        Equal(original, world.Digest(), "拒绝伪造指令不能改状态");
        world.Step(13);
        foreach (var old in stale) Check(!world.Confirm(old), "过期预览不能确认");
        var pending = Proposals(world);
        Submit(world, pending[0]);
        foreach (var old in pending.Skip(1)) Check(!world.Confirm(old), "相同时刻另一工具确认后旧指令失效");
        foreach (var planet in world.Bodies.Where(b => b.ParentId == 0))
            Near(1.02 * .94 / (planet.Radius * planet.Radius), world.Climate(planet.Id, 0).Flux, "调光影响三颗行星");
        Submit(world, world.PreviewOrbit(2, 1.08));
        var before = Row(world.Forecast(), 0, 0);
        Check(before.Shortage > 0, "调轨后白湾缺粮");
        Submit(world, world.PreviewAid(0, 0, 60));
        var fed = Row(world.Forecast(), 0, 0);
        Equal(0, fed.Shortage, "同一秒投粮可缓解缺口");
        Submit(world, world.PreviewSignal(2, 0, 1));
        Equal(1, world.Memories.Count, "发光后有一次目击");
        var commands = world.Events.Where(e => e.CommandId != null).ToArray();
        Check(commands.Select(e => e.Kind).SequenceEqual(new[] { "Light", "Orbit", "Aid", "Signal" }), "四工具排序");
        Check(commands.Select(e => e.CommandId).SequenceEqual(new long?[] { 1, 2, 3, 4 }), "四工具共用指令号");
        Check(commands.All(e => e.Seconds == 13), "同秒记录");
        var actual = Row(world.FinishYear(), 0, 0);
        Equal(fed.Remaining, actual.Remaining, "发光不改变已投粮的年结");
        Equal(fed.Climate, actual.Climate, "发光不改变环境");
        return "循环取消 100 轮四种预览。第 13 秒连续调光、调轨、赐粮和发光，编号连续，时刻一致。跨局、过期、重复与被篡改的指令均未入账。";
    }
}
