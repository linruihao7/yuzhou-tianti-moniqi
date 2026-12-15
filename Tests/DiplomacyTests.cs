using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World Partnership() => new(Seed, CivSettings.Partnership);

    private static void VerifyFoodLedger(YearReport report)
    {
        string label = $"社会第 {report.Year} 年";
        var sent = report.Rows.Sum(row => row.FoodSent);
        Equal(sent, report.Rows.Sum(row => row.FoodReceived), $"{label} 互助粮食守恒");
        Equal(sent, report.Diplomacy.Where(e => e.Kind == "Food").Sum(e => e.Amount), $"{label} 运粮额和双方账本一致");
        Check(report.Diplomacy.Count(e => e.Kind is "Food" or "Knowledge") <= 1, $"{label} 一对文明每年只互助一次");
        foreach (var row in report.Rows)
        {
            Check(row.FoodSent >= 0 && row.FoodReceived >= 0 && (row.FoodSent == 0 || row.FoodReceived == 0),
                $"{label} 禁止负数转账或同区互倒粮食");
            int net = row.Initial + row.Harvest + row.Aid + row.FoodReceived - row.FoodSent - row.Demand;
            Equal(Math.Max(net, 0), row.Remaining, $"{label} 库存");
            Equal(Math.Max(-net, 0), row.Shortage, $"{label} 缺口");
            Equal(Math.Clamp(row.Demand - row.Harvest - row.Aid - row.FoodReceived, 0, row.Initial), row.Used, $"{label} 仅本地开仓列入自用");
            if (row.FoodSent > 0)
                Check(row.SafetyReserve > 0 && row.SafetyReserve <= row.Remaining, $"{label} 援助方须保留下一年口粮");
        }
        foreach (var shipment in report.Diplomacy.Where(e => e.Kind == "Food"))
        {
            Check(shipment.FromCivId != shipment.ToCivId && shipment.Amount > 0, $"{label} 运粮双方");
            var donor = Row(report, shipment.FromCivId, shipment.FromRegionId);
            var recipient = Row(report, shipment.ToCivId, shipment.ToRegionId);
            Equal(donor.PlanetId, recipient.PlanetId, $"{label} 不能跨星球运粮");
            Equal(donor.PlanetId, shipment.PlanetId, $"{label} 运粮星球号");
            Equal(donor.SafetyReserve, shipment.Reserve, $"{label} 援助方安全口粮证据");
            Equal(Math.Min(shipment.Requested, shipment.Available), shipment.Amount, $"{label} 不多运或少运");
            if (shipment.Offer is { } offer) VerifyScore(offer);
            if (shipment.Retain is { } retain) VerifyScore(retain);
            Equal(donor.FoodSent, shipment.Amount, $"{label} 减库存");
            Equal(recipient.FoodReceived, shipment.Amount, $"{label} 加库存");
            var inbound = report.Events.Single(e => e.Id == shipment.SourceEventId);
            var outbound = report.Events.Single(e => e.Kind == "FoodSent");
            Check(inbound.Kind == "FoodReceived" && inbound.Causes.Contains(outbound.Id),
                $"{label} 受援事件须可回查发出方");
            Check(inbound.CivId == recipient.CivId && outbound.CivId == donor.CivId,
                $"{label} 双方可分别查账");
        }
    }

    private static string FoodExchange()
    {
        foreach (bool natural in new[] { false, true })
        {
            foreach (bool reverse in new[] { false, true })
            {
                int donor = reverse ? 0 : 1, recipient = 1 - donor;
                var world = Distant(new CivSettings(natural, reverse ? 200 : 0, reverse ? 0 : 200));
                int retained = natural ? 101 : 100;
                var before = world.Digest();
                var forecast = world.Forecast();
                VerifyFoodLedger(forecast);
                Equal(before, world.Digest(), "预演不得入账或改变信任");
                var report = world.FinishYear();
                VerifyFoodLedger(report);
                Equal(forecast.Relations, report.Relations, "预演和年末的关系判定");
                Check(forecast.Diplomacy.Select(e => (e.Id, e.Kind, e.Amount)).SequenceEqual(
                    report.Diplomacy.Select(e => (e.Id, e.Kind, e.Amount))), "预演和年末的运粮顺序");
                var giver = Row(report, donor, donor);
                var receiver = Row(report, recipient, recipient);
                Equal(58, giver.Used, "仅本地开仓");
                Equal(142 - retained, giver.FoodSent, "只转出超过安全口粮的部分");
                Equal(retained, giver.Remaining, "保留给下一年的口粮");
                Equal(58 - giver.FoodSent, receiver.Shortage, "受援后缺口");
                Equal(0, receiver.Outgoing, "受援后缺口低于 20% 就不应迁徙");
                Equal(0, report.Rows.Sum(row => row.Aid), "文明互助不计作玩家赐粮");
                Equal(giver.FoodSent, world.Relations.FoodTotal, "互助总量只记一次");
                Equal(10, world.Relations.Trust, "履约增加十点信任");
            }
        }

        // 收成 42、开仓 58，次年须留 101。库存 159 恰好无余，160 才有第一份余粮。
        for (int stock = 158; stock <= 161; stock++)
        {
            var world = Distant(new CivSettings(BayStock: 0, RidgeStock: stock));
            var report = world.FinishYear();
            VerifyFoodLedger(report);
            Equal(Math.Max(stock - 159, 0), Row(report, 1, 1).FoodSent, "安全口粮两侧");
        }
        var combined = Distant(new CivSettings(BayStock: 0, RidgeStock: 200));
        Submit(combined, combined.PreviewAid(0, 0, 54));
        var both = combined.FinishYear();
        VerifyFoodLedger(both);
        Equal(54, Row(both, 0, 0).Aid, "赐粮单独入账");
        Equal(4, Row(both, 0, 0).FoodReceived, "已赐粮时只补剩余缺口");
        Equal(0, Row(both, 0, 0).Remaining + Row(both, 0, 0).Shortage, "刚好满足需求");
        return "调轨后收 42、需 100、库存 200 的援助方先自用 58。固定人口留 100、出 42，自然人口留 101、出 41。双方互换后数量一致。玩家另赐 54 粮时，另一文明只补足剩余 4 粮。";
    }

    private static string KnowledgeExchange()
    {
        var initial = Winter('A');
        var contact = initial.DiplomacyHistory.Single(e => e.Kind == "Contact");
        Check(initial.Relations.Contacted && initial.Relations.Trust == 0 && contact.Seconds == 0, "相邻初始接触与零信任");
        Check(initial.Regions(2)[contact.FromRegionId].Neighbors.Contains(contact.ToRegionId), "初次接触应来自同星相邻地区");
        var other = NewCity();
        Check(!other.Relations.Contacted && other.DiplomacyHistory.Count == 0, "单文明无接触、无知识交换");
        for (int advanced = 0; advanced < 2; advanced++)
        {
            var world = Winter('A');
            int recipient = 1 - advanced;
            Submit(world, world.PreviewInspire(advanced));
            var early = world.Development(recipient);
            var report = world.FinishYear();
            VerifyFoodLedger(report);
            var shared = report.Diplomacy.Single(e => e.Kind == "Knowledge");
            Check(shared.Amount is >= 1 and <= 3 && shared.FromCivId == advanced && shared.ToCivId == recipient,
                "已掌握更多研究的一方分享给进度较低者");
            Equal(early.ProjectId, shared.ProjectId, "知识只进入对方当前合格项目");
            Equal(shared.Amount, report.Relations.KnowledgeTotal, "交换知识计数");
            var revised = world.Development(recipient);
            var application = world.DevelopmentHistory.Single(d => d.DiplomacyEventId == shared.Id);
            Check(application.ProjectId == early.ProjectId && application.Knowledge == shared.Amount
                && application.CivId == recipient, "研究投入必须关联实际接收的知识额度与原外交记录");
            Check(revised.Progress >= shared.Amount && revised.Progress - early.Progress <= 10,
                "自产与分享合计不超过年度 10 点");
            Check(!revised.Workshop && !revised.Observatory && !revised.Communication && !revised.OrbitalEngineering,
                "知识不能直接解锁工坊及后续科技");
            Equal(early.Materials, revised.Materials, "未完工的知识交换不扣材料");
            Equal(0, report.Relations.FoodTotal, "知识不挪用粮食账");
        }
        var simultaneous = Partnership();
        Submit(simultaneous, simultaneous.PreviewInspire(1));
        var foodFirst = simultaneous.FinishYear();
        VerifyFoodLedger(foodFirst);
        Check(foodFirst.Diplomacy.Any(e => e.Kind == "Food") && foodFirst.Diplomacy.All(e => e.Kind != "Knowledge"),
            "同年发生生存求助时优先运粮，不再交换知识");
        return "同星相邻的白湾与石脊以零信任建立接触。单独启迪任一方后，知识只推进另一方的在研工坊，年度研究合计至多 10 点。遇到缺粮时同年只处理粮食。";
    }

    private static string TrustLedger()
    {
        using var disk = new DiskCase();
        var winter = Distant(new CivSettings(BayStock: 0, RidgeStock: 200));
        var first = winter.FinishYear();
        var gift = first.Diplomacy.Single(e => e.Kind == "Food");
        Equal(0, gift.TrustBefore, "首次信任初值");
        Equal(10, gift.TrustAfter, "履约信任");
        Check(first.Relations is { PledgeYear: 2, PledgedBy: 1, PledgedTo: 0, PledgedAmount: 41 }
            && first.Relations.PledgeEventId == gift.Id, "承诺需关联供粮方、接收方、次年上限和来源事件");
        var promise = disk.Store.Save(winter, "互助承诺尚未到期");
        var second = winter.FinishYear();
        var breach = second.Diplomacy.Single(e => e.Kind == "Breach");
        Equal(gift.Id, breach.PledgeEventId, "违约应能追溯至前一年的互助承诺");
        Equal(10, breach.TrustBefore, "违约前信任");
        Equal(-5, breach.TrustAfter, "违约应扣 15 点");
        Equal(-5, winter.Relations.Trust, "关系状态与历史同步");
        Equal(41, winter.Relations.FoodTotal, "违约没有虚增粮食");
        var restored = disk.Store.Load(promise);
        restored.FinishYear();
        SameState(winter, restored, "读档后兑现承诺或记录违约");
        var refusal = Distant(new CivSettings(BayStock: 0, RidgeStock: 200, RidgePreference: 0));
        var refused = refusal.FinishYear();
        Check(refused.Diplomacy.Any(d => d.Kind == "Refuse") && refused.Events.Any(e => e.Kind == "Refuse"),
            "拒绝请求也应保留原因");
        Equal(0, refusal.Relations.Trust, "无承诺时拒绝不会扣除信任");
        Equal(0, refusal.Relations.FoodTotal, "拒绝时不运粮");
        var broken = Distant(CivSettings.Partnership with { RidgeStock = 200 });
        broken.Step(2 * Year);
        Check(!broken.Relations.Cooperative && broken.Relations.Trust == -5, "履约后违约导致退出合作");
        for (int level = -100; level <= 100; level++)
        {
            Equal(Math.Min(100, level + 10), RelationState.AdjustTrust(level, true), "履约信任上限");
            Equal(Math.Max(-100, level - 15), RelationState.AdjustTrust(level, false), "违约信任下限");
        }
        Rejected(() => RelationState.AdjustTrust(-101, false), "低于关系下限");
        Rejected(() => RelationState.AdjustTrust(101, true), "高于关系上限");
        var team = Partnership();
        Check(team.Settings.Cooperation && team.Relations.Contacted, "合作预设应已接触");
        Throws<ArgumentException>(() => new World(Seed, new CivSettings(Primordial: true, Cooperation: true)),
            "工业合作与荒芜原初开局互斥");
        for (int i = 0; i < 30; i++)
        {
            var report = team.FinishYear();
            VerifyFoodLedger(report);
            if (i < 2)
            {
                Equal(i + 4, Row(report, 0, 0).FoodReceived, "合作开局两年援粮");
                Equal((i + 1) * 10, team.Relations.Trust, "连续履约");
            }
        }
        int trust = 0;
        foreach (var entry in team.DiplomacyHistory)
        {
            Equal(trust, entry.TrustBefore, "历史前后信任连续");
            Check(entry.TrustAfter is >= -100 and <= 100 && entry.Text.Length > 0, "关系变化必须可解释且不越界");
            if (entry.Kind is "Food" or "Knowledge")
                Equal(Math.Min(trust + 10, 100), entry.TrustAfter, "履约增加 10 点");
            if (entry.Kind == "Breach")
                Equal(Math.Max(trust - 15, -100), entry.TrustAfter, "违约扣 15 点");
            trust = entry.TrustAfter;
        }
        Equal(trust, team.Relations.Trust, "历史可重算当前信任");
        return "合作开局前两年白湾受援 4、5，信任升至 20。另存一局首年信任升至 10，次年安全库存不足造成违约，信任降至 −5。读回承诺时刻后续跑，事件与摘要相同。";
    }
}
