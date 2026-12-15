using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task VerifySlice(Func<string, Task> capture)
    {
        var start = _world.Digest();
        Check(_atlas.IsShowingForecast && _world.Paused && _opening == Winters[0] && Area == 0 &&
            _world.NaturalFactor == .94 && _world.Climate(2, 0).Cold, "opening forecast visible at first frame");
        ulong openingMs = Time.GetTicksMsec();
        Check(openingMs < 30000, "forecast within 30 seconds");
        GD.Print($"M3_FORECAST_MS={openingMs}");
        await capture("寒潮预报");
        foreach (string tool in new[] { "orbit", "light", "aid", "signal" })
        {
            Press(tool);
            Check(Editing && _world.Paused, "time lock " + tool);
            if (tool == "light") _slider.Value = .60;
            if (tool == "aid")
            {
                Check(_preview is { Amount: 60 }, "light to grain default");
                _slider.Value = 1; Check(_preview!.Amount == 1, "least aid");
                _slider.Value = 200; Check(_preview.Amount == 200, "greatest aid");
                Shortcut(Key.Left); Check(_preview.Amount == 199, "grain adjustment");
                Click(_atlas.Position + _atlas.RegionPoint(1));
                Shortcut(Key.Tab);
                Check(Area == 0 && _surface && _preview.RegionId == Area, "local target frozen");
            }
            if (tool == "signal")
            {
                Press("pattern1"); Shortcut(Key.Right);
                Check(_preview is { Pattern: 2 } && _atlas.IsShowingIntervention, "cycle patterns");
                Press("dim"); Check(_atlas.ReducedFlash, "reduce flash on"); Press("dim");
            }
            Shortcut(Key.Escape);
            Check(!Editing && Council && _world.Digest() == start, "cancel " + tool);
        }
        Press("orbit"); Press("trial"); Press("apply");
        Check(Selected is { Shortage: 34, Outgoing: 240 }, "B in default opening");
        Press("resolve");
        var b = _world.Digest();
        Press("records");
        Check(_board == Board.Chronicle && _results.Length > 0 && _results.All(e => e.Major), "major events only");
        Press("event" + Array.FindIndex(_results, e => e.Kind == "Migrate"));
        Check(_entry?.Kind == "Migrate" && _entry.Key == "E06", "migration index");
        await capture("迁徙索引");
        Press("relation1"); Check(_links[0].Target.Kind == "Arrive", "outcome");
        Press("link0"); Check(_entry?.Area == 4, "arrival");
        Shortcut(Key.Escape); Check(_entry?.Kind == "Migrate" && _relation == 1, "return to origin");
        Press("relation0");
        foreach (var kind in new[] { "Shortage", "Harvest", "Cold" })
        {
            Check(_links[0].Role == (kind == "Harvest" ? "收支输入" : "直接触发"), "edge meaning");
            Press("link0"); Check(_entry?.Kind == kind, "chain " + kind);
        }
        Check(_links.Length == 2 && _links.All(l => l.Role == "共同影响") &&
            _links[0].Target.Kind == "Natural" && _links[1].Target.Kind == "Orbit", "joint influences");
        await capture("因果回看");
        Press("link1"); Check(_entry?.Kind == "Orbit", "original world operation");
        Press("backLink"); Press("locate");
        Check(Area == 0 && Council && Settled && _yearView == 1 && _trace == 3 && b == _world.Digest(), "historical map");
        Press("aid"); Press("cancel");
        Check(_trace == 3 && _yearView == 1 && _returnEntry == "E03" && _world.Digest() == b, "cancel returns to historical record");
        Press("records"); Check(_entry?.Kind == "Cold", "map back to same record");
        Press("category1");
        Check(_results.First().At >= _results.Last().At && _results.Count(e => e.Kind == "Orbit") == 1, "latest first");
        Press("order");
        Check(_results.SequenceEqual(_results.OrderBy(e => e.At)), "ascending");
        Press("next"); Press("prev");
        Press("cycleBody"); Press("cycleBody"); Press("cycleBody"); Press("cycleArea"); Press("cycleCiv");
        Check(_results.Count(e => e.Annual != null) == 4 && _results.Any(e => e.Study?.Kind == "Pause") && _results.All(e => e.Body == 2 && e.Area == 0 && e.Civ == 0), "three filters");
        Press("category3"); Check(_entry == null, "empty set");
        Press("clearFilters"); Press("exitBoard");
        Check(b == _world.Digest() && _trace == 3, "unchanged after history");
        Press("reset"); Press("apply");
        Check(_previousWinter is { Moved: 240, Bay: 0, Ridge: 92 } && start == _world.Digest(), "retain first-year summary");
        Press("orbit"); Press("trial"); Press("apply"); Press("resolve");
        Check(_world.Digest() == b, "identical seed and command");
        Press("reset"); Press("apply");
        Press("orbit"); Press("trial"); Press("apply"); Press("aid");
        Check(_preview is { Amount: 60, OldValue: 24, Value: 84 } && Food(0, _preview).Remaining == 26, "preview C");
        await capture("赐粮预览");
        Press("apply");
        Check(_atlas.IsShowingIntervention && _world.Civilizations[0].Stock == 84 && Selected is { Initial: 24, Aid: 60, Remaining: 26, Outgoing: 0 }, "immediate C");
        await capture("赐粮入库");
        Press("resolve");
        Check(Selected?.Remaining == 26 && _world.Civilizations[0].Stock == 26 && _world.Civilizations[1].Stock == 92, "paid once");
        await capture("重开核对");
        Press("records"); Press("category2"); Press("event0");
        Check(_results.Length == 2 && _entry?.Kind == "Aid" && _links.Single().Target.Kind == "Balance", "gift indexed once");
        Press("exitBoard");
        Press("live");
        Click(_atlas.Position + _atlas.RegionPoint(2));
        Check(Area == 2 && _keys["aid"].Disabled && !_keys["signal"].Disabled, "empty port");
        Press("signal"); Press("pattern2"); Press("apply");
        Check(_world.Memories.Count == 0 && _world.Events[^1] is { Pattern: 2, WitnessCount: 0 }, "unseen");
        await capture("无人目击");
        Press("findPeople"); Check(Area == 0, "return to occupied bay");
        Press("signal"); Press("pattern1");
        Check(_preview is { Pattern: 1, WitnessCount: 1 }, "witness area");
        await capture("光序预览");
        Press("apply");
        Press("signal"); Press("pattern1"); Press("apply");
        Check(_world.Memories.Count == 1 && _world.Events[^1].Observations.Count == 0, "deduplicated");
        Press("resolve"); Press("live");
        Press("signal"); Press("pattern1"); Press("apply");
        Check(_world.Memories.Count == 2 && LatestMemory is { Anomaly: true, PreviousYear: 2 }, "repeat in later year");
        await capture("异常线索");
        Press("oral"); Check(_results.Length == 2 && _entry?.Kind == "Anomaly" && _links.Length == 2, "world and oral history");
        await capture("居民口述");
        Press("link1"); Check(_entry?.Kind == "Witness" && _entry.Year == 2, "prior local account");
        Press("locate"); Check(_yearView == 2 && LatestMemory?.Anomaly == false, "no future memory on map");
        Press("live"); Press("resolve");
        Press("records"); Press("category3");
        Check(_results.Length == 2, "memory indexed once after settlement");
        Press("category2");
        Check(_results.Count(e => e.Kind == "Signal") == 4, "inputs not duplicated across years");
        Press("relation2"); Check(_links.All(l => l.Role == "同年发生"), "unrelated contemporary events");
        Press("exitBoard");
        var replay = _world.Digest();
        Press("reset"); Press("apply");
        Check(_world.Digest() == start && _atlas.IsShowingForecast && _world.Memories.Count == 0, "restart slice");
        Press("orbit"); Press("trial"); Press("apply");
        Press("aid"); _slider.Value = 14; Press("apply");
        Check(Selected is { Shortage: 20, Outgoing: 240 }, "partial relief");
        Click(_atlas.Position + _atlas.RegionPoint(4));
        Press("signal"); Press("apply");
        Press("resolve"); Press("records"); Press("category2"); Press("event0"); Press("locate");
        Check(LocatedSignal?.Input?.WitnessCount == 0 && Selected?.FinalPopulation == 240,
            "unoccupied at flash, occupied at year end");
        await capture("迁入前目击");
        Press("records"); Press("category2"); Press("event1"); Press("link0");
        Check(_entry?.Kind == "Shortage" && _links.Any(l => l.Role == "缓解缺口" && l.Target.Kind == "Aid"), "aid mitigates shortage");
        Press("exitBoard"); Press("reset"); Press("apply");
        Press("signal"); Press("apply"); Press("day"); Press("signal"); Press("apply");
        Step(30 * World.YearSeconds - World.DaySeconds);
        ShowYear(30);
        Check(LatestMemory != null && !_atlas.IsMemoryFaded(0), "repeat refreshes oral memory in archived year 30");
        Press("live"); Press("day");
        Check(_atlas.IsMemoryFaded(0), "memory fades after 30 full years");
        Press("resolve");
        Check(_atlas.IsMemoryFaded(0), "archived year 31");
        Press("reset"); Press("apply");
        Check(start == _world.Digest(), "freeze history never changes a new game");
        Press("aid");
        _world.Step(1); // Simulate an external tick while waiting for confirmation.
        Press("apply");
        Check(_preview is { Seconds: 1, OldValue: 24 } && _world.Events.Count == 1, "stale preview refreshed, not applied");
        Press("cancel"); Press("reset"); Press("apply");
        Check(start == _world.Digest(), "restart after stale preview");
        GD.Print("M3_BOUNDARY_OK   partialAid=14   shortage=20   witnesses=0   laterArrival=240   oralFade=30y");
        GD.Print($"M3_SLICE_OK   firstFrame=forecast   aid=24+60->84->26   empty=0   oral=2   anomaly=1   layers=4   replay={replay}");
    }
}
