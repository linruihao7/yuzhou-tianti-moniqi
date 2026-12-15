using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string StationProposal()
    {
        var world = Partnership();
        for (int year = 1; year <= 6; year++)
        {
            world.FinishYear();
            foreach (int civ in new[] { 0, 1 })
            {
                var state = world.Development(civ);
                Equal(year >= 2, state.Observatory, "第 2 年验收天文");
                Equal(year >= 4, state.Communication, "第 4 年验收通信");
                Equal(year >= 6, state.OrbitalEngineering, "第 6 年验收轨道工程");
                var research = world.DevelopmentHistory.Where(e => e.Year == year && e.CivId == civ
                    && e.Kind is "Research" or "Complete").Single();
                Equal(3 + (year - 1) / 2, research.ProjectId, "每年只研究一项，按天文、通信、轨道先后顺序");
                Equal(year % 2 == 0 ? 20 : 10, research.Progress, "合作预设研究进度");
                Equal(year % 2 == 0 ? 20 : 0, research.Spent, "每项验收时只扣 20 材料");
            }
            Equal("None", world.Station(2).Status, "研究验收年不得提前开工");
        }
        Throws<InvalidOperationException>(() => world.PreviewInspire(0), "研究全部完成不得再次启迪");
        world.Step(Year - 1);
        Equal("None", world.Station(2).Status, "提案前一秒");
        world.Step(1);
        var station = world.Station(2);
        Check(station.Status == "Building" && station.Joint && station.ProposedYear == 7,
            "两人通过研究并连续两年足粮后提议合建");
        Equal(0, station.Invested, "提案同年不出资");
        foreach (int civ in new[] { 0, 1 })
        {
            var proposal = world.Proposal(civ);
            Check(proposal.Year == 7 && proposal.CivId == civ && proposal.Choice == "Joint",
                "两方均需同意合作建设");
            Check(proposal.Joint.Available && !string.IsNullOrWhiteSpace(proposal.Reason), "合建决议需可追溯");
            foreach (var option in new[] { proposal.Solo, proposal.Joint, proposal.Wait }) VerifyScore(option);
            Check(new[] { proposal.Solo, proposal.Wait }.Where(o => o.Available)
                .All(o => o.Score <= proposal.Joint.Score), "合建应优于其他可行选项");
            Check(world.Development(civ).FedYears >= 2, "立项时至少连续两年无饥荒");
        }
        var delayed = new World(Seed, CivSettings.Partnership with
            { NaturalPopulation = false, BayStock = 8, RidgeStock = 8 });
        delayed.Step(2 * Year);
        Submit(delayed, delayed.PreviewLight(.95));
        delayed.Step(4 * Year);
        Check(delayed.Developments.All(d => d.OrbitalEngineering && d.Materials == 10),
            "两方已完成研究且各有足够首期出资");
        Submit(delayed, delayed.PreviewLight(.94));
        delayed.FinishYear();
        Check(delayed.Reports[^1].Rows.All(r => r.Shortage == 4), "仅缺 4 粮的受控饥荒");
        Check(delayed.Developments.All(d => d.FedYears == 0), "饥荒中断足粮累计");
        Check(delayed.Station(2).Status == "None" && delayed.Proposals.All(p => p.Choice == "Wait"), "饥荒时不能立项");
        Submit(delayed, delayed.PreviewLight(.95));
        delayed.FinishYear();
        Check(delayed.Station(2).Status == "None" && delayed.Developments.All(d => d.FedYears == 1),
            "仅恢复一年不得提案");
        delayed.FinishYear();
        Equal(9, delayed.Station(2).ProposedYear, "连续两年无饥荒后恢复立项资格");
        return "合作双方依次在第 2、4、6 年完成天文、通信、轨道工程。每年只投入一个项目，验收时各扣 20 材料。第 7 年比较独建、合建和暂缓，双方同意合建，当年尚未出资。饥荒会中断连续足粮条件。";
    }

    private static string IndependentStation()
    {
        var world = NewCity();
        int civ = world.Settlements.Single().CivId;
        while (world.Reports.Count < 100 && !world.Station(2).Active)
        {
            world.FinishYear();
            var current = world.Station(2);
            if (current.Status == "None") continue;
            Check(world.Development(civ) is { Workshop: true, Observatory: true, Communication: true, OrbitalEngineering: true },
                "独建也须满足全部技术前置条件");
            Check(current.OwnerId == civ && !current.Joint && current.PartnerId < 0, "单文明不得虚构合作方");
            Check(current.Invested is >= 0 and <= 100 && current.Invested == current.OwnerPaid, "独建材料累计");
        }
        var station = world.Station(2);
        Check(station.Active && world.CanTransmit(civ), "工业文明可在百年内独自开通中继站");
        Equal(100, station.OwnerPaid, "独建方承担全部材料");
        Equal(0, station.PartnerPaid, "无虚构合作出资");
        Equal(station.ReadyYear + 1, station.LaunchYear, "满额次年在轨");
        Equal(0, world.Memories.Count, "无需任何玩家光序即可自主建站");
        Check(world.Events.All(e => e.Kind is "Natural" or "Orbit"), "未借助启迪、赐粮、播种或发光");
        var changes = world.OrbitHistory.Where(e => e.Kind == "Contribute").GroupBy(e => e.Year).ToArray();
        Check(changes.Length >= 5 && changes.All(g => g.Sum(e => e.Amount) is > 0 and <= 20),
            "独建每年总投入最多 20");
        int launched = station.LaunchYear;
        world.Step(5 * Year);
        Check(world.Station(2).Active && world.Station(2).LaunchYear == launched, "持续维护时维持同一座在轨设施");
        return $"原初岬海单文明在社会第 {station.ProposedYear} 年独立立项，第 {launched} 年激活。100 材料全部由本方承担，每年最多投入 20。没有玩家发光或启迪，后续五年持续在轨。";
    }

    private static string StationIdentity()
    {
        var world = Partnership();
        var bodies = world.Bodies.ToArray();
        Check(world.Stations.Count == 3 && world.Stations.All(s => s.Status == "None" && !s.Visible),
            "三个行星开局均无设施");
        Rejected(() => world.Station(0), "恒星不能作为中继站行星");
        Rejected(() => world.Station(4), "卫星不能作为中继站行星");
        world.Step(12 * Year);
        var ready = world.Station(2);
        Check(ready.Status == "Ready" && ready.Invested == 100 && !ready.Active, "第 12 年末满额待激活");
        Check(!world.CanTransmit(0) && !world.CanTransmit(1), "满额时通信尚未开放");
        world.Step(Year - 1);
        Equal("Ready", world.Station(2).Status, "不能提前一秒激活");
        world.Step(1);
        var active = world.Station(2);
        Check(active.Status == "Online" && active.Visible && active.Active, "激活后成为可定位的在轨标记");
        Equal(2, active.PlanetId, "母行星为岬海");
        Check(world.Stations.Count(s => s.Visible) == 1 && world.Stations.Any(s => s == active), "合作只建一座站");
        Check(world.CanTransmit(0) && world.CanTransmit(1), "双方可使用同一设施");
        Equal(ready.OwnerId, active.OwnerId, "主建方稳定");
        Equal(ready.PartnerId, active.PartnerId, "合建方稳定");
        Equal(ready.RegionId, active.RegionId, "地表工地可回查");
        Check(bodies.SequenceEqual(world.Bodies), "轨道站不改变天体和引力层级");
        var control = Winter('A');
        control.Step(world.Seconds);
        for (int i = 0; i < 5; i++)
        {
            Near(control.Position(i).X, world.Position(i).X, "附属标记不改变轨道 X");
            Near(control.Position(i).Y, world.Position(i).Y, "附属标记不改变轨道 Y");
        }

        var points = Timeline.Steps(world);
        foreach (var record in world.OrbitHistory.Where(e => e.Kind != "Maintenance"))
        {
            var point = points.Single(p => p.Key == $"R{record.Id:00}");
            Check(point.Kind == record.Kind && point.PlanetId == record.PlanetId && point.Seconds == record.Seconds
                && point.CivId == record.CivId && point.RegionId == record.RegionId, "每次工程记录定位时刻与所属文明");
            Equal(world.AnnualDigests[record.Year - 1], Timeline.ReplayAt(world, point).Digest(),
                "从工程事件回放实际年结状态");
        }
        foreach (var entry in world.DiplomacyHistory)
            Check(points.Any(p => p.Key == $"P{entry.Id:00}" && p.Seconds == entry.Seconds && p.Kind == entry.Kind),
                "外交来源可在年表定位");
        return "第 12 年末筹满，直到第 13 年结算秒才激活。两方共用一座岬海中继站，五天体层级与位置保持一致。各次出资、激活与外交均可回查年表，按轨道记录回放的摘要与原年结一致。";
    }
}
