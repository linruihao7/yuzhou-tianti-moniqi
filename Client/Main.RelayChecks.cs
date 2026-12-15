using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private async Task VerifyRelay(string[] args, Func<string,Task> capture)
    {
        Check(_testing && _archivePath.Contains("test-runs"), "isolated relay saves");
        _archivePath = Path.Combine(_archivePath, "双城合作");
        _store = null;
        _leftSlot = _rightSlot = _picked = null;
        _group = 0;
        string start = _world.Digest();
        Press("origins"); Press("selectJoint");
        await capture("双城合作");
        Press("startOrigin");
        Check(_world.Settings == CivSettings.Partnership && LifeView && _world.Relations is { Contacted:true, Trust:0 }, "partner opening");
        string initial = _world.Digest();
        Press("year");
        Check(_world.Relations.Trust == 10 && _world.Relations.FoodTotal == 4, "first delivery");
        await capture("援粮路线");
        Press("relay");
        Check(_board == Board.Relay && Ledger()[0].Kind == "跨城援粮", "resource ledger");
        await capture("互助与信任");
        Press("ledger0");
        Check(_entry?.Exchange is { Kind:"Food", Amount:4 } && _links.Any(l => l.Target.Annual?.Kind == "FoodReceived"), "two sides of shipment");
        await capture("双方记账");
        Press("exitBoard"); Press("relay"); Press("spaceYear");
        Check(_world.Relations.Trust == 20 && _world.Development(0).Observatory, "trust and astronomy");
        Press("spaceTab1"); Press("spaceCiv1"); Press("spaceCiv0");
        await capture("观测台");
        Press("spaceNext"); Press("spaceNext");
        Check(_world.Reports.Count == 6 && _world.Developments.All(d => d.OrbitalEngineering) &&
            Project.Status == "None", "one annual project before proposal");
        Press("spaceNext");
        Check(Project is { Status:"Building", Joint:true, ProposedYear:7 }, "autonomous joint proposal");
        await capture("合建议案");
        Press("proposal0");
        Check(_explained == 0 && ShownProposal.Solo.Reason.Contains("评分较低"), "explain alternative");
        Press("proposal1");
        Check(_explained == 1 && ShownProposal.Joint.Reason.Contains("信任"), "explain joint vote");
        Press("spaceYear");
        Check(Project is { OwnerPaid:10, PartnerPaid:10, Invested:20 }, "first material transfer");
        await capture("双方出资");
        Press("ledger0");
        Check(_entry?.Orbit?.Kind == "Contribute" && _links[0].Target.Study?.Spent == 10, "orbital material trail");
        Press("link0");
        Check(_entry?.Study?.Kind == "Contribute" && _links.Any(l => l.Role == "上笔材料"), "construction account");
        await capture("材料追溯");
        Press("exitBoard");
        await capture("地表工地");
        Press("vault"); _saveName.Text = "双城 · 在建"; Press("newSave");
        var construction = _activeSlot!;
        string building = _world.Digest();
        Press("exitBoard"); Press("relay"); Press("spaceTab2"); Press("spaceNext");
        Check(Project is { Status:"Ready", Visible:false, ReadyYear:12, Invested:100 }, "one year to commission");
        await capture("等待激活");
        Press("spaceLaunch");
        Check(Project is { Active:true, LaunchYear:13, OwnerPaid:50, PartnerPaid:50 } && _world.CanTransmit(1) &&
            _world.CanTransmit(0) && _world.Paused, "online");
        string success = _world.Digest();
        await capture("中继站在轨");
        void SelectByMarker()
        {
            Press("body2");
            Check(!_stationSelected, "clear station");
            Click(_atlas.Position + _atlas.RelayPoint(2));
            Check(_stationSelected && _world.Paused && !_surface && _atlas.Following, "pick actual relay");
        }
        Press("spaceMap"); SelectByMarker();
        Check(_world.Digest() == success, "view leaves world intact");
        Check(!_keys["findPeople"].Visible && !_keys["locateStation"].Visible, "map toolbar spacing");
        await capture("选中中继站");
        Press("stationLog"); Press("ledger0");
        Check(_entry?.Orbit?.Kind == "Launch" && _links[0].Target.Orbit?.Kind == "Ready", "launch to history");
        await capture("工程档案");
        Press("locate");
        Check(_stationSelected && !_surface, "history to marker");
        Press("vault"); _saveName.Text = "双城 · 在轨"; Press("newSave");
        var online = _activeSlot!;
        TransferRelay(args, construction, online, building, success);
        Press("setRight"); SelectSaved(construction); Press("setLeft"); Press("compare"); Press("align");
        Check(_comparison?.Aligned == true && _comparison.Left.Digest() == success &&
            Store.Load(construction).Digest() == building, "align construction without changing save");
        Press("replayRight"); Press("playLast");
        Check(_steps[_cursor].Kind == "Launch" && _playFrame!.Digest() == success, "replay launch");
        await capture("工程重放");
        Press("shelf0"); SelectSaved(construction); Press("load"); Press("confirmArchive");
        Check(_world.Digest() == building && LifeView, "reload partial contributions");
        for (int trial = 2; trial <= 3; trial++)
        {
            Press("reset"); Press("apply");
            Check(_world.Digest() == initial, "same joint preset");
            Press("relay"); Press("spaceLaunch"); Press("spaceMap"); SelectByMarker();
            Check(_world.Digest() == success && _world.Reports.Count == 13, $"repeat jump and pick {trial}");
        }

        Press("reset"); Press("apply");
        void Light(double level) { Press("light"); _slider.Value = level; Press("apply"); }
        void Years(int n) { for (int i = 0; i < n; i++) Press("year"); }
        Years(2); Light(.95);
        for (int i = 0; i < 2; i++)
        {
            Click(_atlas.Position + _atlas.RegionPoint(i));
            Press("aid"); _slider.Value = 200; Press("apply");
        }
        Press("relay"); Press("spaceLaunch");
        Check(_world.Reports.Count == 9 && Project is { Status:"Paused", Invested:20 }, "resource stop");
        await capture("筹建暂停");
        Press("exitBoard"); Light(1); Years(2);
        Check(_world.Station(2) is { Status:"Building", Invested:60 } && _world.OrbitHistory.Any(e => e.Kind == "Resume"), "retained 20");
        Press("relay"); Press("spaceTab2");
        await capture("恢复筹建");
        Press("exitBoard"); Light(.95); Years(3);
        Check(_world.Station(2).Active, "delayed launch");
        Years(1); Check(_world.Station(2) is { Active:true, MissedYears:1 }, "first missed fee");
        Years(1); Press("system"); Press("locateStation"); SelectByMarker();
        Check(_world.Station(2).Status == "Offline" && !_world.CanTransmit(0), "offline, still visible");
        await capture("中继站离线");
        Light(1); Years(1);
        Check(_world.Reports.Count == 17 && _world.CanTransmit(0) && _world.CanTransmit(1), "same year restoration");
        Press("stationLog");
        await capture("维护恢复");
        Press("exitBoard"); Press("reset"); Press("apply");
        Years(2);
        Press("signal"); Press("apply"); Years(1); Press("signal"); Press("apply");
        Press("relay"); Press("spaceTab1");
        Check(_world.ObservationLog.Count(e => e.Kind == "Archive") == 2 && Ledger()[0].Kind == "复测任务", "schedule based on witnessed repetitions");
        await capture("复测任务");
        Press("ledger0");
        Check(_entry?.Record?.Kind == "Verify" && _links.Count(l => l.Target.Record?.Kind == "Archive") == 2, "two independent observations");
        await capture("观测依据");
        Press("link0"); Press("link0"); Check(_entry?.Oral != null, "archive back to actual witness");
        Press("exitBoard");
        VerifySecondPause();
        VerifyStationArchive();
        Press("origins"); Press("selectWinter"); Press("startOrigin");
        Check(_world.Digest() == start && Council, "return to winter");
        GD.Print($"M6_QUALITY_OK   runs=3   trust=20   ready=12   launch=13   paid=50+50   paused=9   offline=16   restore=17   hash={success}");
    }

    private void VerifyStationArchive()
    {
        // 旧文明消亡后第三颗行星接替零号名额。两颗星球的设施仍需分别可查。
        int seed = _world.Seed;
        StartOrigin(true, 20261302);
        void Set(Preview edit) => Check(_world.Confirm(edit), "prepare separate orbital histories");
        Set(_world.PreviewOrbit(1, .92));
        Set(_world.PreviewOrbit(3, 1.08));
        Set(_world.PreviewLight(.85));
        for (int i = 1; i <= 3; i++) Set(_world.PreviewSeed(i, 4));
        _world.Step(4 * World.MillionYears);
        _world.Step(32 * World.YearSeconds);
        Set(_world.PreviewOrbit(1, .45));
        _world.Step(107 * World.YearSeconds);
        Check(_world.HomePlanet(0) == 3 && _world.CanTransmit(0) && _world.Station(1).Status == "Offline",
            "slot assigned to a new planet");
        Refresh();
        Press("system"); Press("body1"); Press("locateStation"); Press("stationLog");
        Check(LaunchPlanet == 1 && Project.Status == "Offline" && Ledger()[0].Kind == "中继站离线" &&
            ShownProposal.Year == Project.ProposedYear && _keys["spaceLaunch"].Disabled, "historic station identity");
        Press("spaceCiv0");
        Check(LaunchPlanet == 3 && Project.Active, "select replacement civilization");
        Press("exitBoard");
        StartOrigin(true, seed);
        GD.Print("M6_ARCHIVE_OK   former=1   current=3   independent=true");
    }

    private void VerifySecondPause()
    {
        BeginWinter(new Opening("停工复核", 1, CivSettings.Partnership with
            { NaturalPopulation = false, BayStock = 24, RidgeStock = 24, ValleyCapacity = 0 }));
        for (int i = 0; i < 8; i++) Press("year");
        Press("light"); _slider.Value = .60; Press("apply");
        Press("relay"); Press("spaceLaunch");
        Check(Project is { Status:"Paused", Invested:40 } && _world.Reports.Count == 10, "first hunger pause");
        Press("exitBoard");
        for (int i = 0; i < 2; i++)
        {
            Click(_atlas.Position + _atlas.RegionPoint(i));
            Press("aid"); _slider.Value = 100; Press("apply");
        }
        Press("relay"); Press("spaceLaunch");
        Check(Project is { Status:"Paused", Invested:60 } && _world.Reports.Count == 12 &&
            _world.OrbitHistory.Any(e => e.Kind == "Resume" && e.Year == 11), "resume then stop at next hunger pause");
        Press("exitBoard");
        GD.Print("M6_PAUSE_OK   stopped=10   resumed=11   stoppedAgain=12   retained=60");
    }

    private void TransferRelay(string[] args, SaveSlot construction, SaveSlot online, string building, string success)
    {
        foreach (var mode in new[] { "--write-pair", "--read-pair" })
        {
            var folder = args.SkipWhile(a => a != mode).Skip(1).FirstOrDefault();
            if (folder == null) continue;
            string dir = Path.Combine(folder, "双城合作");
            var target = new SaveStore(dir);
            if (mode == "--write-pair")
            {
                Directory.CreateDirectory(dir);
                foreach (var slot in new[] { construction, online })
                    File.Copy(Store.PathFor(slot.Id), target.PathFor(slot.Id));
                GD.Print("M6_HANDOFF_WRITE   construction+online");
            }
            else
            {
                var worlds = target.List().Select(s => target.Load(s)).OrderBy(w => w.Seconds).ToArray();
                Check(worlds.Length == 2 && worlds[0].Digest() == building && worlds[1].Digest() == success &&
                    worlds[0].Station(2).Invested == 20 && worlds[1].CanTransmit(1), "fresh process reopens station");
                worlds[0].RunTo(worlds[1].Seconds);
                Check(worlds[0].Digest() == success, "fresh process completes same construction");
                GD.Print($"M6_HANDOFF_READ   construction={building}   online={success}");
            }
        }
    }
}
