using Cosmos.Core;
using System.Text;
using System.Text.Json;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string TraceInterventions()
    {
        var world = Winter('B');
        var light = Submit(world, world.PreviewSignal(2, 0, 2));
        var aid1 = Submit(world, world.PreviewAid(0, 0, 6));
        var aid2 = Submit(world, world.PreviewAid(0, 0, 8));
        // M6 允许石脊转赠超过安全储量的粮食。8 粮使其刚好留足 100，作为与白湾无关的对照。
        var unrelated = Submit(world, world.PreviewAid(1, 1, 8));
        var report = world.FinishYear();
        var index = report.Events.ToDictionary(e => e.Id);
        var bay = Row(report, 0, 0);
        Equal(20, bay.Shortage, "两笔赠粮将缺口降至迁徙门槛");
        Equal(0, bay.FoodReceived, "石脊未超过下一年安全口粮");
        Equal(240, bay.Outgoing, "刚好达到门槛仍迁往南谷");
        var action = index[bay.EventId];
        var deficit = index[action.Causes.Single()];
        var harvest = deficit.Causes.Select(id => index[id]).Single(e => e.Kind == "Harvest");
        var cold = index[harvest.Causes.Single()];
        Equal("Migrate", action.Kind, "第一层行动");
        Equal("Shortage", deficit.Kind, "第二层粮食");
        Equal("Cold", cold.Kind, "第四层气候");
        foreach (var link in new[] { action, deficit, harvest, cold })
        {
            Equal(2, link.PlanetId, "上游记录必须定位岬海");
            Equal(0, link.RegionId, "上游记录必须保留白湾原址");
            Equal(0, link.CivId, "上游记录文明");
        }
        Check(cold.Influences.Select(id => index[id].Kind).Order().SequenceEqual(new[] { "Natural", "Orbit" }),
            "光序和赐粮均不影响寒潮");
        var gifts = deficit.Causes.Select(id => index[id]).Where(e => e.Kind == "Aid").OrderBy(e => e.Id).ToArray();
        Equal(2, gifts.Length, "收支应回指两笔白湾赠粮");
        Equal(aid1.Id, gifts[0].SourceEventId, "第一笔实投来源");
        Equal(aid2.Id, gifts[1].SourceEventId, "第二笔实投来源");
        Near(6, gifts[0].Value, "第一笔实投证据");
        Near(8, gifts[1].Value, "第二笔实投证据");
        Check(deficit.Causes.All(id => index[id].SourceEventId != unrelated.Id), "石脊援粮不得成为白湾缺粮原因");
        var witness = report.Events.Single(e => e.Kind == "Witness");
        var flash = index[witness.Causes.Single()];
        Equal("Signal", flash.Kind, "目击追溯到实际信号");
        Equal(light.Id, flash.SourceEventId, "光序关联原始事件");
        Check(!deficit.Causes.Contains(flash.Id) && !deficit.Causes.Contains(witness.Id), "目击与同期缺粮不可互为前因");
        var before = JsonSerializer.Serialize(report);
        var nextFlash = Submit(world, world.PreviewSignal(2, 0, 2));
        var next = world.FinishYear();
        var anomaly = next.Events.Single(e => e.Kind == "Anomaly");
        Equal(nextFlash.Id, next.Events.Single(e => e.Id == anomaly.Causes.Single()).SourceEventId, "异常线索应回指当年信号");
        Check(next.Events.All(e => e.Kind != "Aid"), "旧赠粮不得计入次年历史");
        CheckHistory(world);
        Equal(before, JsonSerializer.Serialize(world.Reports[0]), "追溯时首年证据须保持不变");
        var linked = Winter('B');
        Submit(linked, linked.PreviewSignal(2, 0, 2));
        Submit(linked, linked.PreviewAid(0, 0, 6));
        Submit(linked, linked.PreviewAid(0, 0, 8));
        var enabler = Submit(linked, linked.PreviewAid(1, 1, 20));
        var transfer = linked.FinishYear();
        var changed = Row(transfer, 0, 0);
        VerifyFoodLedger(transfer);
        Equal(12, changed.FoodReceived, "石脊增至 20 粮后有 12 粮可以转送");
        Equal(8, changed.Shortage, "白湾实际缺口减到 8");
        Equal(0, changed.Outgoing, "跨文明援助影响迁徙");
        var credit = transfer.Events.Single(e => e.Kind == "FoodReceived");
        Check(transfer.Events.Single(e => e.Kind == "Shortage" && e.CivId == 0).Causes.Contains(credit.Id),
            "白湾收支关联实际收到的互助");
        var payment = transfer.Events.Single(e => e.Id == credit.Causes.Single());
        var enabledBy = transfer.Events.Single(e => e.Id == payment.Influences.Single());
        Equal(enabler.Id, enabledBy.SourceEventId, "回查石脊转赠前获得的玩家援粮");
        CheckHistory(linked);
        return "白湾获 6 和 8 粮，石脊获 8 粮后恰留足安全口粮。白湾尚缺 20，迁出 240。逐层追溯收成、寒潮与赐粮，发光只关联目击。仅把石脊赠粮改成 20，石脊转送 12，白湾缺口降到 8，不再迁出。";
    }

    private static World ReplayInputs(World source, bool daily)
    {
        var copy = new World(source.Seed, source.Settings);
        void AdvanceTo(long target)
        {
            if (daily)
                while (copy.Seconds + Day <= target) copy.Step(Day);
            copy.Step(target - copy.Seconds);
        }
        foreach (var command in source.Events.Where(e => e.CommandId != null))
        {
            AdvanceTo(command.Seconds);
            var proposal = command.Kind switch
            {
                "Orbit" => copy.PreviewOrbit(command.TargetId, command.Value),
                "Light" => copy.PreviewLight(command.Value),
                "Aid" => copy.PreviewAid(command.CivId, command.RegionId, command.Amount),
                "Signal" => copy.PreviewSignal(command.TargetId, command.RegionId, command.Pattern),
                _ => throw new InvalidOperationException($"未识别的实发指令 {command.Kind}")
            };
            Equal(command.CommandId, proposal.Id, "重开后的指令编号");
            Submit(copy, proposal);
        }
        AdvanceTo(source.Seconds);
        return copy;
    }

    private static string ReplayWinter()
    {
        var table = new StringBuilder();
        table.AppendLine("| 试验 | 人口规则 | 白湾首年迁出 | 白湾首年余粮 | 首年石脊余粮 | 10 年末摘要前 16 位 |")
             .AppendLine("|---|---|---:|---:|---:|---|");
        foreach (bool natural in new[] { false, true })
        foreach (char mode in "ABC")
        {
            var world = Winter('A', natural);
            Equal(0L, world.Seconds, "重开应从零秒开始");
            Check(world.Paused && world.Climate(2, 0).Cold, "开局暂停且北岸已经处于寒潮");
            Equal("Natural", world.Events.Single().Kind, "尚未操作时应只有自然变化");
            Equal(0, world.Memories.Count + world.Reports.Count, "新局无旧口述和年报");
            world.Step(37);
            if (mode != 'A') Submit(world, world.PreviewOrbit(2, 1.08));
            if (mode == 'C') Submit(world, world.PreviewAid(0, 0, 60));
            Submit(world, world.PreviewSignal(2, 0, 1));
            world.Step(20 * Day);
            Submit(world, world.PreviewSignal(2, 0, 1));
            var first = world.FinishYear();
            var bay = Row(first, 0, 0);
            var ridge = Row(first, 1, 1);
            Equal(mode == 'B' ? 240 : 0, bay.Outgoing, "开局迁徙对照");
            Equal(mode switch { 'A' => 20, 'B' => 0, _ => 26 }, bay.Remaining, "开局余粮对照");
            Equal(mode == 'A' ? 146 : 92, ridge.Remaining, "石脊余粮对照");
            Equal(0, world.Settings.BayAid, "三个实操组均不注入预设援粮");
            Equal(mode == 'C' ? 1 : 0, world.Events.Count(e => e.Kind == "Aid"), "实投指令数量");
            Submit(world, world.PreviewSignal(2, 0, 1));
            Submit(world, world.PreviewSignal(2, 4, 0));
            world.Step(3 * Year + 113);
            Submit(world, world.PreviewLight(1.03));
            world.Step(10 * Year - world.Seconds);
            CheckHistory(world);
            foreach (bool daily in new[] { true, false })
            {
                var copy = ReplayInputs(world, daily);
                Equal(world.Digest(), copy.Digest(), "十年末重放摘要");
                Check(world.AnnualDigests.SequenceEqual(copy.AnnualDigests), "重放逐年摘要需一致");
                Check(world.Memories.SequenceEqual(copy.Memories), "重放目击与异常线索需一致");
                Check(JsonSerializer.Serialize(world.Events) == JsonSerializer.Serialize(copy.Events), "重放干涉顺序需一致");
                Check(JsonSerializer.Serialize(world.Reports) == JsonSerializer.Serialize(copy.Reports), "重放年报和因果证据需一致");
            }
            table.AppendLine($"| {mode} | {(natural ? "自然" : "固定")} | {bay.Outgoing} | {bay.Remaining} | {ridge.Remaining} | {world.Digest()[..16]} |");
        }
        return table.AppendLine().Append("每局先实操，再从同一种子按日和按指令时刻各重开一次。六组分别复核 10 年的状态摘要、操作、目击与年报。").ToString();
    }
}
