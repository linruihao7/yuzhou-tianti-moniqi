using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task VerifyEra(string[] args, Func<string,Task> capture)
    {
        Check(_testing && _archivePath.Contains("test-runs"), "isolated primordial directory");
        _archivePath = Path.Combine(_archivePath, "原初星海");
        _store = null;
        _leftSlot = _rightSlot = _picked = null;
        _group = 0;
        string winter = _world.Digest();
        Press("origins"); Press("seedNext"); Press("seedPrev"); Press("exitBoard");
        Check(_world.Digest() == winter, "cancel new opening");
        Press("origins"); Press("selectOrigin");
        await capture("选择开局");
        Press("startOrigin");
        Check(_world.Geological && _world.Paused && LifeView && ActiveCivs == 0 &&
            _world.Settlements.Count == 0 && _world.Seconds == 0 && !_keys["seed"].Disabled, "uninhabited opening");
        string barren = _world.Digest();
        await capture("原初星海");
        Press("body1");
        Check(_keys["seed"].Disabled, "desert blocked");
        Press("toHabitat");
        Check(Planet == 2 && _world.Climate(Planet, Area).Habitable, "habitat locator");
        Press("seed"); Press("cancel");
        Check(_world.Digest() == barren && Store.List().Count == 0, "no snapshot on cancel");
        Press("seed");
        await capture("播种预览");
        Press("apply");
        Check(_world.Life(2).Stage == LifeStage.Microbes && _world.Events[^1].Kind == "Seed" &&
            Store.Load(Store.List().Single()).Digest() == barren && _keys["seed"].Disabled, "seed snapshot");
        await capture("微生物");
        Press("records"); Press("category2"); Press("rewind"); Press("confirmArchive");
        Check(_world.Geological && LifeView && _world.Digest() == barren && _activeSlot?.Kind == "Branch", "seed rewind");
        Press("seed"); Press("apply");
        Press("orbit"); _slider.Value = 1.47; Press("apply");
        Check(_world.Life(2).Dormant, "microbes dormant");
        await capture("休眠");
        Press("window");
        Check(_world.Life(2).Stage == LifeStage.Barren && _world.EvolutionLog.Any(l => l.Kind == "Extinct"), "microbes perish");
        Press("reset"); Press("apply");
        Check(_world.Digest() == barren, "reopen same primordial seed");
        Press("speed2"); Tick(.25); Press("play");
        Check(_world.Seconds == World.MillionYears / 4, "geological speed");
        Press("jump");
        Check(_board == Board.JumpLife, "geological event fast-forward");
        await capture("地质快进");
        Press("toStage");
        Check(_world.Life(2).Stage == LifeStage.Microbes && _world.EvolutionLog.Any(l => l.Kind == "Origin"), "natural origin");
        Press("toStage");
        Check(_world.Life(2).Stage == LifeStage.Complex, "natural complexity");
        await capture("复杂生态");
        Press("vault"); _saveName.Text = "岬海 · 复杂生态"; Press("newSave");
        var geo = _activeSlot!;
        var habitat = _world.Digest();
        Press("exitBoard"); Press("toCity");
        Check(!_world.Geological && _world.Paused && _world.SocietyStart == _world.Seconds &&
            _world.Seconds <= 30 * World.MillionYears && _world.Reports.Count == 0 && _speed == 0 &&
            Residents is [{Population:300, Stock:24}] && _keys["inspire"].Disabled, "first city pauses and focuses");
        long first = _world.SocietyStart / World.YearSeconds;
        await capture("首个聚落");
        Press("industry");
        Press("researchYear"); Press("researchYear"); Press("researchYear");
        Check(_world.Development(0) is { SurplusYears:3, Materials:15, CanInspire:true }, "research unlocked");
        await capture("研究队列");
        var before = _world.Digest();
        Press("researchInspire"); Press("cancel");
        Check(before == _world.Digest(), "cancel insight");
        Press("inspire");
        Check(_preview is { IsInspire: true, Amount:5 }, "research preview");
        await capture("启迪预览");
        Press("apply");
        Check(_world.Events[^1].Kind == "Inspire" && Store.Load(Store.List().First(s => s.Kind == "Auto")).Digest() == before,
            "inspiration snapshot");
        Press("industry"); Press("untilTech");
        Check(_world.Development(0).Stage == "农业", "agricultural breakthrough");
        int agriculture = _world.Reports.Count;
        await capture("农业");
        Press("untilTech");
        Check(_world.Development(0).Workshop && _world.Reports.Count > agriculture, "industrial breakthrough");
        int workshop = _world.Reports.Count;
        int old = _world.Development(0).Materials;
        Press("researchYear");
        Check(_world.Development(0).Materials == old + 20, "workshop produces twenty next year");
        await capture("工业");
        Press("resourceHistory");
        Check(_entry?.Kind == "Material" && _links.Any(l => l.Target.Annual != null), "material to annual evidence");
        await capture("发展记录");
        Press("exitBoard");
        await capture("工业政区");
        Press("vault"); _saveName.Text = "岬海 · 工业"; Press("newSave");
        var industry = _activeSlot!;
        var industrial = _world.Digest();
        TransferEra(args, geo, industry, habitat, industrial);
        Press("setRight"); SelectSaved(geo); Press("setLeft"); Press("compare"); Press("align");
        Check(_comparison is { Aligned: true } && _comparison.Left.Development(0).Workshop &&
            _comparison.Left.Reports.Count == 13 && _comparison.Right.Digest() == industrial &&
            Store.Load(geo).Digest() == habitat, "align ecology copy with industrial history");
        await capture("演化对照");
        Press("shelf0"); SelectSaved(industry); Press("playSlot");
        Check(_steps.Any(p => p.Kind == "Settle") && _steps.Count(p => p.Kind == "Complete") == 2, "evolution and tech replay");
        Press("nextInput");
        Check(_steps[_cursor].Kind == "Inspire" && _playFrame!.Development(0).Progress == 11, "inspiration replay at epoch offset");
        Press("playLast");
        Check(_playFrame!.Digest() == industrial, "industrial replay");
        Press("shelf0"); SelectSaved(geo); Press("load"); Press("confirmArchive");
        Check(_world.Geological && _world.Digest() == habitat && LifeView, "reload geological state");
        Press("toCity"); Check(_world.SocietyStart == first * World.YearSeconds, "repeat first city");
        Press("orbit"); _slider.Value = 1.47; Press("apply");
        Press("light"); _slider.Value = .6; Press("apply");
        Press("speed2");
        for (int i = 0; i < 100 && _world.Ruins.Count == 0; i++) Tick(.1);
        Check(_world.Geological && _world.Paused && _world.Ruins.Count == 1 && ActiveCivs == 0 && _keys["aid"].Disabled, "last settlement abandoned");
        int last = _world.Ruins[0].Year;
        await capture("末城遗址");
        Press("ruin");
        Check(_entry?.Kind == "Ruin" && _links[0].Target.Annual != null, "ruin evidence");
        Press("link0"); Check(_entry?.Annual != null, "last decision preserved");
        await capture("末城决定");
        Press("exitBoard"); Press("window");
        Check(_world.Geological && _world.Reports.Count == last && _world.Ruins[0].Year == last &&
            Timeline.Copy(_world).Digest() == _world.Digest(), "empty years after loss are geological");
        Press("orbit"); _slider.Value = .70; Press("apply");
        Press("light"); _slider.Value = 1; Press("apply");
        Press("body3"); Press("orbit"); _slider.Value = 1.08; Press("apply");
        Click(_atlas.Position + _atlas.RegionPoint(4));
        Press("seed"); Press("apply"); Press("toCity");
        Check(_world.Paused && !_world.Geological && _world.Year == last + 1 && Planet == 3 &&
            _world.SocialPeriods.Count == 2 && _world.Ruins.Count == 1, "another world settles, calendar resumes");
        Press("year"); Press("report");
        Check(_reportIndex == last + 1, "first report after geological gap");
        await capture("再度定居");
        Press("exitBoard"); Press("body2");
        Click(_atlas.Position + _atlas.RegionPoint(_world.Ruins.Single().RegionId));
        Press("ruin"); Check(_entry is { Kind:"Ruin", Body:2 } && _entry.Year == last && !_entry.Ancient,
            "old society name and year after new colony");
        Press("exitBoard"); Press("vault"); SelectSaved(industry); Press("load"); Press("confirmArchive");
        Check(_world.Digest() == industrial && LifeView && _world.Development(0).Workshop, "restore industry after loss");
        Press("origins"); Press("selectWinter"); Press("startOrigin");
        Check(Council && _world.Digest() == winter, "restore white bay");
        Press("orbit"); Press("trial"); Press("apply"); Press("resolve"); Press("life");
        Check(_world.Territory(0).SequenceEqual(new[] {0, 4}), "migration enlarges territory");
        await capture("边界扩张");
        Press("reset"); Press("apply");
        Check(Council && _world.Digest() == winter, "clean restart after M5");
        GD.Print($"M5_ERA_OK   first={first}   agriculture={agriculture}   workshop={workshop}   output=20   ruin={last}   seed=rewound   hash={industrial}");
    }

    private void TransferEra(string[] args, SaveSlot geo, SaveSlot industry, string habitat, string industrial)
    {
        foreach (var mode in new[] { "--write-pair", "--read-pair" })
        {
            var folder = args.SkipWhile(a => a != mode).Skip(1).FirstOrDefault();
            if (folder == null) continue;
            string directory = Path.Combine(folder, "原初星海");
            var target = new SaveStore(directory);
            if (mode == "--write-pair")
            {
                Directory.CreateDirectory(directory);
                foreach (var slot in new[] { geo, industry })
                    File.Copy(Store.PathFor(slot.Id), target.PathFor(slot.Id));
                GD.Print("M5_HANDOFF_WRITE   ecology+industry");
            }
            else
            {
                var files = target.List();
                var early = target.Load(files.Single(s => s.SocietyStart < 0));
                var late = target.Load(files.Single(s => s.SocietyStart >= 0));
                Check(early.Digest() == habitat && late.Digest() == industrial &&
                    early.Life(2).Stage == LifeStage.Complex && late.Development(0).Workshop,
                    "ecology and industry loaded in a fresh process");
                GD.Print($"M5_HANDOFF_READ   ecology={habitat}   industry={industrial}");
            }
        }
    }
}
