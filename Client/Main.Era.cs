using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private static readonly Opening PrimordialOpening = new("原初星海", 1, new(Primordial: true));
    private static readonly long[] GeoRates = [World.MillionYears / 100, World.MillionYears / 2, World.MillionYears];
    private static readonly string[] Stages = ["无生命", "微生物", "复杂生态", "智慧种群", "已定居"];
    private bool _lifeView;
    private bool LifeView => _lifeView && _surface && IsPlanet && !Council;
    private int _seedDraft, _researchCiv;
    private bool _originDraft, _jointDraft, _tideDraft, _cautiousDraft;
    private bool MultiWorld => _world.Primordial || _world.Settings.Interstellar;
    private static readonly Opening Partnership = new("双城合作", 1, CivSettings.Partnership);
    private int ActiveCivs => _world.Civilizations.Count(c => c.Alive);
    private string EpochLabel => _world.Geological ? $"{_world.Seconds / (double)World.MillionYears * 100:0.##} 万年" :
        $"第 {_world.Year:N0} 年    {_world.Day:000} 日";
    private static string SpanText(long seconds) => seconds < 10_000 * World.YearSeconds
        ? $"{seconds / (double)World.YearSeconds:0.##} 年" : $"{seconds / (double)World.MillionYears * 100:0.##} 万年";

    private void AddEraButtons(Action<string, Action, string> add)
    {
        add("origins", () =>
        {
            _seedDraft = _world.Seed;
            _originDraft = _jointDraft = _cautiousDraft = false;
            _tideDraft = true;
            OpenBoard(Board.Origins);
        }, "切换远汐来信、双城合作、原初星海或白湾寒潮，确认后才会重新开局");
        add("selectTide", () => { _jointDraft = _originDraft = false; _tideDraft = true; Refresh(); }, "两座中继站跨越星际，观察一封来信");
        add("openCouncil", () => { _cautiousDraft = false; Refresh(); }, "远汐议会倾向于求证");
        add("guardCouncil", () => { _cautiousDraft = true; Refresh(); }, "远汐议会优先规避风险");
        add("selectJoint", () => { _tideDraft = _originDraft = false; _jointDraft = true; Refresh(); }, "观察双文明互助、科研和合建中继站");
        add("selectOrigin", () => { _tideDraft = _jointDraft = false; _originDraft = true; Refresh(); }, "从无生命星球开始");
        add("selectWinter", () => { _tideDraft = _jointDraft = _originDraft = false; Refresh(); }, "回到两个成熟农业文明");
        add("seedPrev", () => { if (_seedDraft > int.MinValue) _seedDraft--; Refresh(); }, "上一个种子");
        add("seedNext", () => { if (_seedDraft < int.MaxValue) _seedDraft++; Refresh(); }, "下一个种子");
        add("seedDefault", () => { _seedDraft = 20261212; Refresh(); }, "恢复默认种子");
        add("startOrigin", () =>
        {
            if (_tideDraft) StartTide(_seedDraft, CivSettings.FarTide with { Cautious = _cautiousDraft });
            else if (!_jointDraft) StartOrigin(_originDraft, _seedDraft);
            else
            {
                _world = new World(_seedDraft, CivSettings.Partnership);
                BeginWinter(Partnership);
                Note("打开「互助与航天」查看两城的约定");
            }
        }, "确认放弃本局未保存的进度，建立新世界");
        add("life", () => OpenLife(false), "查看宜居窗口、生命覆盖、聚落边界与科研进度");
        add("seed", () => PreviewLife(false), "选中没有生命的宜居区域，建立微生物群落");
        add("inspire", () => PreviewLife(true), "为该文明正在研究的项目补入所需点数的 25%");
        add("jumpLife", OpenJump, "选择下一窗口、生命阶段或首个聚落");
        add("study", OpenResearch, "查看研究进度、材料账本和政区");
        add("window", () => Leap(0), "推进至下一次自然判定或环境变化");
        add("toStage", () => Leap(1), "遇到首个阶段变化就停下，最多 3,000 万年");
        add("toCity", () => Leap(2), "寻找第一处聚落，最多推进 3,000 万年，未定居也保留演化结果");
        add("toHabitat", FindHabitat, "在无生命的行星上定位可播种的区域");
        add("toTown", () => OpenLife(true), "定位当前有人的聚落");
        add("industry", OpenResearch, "查看单项研究进度、材料收支与政区");
        for (int i = 0; i < 2; i++)
        {
            int n = i;
            add($"research{i}", () => { _researchCiv = n; Refresh(); }, "切换文明");
        }
        add("researchYear", () => StudyYears(1), "结算一年，缺粮时会暂停研究");
        add("untilTech", () => StudyYears(_world.HasPaths?160:30), "遇到下一次技术完成或消亡自动停下");
        add("researchInspire", () =>
        {
            _board = Board.None;
            _focus = _researchCiv;
            OpenLife(true);
            PreviewLife(true);
        }, "定位聚落，预览启迪");
        add("researchHistory", () =>
        {
            var row = _world.DevelopmentHistory.LastOrDefault(d => d.CivId == _researchCiv && d.PlanetId == _world.HomePlanet(_researchCiv));
            _board = Board.None;
            OpenChronicle(row == null ? null : $"D{row.Id:00}");
        }, "查看项目及材料的历史记录");
        add("resourceHistory", () =>
        {
            var row = _world.DevelopmentHistory.LastOrDefault(d => d.CivId == _researchCiv &&
                d.PlanetId == _world.HomePlanet(_researchCiv) && d.Kind == "Material");
            _board = Board.None;
            OpenChronicle(row == null ? null : $"D{row.Id:00}");
        }, "追溯最近一笔材料收入与来源");
        add("ruin", () =>
        {
            var site = _world.Ruins.LastOrDefault(r => r.RegionId == Area && r.PlanetId == Planet);
            if (site != null) OpenChronicle($"D{site.EventId:00}");
        }, "查看遗址的最后一次决定和当年收支");
    }

    private void OpenResearch()
    {
        _researchCiv = Residents.FirstOrDefault()?.CivId ?? _focus;
        if (_world.Development(_researchCiv).Stage == "未定居")
            _researchCiv = _world.Developments.FirstOrDefault(d => d.Stage != "未定居")?.CivId ?? 0;
        OpenBoard(Board.Industry);
    }

    private void StartOrigin(bool primordial, int seed)
    {
        if (!primordial)
        {
            _world = new World(seed);
            BeginWinter(Winters[0]);
            return;
        }
        _world = new World(seed, UseChapters?PrimordialOpening.Rules.Extend():PrimordialOpening.Rules with { Ecological = UseEcology, Frontier = UseFrontier });
        _opening = PrimordialOpening;
        ReleaseViews();
        ClearPending();
        ClearChronicle();
        _activeSlot = _rewindSlot = null;
        _previousWinter = null;
        _board = Board.None;
        _notice = _jumpNotice = "";
        _fraction = _remaining = 0;
        _resume = _restart = _resources = _people = false;
        _lifeView = _surface = true;
        _preview = null;
        _focus = 0;
        _speed = 2;
        LiveYear();
        Array.Clear(_region);
        FocusBiosphere();
        _atlas.ResetView();
        Refresh();
    }

    private void FocusBiosphere()
    {
        if (_world.Settlements.FirstOrDefault() is {} site)
        {
            _focus = site.CivId;
            _body = site.PlanetId;
            _region[Planet] = site.RegionId;
            return;
        }
        var remnant = _world.Ruins.LastOrDefault();
        _body = remnant?.PlanetId ?? _world.Biospheres.FirstOrDefault(s => s.Stage != LifeStage.Barren)?.PlanetId ?? 2;
        _region[Planet] = remnant?.RegionId ?? Math.Max(0, _world.Life(Planet).RegionId);
    }

    private void OpenLife(bool town)
    {
        if (Locked) return;
        LiveYear();
        _people = _resources = false;
        _lifeView = _surface = true;
        if (!IsPlanet) _body = 2;
        if (town)
        {
            var site = _world.Settlements.OrderByDescending(s => s.CivId == _focus)
                .ThenByDescending(s => s.Population).ThenBy(s => s.RegionId).FirstOrDefault();
            if (site != null)
            {
                _body = site.PlanetId;
                _region[Planet] = site.RegionId;
                _focus = site.CivId;
            }
            else FocusBiosphere();
        }
        Refresh();
    }

    private (int Body, int Region)? AvailableHabitat()
    {
        foreach (int planet in new[] { Planet, 2, 3, 1 }.Distinct())
            if (_world.Life(planet).Stage == LifeStage.Barren)
                foreach (var r in _world.Regions(planet))
                    if (_world.Climate(planet, r.Id).Habitable) return (planet, r.Id);
        return null;
    }

    private void FindHabitat()
    {
        if (AvailableHabitat() is not {} destination) return;
        _body = destination.Body;
        _region[Planet] = destination.Region;
        OpenLife(false);
    }

    private void DiscoverCity()
    {
        _world.Paused = true;
        _speed = 0;
        _fraction = 0;
        _people = _resources = false;
        _surface = _lifeView = true;
        LiveYear();
        FocusBiosphere();
        Note(_world.Reports.Count == 0 ? "首个聚落诞生 · 已自动暂停" : "新文明定居 · 已自动暂停");
    }

    private void LastCityLost()
    {
        _world.Paused = true;
        _resume = false;
        _speed = 2;
        _fraction = 0;
        _surface = _lifeView = true;
        _people = _resources = false;
        LiveYear();
        FocusBiosphere();
        Note("仅存遗址 · 已恢复地质快进");
    }

    private void OpenJump()
    {
        if (!_world.Geological) { EnterArchive(Shelf.Jump); return; }
        if (_board == Board.Archive)
        {
            ClearPending();
            ReleaseViews();
            _board = Board.JumpLife;
            Refresh();
        }
        else OpenBoard(Board.JumpLife);
    }

    // The world stops itself on first settlement, even if the requested target is later.
    private void Leap(int kind)
    {
        if (!_world.Geological) return;
        _board = Board.None;
        _world.Paused = true;
        _fraction = 0;
        long limit = Math.Min(_world.Seconds + 30 * World.MillionYears, (long)int.MaxValue * World.YearSeconds - 1);
        int count = _world.EvolutionLog.Count;
        do
        {
            long target = Math.Min(limit, _world.NextEvolutionSeconds);
            if (target <= _world.Seconds) break;
            _world.Step(target - _world.Seconds);
            if (kind == 0 || kind == 1 && _world.EvolutionLog.Skip(count).Any(e => e.Before != e.After)) break;
        } while (_world.Geological && _world.Seconds < limit);
        if (!_world.Geological) DiscoverCity();
        else
        {
            var e = _world.EvolutionLog.Skip(count).LastOrDefault();
            if (e != null)
            {
                _body = e.PlanetId;
                if (e.RegionId >= 0) _region[Planet] = e.RegionId;
            }
            OpenLife(false);
            Note(_world.Seconds == limit ? "已到搜索上限，保留本次演化" : "已定位演化窗口");
        }
        Refresh();
    }

    private void StudyYears(int limit)
    {
        _resume = false;
        _world.Paused = true;
        _fraction = 0;
        LiveYear();
        var before = _world.Development(_researchCiv);
        for (int j = 0; j < limit && _world.Civilizations[_researchCiv].Alive; j++)
        {
            _world.FinishYear();
            if (_world.Geological) { LastCityLost(); break; }
            var after = _world.Development(_researchCiv);
            if (before.Stage != after.Stage || before.ProjectId != after.ProjectId) break;
        }
        Refresh();
    }

    private void PreviewLife(bool inspiration)
    {
        if (Locked) return;
        if(inspiration && _world.HasPaths){ReturnToVista();PathAction("tab5");return;}
        var proposal = inspiration ? _world.PreviewInspire(Residents[0].CivId) : _world.PreviewSeed(Planet, Area);
        _notice = "";
        FreezeForEdit();
        _preview = proposal;
        Refresh();
    }

    private void BioTools(bool inhabited)
    {
        string issue = !_surface || !IsPlanet ? "打开行星地表选择目标" :
            _world.Life(Planet).Stage != LifeStage.Barren ? "这颗行星已有生命" :
            !_world.Climate(Planet, Area).Habitable ? "需温标 5 至 30、水分至少 0.4" : "";
        var project = inhabited ? _world.Development(Residents[0].CivId) : null;
        KeyAt("seed", "播种", 316, End + 17, 71, 44, 4, !Locked && issue == "");
        KeyAt("inspire", _world.HasPaths?"线索":"启迪", 392, End + 17, 71, 44, 4, !Locked && (_world.HasPaths?inhabited:project?.CanInspire == true));
        _keys["seed"].TooltipText = issue != "" ? issue + "。可在演化与科研中定位。" :
            ActiveCivs == 2 ? "可以建立微生物。文明名额已满，智慧种群将等待。" : "立刻建立微生物群落，仍需持续宜居";
        _keys["inspire"].TooltipText = _world.HasPaths?"给师徒留下知识线索，由居民选择方向":project?.CanInspire == true ? $"启迪{project.Project}，增加所需点数的 25%" :
            project?.Missing ?? "需要已定居文明，先定位聚落";
    }

    private void LayoutEra()
    {
        if (Locked) return;
        if (_world.Geological)
        {
            KeyAt("toStage", "下一阶段", Size.X - 407, End + 19, 105, 40, 3);
            KeyAt("toCity", _world.SocietyStart < 0 ? "至首个聚落" : "至再次定居", Size.X - 291, End + 19, 117, 40, 2);
        }
        else
        {
            KeyAt("report", "文明报告", Size.X - 407, End + 19, 105, 40, 3);
            KeyAt("industry", "科技与材料", Size.X - 291, End + 19, 117, 40, 2);
        }
        if (LifeView)
        {
            if (_world.Ruins.Any(r => r.PlanetId == Planet && r.RegionId == Area))
                KeyAt("ruin", "追溯遗址的最后决定    →", Inspector + 22, End - 63, 274, 40, 1);
            else if (_world.Geological)
                KeyAt("jumpLife", "选择快进目标    →", Inspector + 22, End - 63, 274, 40, 1);
            else KeyAt("study", "查看文明发展    →", Inspector + 22, End - 63, 274, 40, 1);
            if (AvailableHabitat() != null) KeyAt("toHabitat", "定位可播种区", Inspector - 148, Top + 7, 132, 34, 3);
            else if (_world.Settlements.Count > 0) KeyAt("toTown", "定位聚落", Inspector - 132, Top + 7, 116, 34, 3);
        }
        if (MultiWorld && !LifeView && _world.Settlements.Count > 0)
            KeyAt("toTown", "定位聚落    →", 18, End - 59, Left - 36, 36, 3);
    }
}
