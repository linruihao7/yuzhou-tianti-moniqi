using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task VerifyWinter(Func<string,Task> capture)
    {
        string start = _world.Digest();
        Check(Council && !Settled && Selected is { Harvest: 96, Used: 4, Remaining: 20 }, "M2 opening");
        Press("lab");
        Press("trial2");
        Press("repeat");
        Check(_replayNote.StartsWith("三次重演逐年一致") && start == _world.Digest(), "isolated ten-year replays");
        await capture("寒潮复现");
        Press("exchange");
        Check(_draft.Rules.BayStock == 150 && _draft.Rules.RidgePreference == .85, "swap resources + preferences");
        Press("less1"); Press("more6"); Press("births");
        Check(_draft.Rules is { ValleyCapacity: 180, BayAid: 10, NaturalPopulation: true }, "adjust settings");
        Press("exitBoard");
        Check(_world.Digest() == start && Council, "lab cancellation");

        Press("orbit"); Press("trial");
        Check(!Council && Food(0, _preview).Shortage == 34, "estimate without disclosing choice");
        Press("cancel");
        Check(_world.Digest() == start && Council, "council cancel orbit");
        Press("lab"); Press("trial2"); Press("startTrial");
        Check(Selected is { Population: 1000, Harvest: 42, Used: 24, Shortage: 34, Outgoing: 240, TargetId: 4 },
            "B migration pre-settlement");
        void PickAction(SettlementReport row)
        {
            var p = _atlas.EventPoint(row.EventId);
            Check(p.X >= 0 && p.Y >= 0, "missing map event " + row.EventId);
            Click(_atlas.Position + p);
            Check(Council && Selected?.EventId == row.EventId, "hit map action " + row.EventId);
        }
        Press("home1");
        var move = Shown.Rows.First(r => r.RegionId == 0);
        PickAction(move);
        Check(move.EventId == 6 && Area == 0 && _world.Paused, "locate E06");
        await capture("迁徙预演");
        Press("trace");
        Check(_trace == 5 && DecisionChain().Select(e => e.Id).SequenceEqual(new long[] { 3, 4, 5, 6 }), "trace E05");
        await capture("缺粮追溯");
        Press("chain0");
        Check(_trace == 3 && Shown.Events.Single(e => e.Id == 3).Influences.Count == 2, "E03 sources");
        Press("chain3"); Check(_trace == 6, "E06 from timeline");
        Shortcut(Key.Escape);
        Check(_trace == 0 && Council, "trace escape");
        Press("resolve");
        Check(Settled && _world.Year == 2 && _world.Reports.Count == 1 && Selected?.FinalPopulation == 760, "commit B");
        var after = _world.Digest();
        await capture("年末结算");
        PickAction(Shown.Rows.First(r => r.RegionId == 1));
        Check(Selected is { Used: 58, Remaining: 92, Outgoing: 0 }, "ridge opens reserves");
        await capture("石脊");
        PickAction(move);
        Check(Selected?.EventId == 6, "find original event after settlement");
        Click(_atlas.Position + _atlas.RegionPoint(4));
        Check(Selected is { Population: 0, Incoming: 240, FinalPopulation: 240, Demand: 0, Harvest: 0 }, "valley arrival");
        Press("resolve");
        Check(!Settled && Selected is { Demand: 24, Harvest: >0 } && _world.Digest() == after, "no double-debit");
        Press("home0"); Check(Selected?.Demand == 76, "year two bay demand");
        Press("backYear"); Check(Settled && Selected?.EventId == 6, "review year one");
        Press("forwardYear"); Check(!Settled && _world.Digest() == after, "return to current");
        Press("speed2"); Tick(.9); Press("play");
        Check(_world.Reports.Count == 10, "10-year report");
        var end = _world.Digest();
        Press("report");
        Check(_reportIndex == 10 && _board == Board.Report, "report opens");
        Press("chartPeople"); Check(!_plotStocks, "population trend");
        Press("chartStocks"); Check(_plotStocks, "stock trend");
        await capture("文明报告");
        Press("earlier"); Press("firstYear"); Press("later"); Press("latest");
        Check(_reportIndex == 10, "annual report navigation");
        Press("firstYear"); Press("reportMap");
        Check(Shown.Year == 1 && Settled && _world.Digest() == end, "history isolation");
        Press("reset"); Press("apply");
        Check(_opening == Winters[2] && _world.Year == 1 && Selected?.Outgoing == 240, "restart B");
        Press("lab"); Press("trial3"); Press("startTrial");
        Check(Selected is { Aid: 60, Remaining: 26, Shortage: 0, Outgoing: 0 }, "C first-year aid");
        Press("resolve"); Press("live");
        Check(Selected?.Aid == 0 && _world.Settlements.Single(s => s.CivId == 0).Stock == 26, "aid paid once");
        Press("lab"); Press("trial1"); Press("startTrial"); Press("resolve");
        Check(Selected is { FinalPopulation: 1000, Remaining: 20, Outgoing: 0 }, "A control");
        Press("lab"); Press("trial0"); Press("startTrial");
        GD.Print($"M2_WINTER_OK   A=20   B=760+240   ridge=92   C=26   replays=3   tenYears={end}");
    }
}
