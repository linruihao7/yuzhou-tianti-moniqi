using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    // 固定人口时，光度 0.95 令两地恰好各收 100，正好维生，无本地生产盈余。
    private static World LimitedStation()
    {
        var world = new World(Seed, CivSettings.Partnership with { NaturalPopulation = false });
        world.Step(2 * Year);
        Submit(world, world.PreviewLight(.95));
        world.Step(6 * Year);
        Check(world.Developments.All(d => d.Materials == 0), "三项研究和第一期工程恰好耗尽初始材料");
        Check(world.Reports[^1].Rows.All(r => r.Harvest == 100 && r.Demand == 100 && r.Shortage == 0),
            "控制粮食恰好充足，只制造材料短缺");
        Check(world.Station(2) is { Status: "Building", Invested: 20 }, "第 8 年末已完成首笔工程出资");
        world.FinishYear();
        return world;
    }

    private static void RestoreFunds(World world)
    {
        Submit(world, world.PreviewLight(1));
        world.Step(2 * Year);
        Submit(world, world.PreviewLight(.95));
        world.Step(2 * Year);
    }

    private static string StationPause()
    {
        using var disk = new DiskCase();
        var world = LimitedStation();
        var paused = world.Station(2);
        Check(paused.Status == "Paused" && paused.Invested == 20 && !paused.Active, "库存耗尽时保留首笔 20 材料");
        var stop = world.OrbitHistory.Single(e => e.Kind == "Pause");
        Check(stop.Year == 9 && stop.Invested == 20 && stop.Text.Contains("材料"), "材料暂停应有证据");
        Check(world.OrbitHistory.All(e => e.Year != 9 || e.Kind != "Contribute"), "暂停年零投入");
        var slot = disk.Store.Save(world, "材料不足的合建工程");
        var stagnant = disk.Store.Load(disk.Store.Fork(slot, "没有增产"));
        stagnant.Step(10 * Year);
        Equal(20, stagnant.Station(2).Invested, "十年不增产仍保留原有投入");
        Check(stagnant.Station(2).Status == "Paused" && stagnant.OrbitHistory.All(e => e.Kind != "Launch"),
            "时间经过不能代替材料");
        RestoreFunds(world);
        var resume = world.OrbitHistory.Single(e => e.Kind == "Resume");
        Check(resume.Year == 10 && world.Station(2) is { Status: "Ready", Invested: 100, ReadyYear: 13 },
            "补充资源后续建，第 13 年末达到 100");
        Equal(100, world.OrbitHistory.Where(e => e.Kind == "Contribute").Sum(e => e.Amount), "恢复不重复扣付旧投入");
        var loaded = disk.Store.Load(slot);
        RestoreFunds(loaded);
        SameState(world, loaded, "暂停存档复工");
        var hungry = Partnership();
        hungry.Step(8 * Year);
        Submit(hungry, hungry.PreviewLight(.6));
        while (hungry.Reports.Count < 11 && hungry.Reports[^1].Rows.All(r => r.Shortage == 0)) hungry.FinishYear();
        Check(hungry.Reports[^1].Rows.Any(r => r.Shortage > 0) && hungry.Developments.Any(d => d.Materials > 0),
            "饥荒试验应有足够材料");
        Check(hungry.Station(2).Status == "Paused" && hungry.Station(2).Invested < 100, "饥荒优先暂停施工");
        VerifyPartnerWithdrawal();
        return "固定人口下调光至 0.95，两地各收 100，足粮却没有新的材料。第 8 年累计 20，第 9 年停工。未增产分支再过十年仍是 20。增产两年后原工程第 13 年筹满，读回暂停档的复工结果相同。另测饥荒、违约退出。退出时保留 60 材料，恢复互助后继续投入，未重复扣付。";
    }

    private static void VerifyPartnerWithdrawal()
    {
        var world = new World(Seed, CivSettings.Partnership with
            { NaturalPopulation = false, BayStock = 24, RidgeStock = 140 });
        world.Step(8 * Year);
        Submit(world, world.PreviewLight(.6));
        world.FinishYear();
        Submit(world, world.PreviewAid(1, 1, 112));
        var pledge = world.FinishYear().Diplomacy.Single(d => d.Kind == "Food");
        Equal(64, pledge.Amount, "石脊保留口粮后运出可用余粮");
        var failure = world.FinishYear().Diplomacy.Single(d => d.Kind == "Breach");
        Equal(pledge.Id, failure.PledgeEventId, "合建方退出前发生真实违约");
        var stopped = world.Station(2);
        Check(world.Relations.Trust == -5 && !world.Relations.Cooperative && stopped.Invested == 60
            && stopped.Status == "Paused" && stopped.Reason.Contains("退出"), "违约使合作方退出，保留已付材料");
        Submit(world, world.PreviewLight(1));
        var reopened = world.FinishYear();
        Check(reopened.Rows.All(r => r.Shortage == 0) && world.Station(2).Status == "Paused",
            "恢复粮食不能单独重建合作意愿");
        Submit(world, world.PreviewLight(.85));
        Submit(world, world.PreviewAid(1, 1, 200));
        world.FinishYear();
        Check(world.Relations.Trust == 5 && world.Relations.Cooperative && world.Station(2).Invested == 80,
            "重新履约后恢复施工");
        Submit(world, world.PreviewLight(1));
        world.FinishYear();
        Check(world.Station(2) is { Status: "Ready", Invested: 100, OwnerPaid: 50, PartnerPaid: 50 },
            "恢复后完成所有出资而不重复扣费");
    }

    private static string StationUpkeep()
    {
        using var disk = new DiskCase();
        var world = LimitedStation();
        RestoreFunds(world);
        Check(world.Developments.All(d => d.Materials == 0), "有限材料场景在筹满后无余料");
        world.FinishYear();
        var original = world.Station(2);
        Check(original is { Active: true, LaunchYear: 14, MissedYears: 0 }, "激活当年不提前收取维护费");
        world.FinishYear();
        Check(world.Station(2) is { Active: true, MissedYears: 1 }, "一次欠费仍可通信");
        var saved = disk.Store.Snapshot(world, "第一次欠费");
        var rescue = disk.Store.Load(disk.Store.Fork(saved, "及时维护"));
        Submit(rescue, rescue.PreviewLight(1));
        rescue.FinishYear();
        Check(rescue.Station(2) is { Active: true, MissedYears: 0 }, "中间成功支付一次即清空连续欠费计数");
        Check(rescue.OrbitHistory.All(e => e.Kind != "Offline"), "补上当年费用能够避免离线");
        world.Step(Year - 1);
        Check(world.Station(2).Active, "连续欠费未到两年不能提前离线");
        world.Step(1);
        var offline = world.Station(2);
        Check(offline.Status == "Offline" && !offline.Active && offline.Visible, "第二次欠费后离线，站体仍可见");
        Check(!world.CanTransmit(0) && !world.CanTransmit(1), "离线后双方均无通信能力");
        Equal(100, offline.Invested, "离线不销毁设施");
        var loaded = disk.Store.Load(disk.Store.Save(world, "可见但离线"));
        SameState(world, loaded, "离线状态及欠费年限");
        Submit(world, world.PreviewLight(1));
        world.FinishYear();
        var restored = world.Station(2);
        Check(restored is { Status: "Online", MissedYears: 0 } && world.CanTransmit(0) && world.CanTransmit(1),
            "补足当年维护费后恢复通信");
        Equal(original.LaunchYear, restored.LaunchYear, "恢复不重建站体");
        Equal(100, restored.Invested, "维护不重复算作建造费用");
        Equal(38, world.Developments.Sum(d => d.Materials), "两处盈余产 40，只交当年 2 材料");
        Check(world.OrbitHistory.Single(e => e.Kind == "Offline").Year == 16
            && world.OrbitHistory.Single(e => e.Kind == "Restore").Year == 17, "启停年份与工程记录一致");
        world.FinishYear();
        Equal(76, world.Developments.Sum(d => d.Materials), "正常在轨年度继续收取 2 材料");
        return "有限材料组第 14 年在轨，第 15 年首次欠费，第 16 年连续欠费离线，标记仍在。第 17 年两地生产 40 材料，支付当年 2 材料后恢复，库存合计 38。另一分支提前维护，当年清零欠费且从未离线。";
    }

    private static string Contributions()
    {
        var world = Partnership();
        int[] paid = [0, 0];
        int[] materials = [70, 70];
        for (int year = 1; year <= 20; year++)
        {
            var report = world.FinishYear();
            VerifyFoodLedger(report);
            var orbit = world.OrbitHistory.Where(e => e.Year == year).ToArray();
            var debits = orbit.Where(e => e.Kind is "Contribute" or "Maintenance").ToArray();
            var construction = debits.Where(e => e.Kind == "Contribute").ToArray();
            int annual = construction.Sum(e => e.Amount);
            Equal(year is >= 8 and <= 12 ? 20 : 0, annual, "年度工程投入上限与实际贡献");
            if (annual > 0) Check(construction.Select(e => e.CivId).Order().SequenceEqual(new[] { 0, 1 }),
                "合作期两方每年各有一笔");
            Equal(year > 13 ? 2 : 0, debits.Where(e => e.Kind == "Maintenance").Sum(e => e.Amount), "共同设施维护总额");
            foreach (int civ in new[] { 0, 1 })
            {
                int produced = report.Rows.Where(r => r.CivId == civ && r.Harvest > r.Demand).Sum(_ => 20);
                int research = year is 2 or 4 or 6 ? 20 : 0;
                var ledger = world.DevelopmentHistory.Where(e => e.Year == year && e.CivId == civ).ToArray();
                Equal(produced, ledger.Sum(e => e.Produced), "每处盈余工坊年产 20 材料");
                var outgoing = debits.Where(e => e.CivId == civ).ToArray();
                Equal(research + outgoing.Sum(e => e.Amount), ledger.Sum(e => e.Spent), "总支出按研究、工程和维护分列");
                foreach (var payment in outgoing)
                {
                    var linked = ledger.Single(e => e.Id == payment.DevelopmentId);
                    Equal(payment.CivId, linked.CivId, "出资方");
                    Equal(payment.Amount, linked.Spent, "出资记录与发展支出同额");
                    Equal(payment.Before, linked.MaterialsBefore, "出资前库存");
                    Equal(payment.After, linked.MaterialsAfter, "出资后库存");
                    Equal(payment.Before - payment.Amount, payment.After, "出资前后守恒");
                    Check(payment.After >= 0 && payment.Seconds == report.EndSeconds, "工程支出非负且在实际年末入账");
                    if (payment.Kind == "Contribute") paid[civ] += payment.Amount;
                }
                materials[civ] += produced - research - outgoing.Sum(e => e.Amount);
                Equal(materials[civ], world.Development(civ).Materials, "独立累计双方材料账本");
            }
            Equal(paid.Sum(), world.Station(2).Invested, "累计出资应等于项目进度");
        }
        Check(paid.SequenceEqual(new[] { 50, 50 }), "共同建站各贡献一半");
        return "核对 20 个年末的两本材料账。从每方 70 期初材料开始，按实际收成验算生产，逐项扣研究、建设与年度维护费。第 8 至 12 年双方各出 10，合计每年 20。每笔支出均可回查原发展记录和余额，最终各出 50。";
    }
}
