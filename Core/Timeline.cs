namespace Cosmos.Core;

/// <summary>年报归属于刚结束的年份。Seconds 是执行该次结算的真实边界秒。</summary>
public sealed record ReplayPoint(long Seconds, long ThroughCommandId, int Year, string Kind,
    string Key, string Text, int PlanetId, int RegionId, int CivId, bool IsCommand, bool IsAnnual);

public sealed record JumpResult(bool Found, World State, ReplayPoint? Point, string Message);

/// <summary>所有搜索与重放都在新世界上运行。输入日志是唯一操作源，年报由规则重新生成。</summary>
public static class Timeline
{
    public static World Copy(World source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var copy = ReplayAt(source, source.Seconds);
        copy.Paused = source.Paused;
        return copy;
    }

    public static World ReplayAt(World source, ReplayPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        return ReplayAt(source, point.Seconds, point.ThroughCommandId);
    }

    /// <summary>仅限制目标秒的指令编号。传 0 得到此秒所有玩家干涉之前的状态，
    /// 已完成的年结算和自然变化仍在。不会向源档的未来外推。</summary>
    public static World ReplayAt(World source, long seconds, long throughCommandId = long.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.RequireRootTimeline();
        if (seconds < 0 || seconds > source.Seconds) throw new ArgumentOutOfRangeException(nameof(seconds));
        // Several editions can start in the same second. Strip newer rules
        // one at a time, including a command-free year after an older fork.
        var settings = source.Settings;
        while(settings.History is {} migration)
        {
            long tick=migration.AfterCommand>0
                ? source.Events.First(e=>e.CommandId==migration.AfterCommand).Seconds
                : migration.AfterYears>0 ? source.Reports[migration.AfterYears-1].EndSeconds : 0;
            if(seconds>tick || seconds==tick && throughCommandId>=migration.AfterCommand)break;
            settings=BeforeUpgrade(settings);
        }
        if (settings.FrontierYears > 0 && seconds < source.Reports[settings.FrontierYears - 1].EndSeconds)
            settings = settings with { Frontier = false, FrontierYears = 0 };
        if (settings.LegacyYears > 0 && seconds < source.Reports[settings.LegacyYears - 1].EndSeconds)
            settings = settings with { Ecological = false, LegacyYears = 0 };
        var world = ReplayCommands(source.Seed, settings,
            source.Events.TakeWhile(e => e.Seconds <= seconds), seconds, throughCommandId);
        world.CopyMetadataFrom(source);
        return world;
    }

    /// <summary>供存档读回核验和时间轴共用。保持输入原有顺序，拒绝越界、缺号和乱序指令。</summary>
    public static World ReplayCommands(int seed, CivSettings settings, IEnumerable<WorldEvent> commands,
        long seconds, long throughCommandId = long.MaxValue, long? expectedEpoch = null, int expectedReports = int.MaxValue) =>
        ReplayWithRules(seed, settings, commands, seconds, throughCommandId, expectedEpoch, expectedReports, false);

    private static CivSettings BeforeUpgrade(CivSettings rules)
    {
        var history=rules.History!;
        return rules with {History=history.Previous,Frontier=!history.FromEcology,
            FrontierYears=history.FromEcology?0:rules.FrontierYears};
    }

    // Year-only changes still activate in World at the annual boundary.
    // Hold back each command-bound change (and its later years) until its
    // last inherited input has actually been committed under the prior rules.
    private sealed class Upgrades
    {
        private readonly Stack<(Chapter Boundary,CivSettings Rules)> _pending=new();
        public CivSettings Initial {get;}
        public Upgrades(CivSettings settings)
        {
            for(var chapter=settings.History;chapter!=null;chapter=chapter.Previous)
            {
                if(chapter.AfterCommand==0)continue;
                _pending.Push((chapter,settings));
                settings=BeforeUpgrade(settings with {History=chapter});
            }
            Initial=settings;
        }

        public void Commit(World world,long command)
        {
            while(_pending.TryPeek(out var next) && next.Boundary.AfterCommand==command)
            {
                world.CompleteUpgrade(next.Rules,next.Boundary);
                _pending.Pop();
            }
        }
        public void SkipCommitted(long nextCommand)
        {
            while(_pending.TryPeek(out var next) && next.Boundary.AfterCommand<nextCommand)
                _pending.Pop();
        }
        public bool Pending=>_pending.Count>0;
    }

    internal static World ReplayWithRules(int seed, CivSettings settings, IEnumerable<WorldEvent> commands,
        long seconds, long throughCommandId, long? expectedEpoch, int expectedReports, bool legacy)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentOutOfRangeException.ThrowIfNegative(throughCommandId);
        if (seconds < 0 || seconds >= (long)int.MaxValue * World.YearSeconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        settings.Validate();
        var upgrades=new Upgrades(settings);
        var world = new World(seed, upgrades.Initial with { }) { LegacyReplay = legacy };
        long expected = 1, last = 0;
        foreach (var entry in commands)
        {
            if (entry == null) throw new InvalidDataException("操作日志中存在空记录。");
            if (entry.CommandId is not long id) continue;
            if (entry.Seconds < last || entry.Seconds > seconds || id != expected++)
                throw new InvalidDataException($"指令 {id} 的时刻或序号不连续。");
            last = entry.Seconds;
            if (last == seconds && id > throughCommandId) continue;
            Seek(world, entry.Seconds, expectedEpoch, expectedReports);
            Apply(world, entry);
            upgrades.Commit(world,id);
        }
        if(upgrades.Pending)
            throw new InvalidDataException("接续前的最后一条指令缺失。");
        Seek(world, seconds, expectedEpoch, expectedReports);
        world.Paused = true;
        return world;
    }

    private static void Seek(World world, long target, long? expectedEpoch, int expectedReports)
    {
        // 跨过地质期的自动暂停后，先验证首城时刻。防止坏档将几百万年误作逐年结算。
        if (world.Geological) world.Step(target - world.Seconds);
        if (expectedEpoch is long epoch && (world.SocietyStart < 0 ? epoch >= 0 && epoch <= target : epoch != world.SocietyStart))
            throw new InvalidDataException("首个聚落的诞生时刻与重演结果不符。");
        world.RunToChecked(target, expectedReports);
    }

    private static void Apply(World world, WorldEvent entry)
    {
        try
        {
            if (entry.Seconds > world.Seconds) world.RunTo(entry.Seconds);
            if(entry.Kind=="EmberControl")
            {
                if(!world.HasEmber || entry.Observations is not {Count:0} ||
                   entry.Facility is not int control || !Enum.IsDefined((EmberControl)control) ||
                   entry.Value!=Math.Truncate(entry.Value))
                    throw new InvalidDataException("恒星工程与星际航行指令或规则无效。");
                var committed=world.SetEmber((EmberControl)control,checked((int)entry.Value));
                if(committed.Observations.Count!=0 || committed!=entry with {Observations=committed.Observations})
                    throw new InvalidDataException($"星际调度指令 {entry.CommandId} 与当时的状态不符。");
                return;
            }
            if(entry.Kind=="LakeControl")
            {
                if(!world.HasLake || entry.Observations is not {Count:0} ||
                   entry.Facility is not int control || !Enum.IsDefined((LakeControl)control) ||
                   entry.Value!=Math.Truncate(entry.Value))
                    throw new InvalidDataException("行星工程调度指令或规则无效。");
                var committed=world.SetLake((LakeControl)control,checked((int)entry.Value));
                if(committed.Observations.Count!=0 || committed!=entry with {Observations=committed.Observations})
                    throw new InvalidDataException($"行星工程指令 {entry.CommandId} 与当时的工程状态不符。");
                return;
            }
            if(entry.Kind=="HavenControl")
            {
                if(!world.HasHaven || entry.Observations is not {Count:0} ||
                   entry.Facility is not int control || !Enum.IsDefined((HavenControl)control) ||
                   entry.Value!=Math.Truncate(entry.Value))
                    throw new InvalidDataException("旋转城调度指令或规则无效。");
                var committed=world.SetHaven((HavenControl)control,checked((int)entry.Value));
                if(committed.Observations.Count!=0 || committed!=entry with {Observations=committed.Observations})
                    throw new InvalidDataException($"旋转城指令 {entry.CommandId} 与当时的城市状态不符。");
                return;
            }
            if(entry.Kind=="ForgeControl")
            {
                if(!world.HasForge || entry.Observations is not {Count:0} ||
                   entry.Facility is not int control || !Enum.IsDefined((ForgeControl)control) ||
                   entry.Value!=Math.Truncate(entry.Value))
                    throw new InvalidDataException("太空工业调度指令或规则无效。");
                var committed=world.SetForge((ForgeControl)control,checked((int)entry.Value));
                if(committed.Observations.Count!=0 || committed!=entry with {Observations=committed.Observations})
                    throw new InvalidDataException($"太空工业指令 {entry.CommandId} 与当时的生产状态不符。");
                return;
            }
            if(entry.Kind=="IceControl")
            {
                if(!world.HasIce || entry.Observations is not {Count:0} ||
                   entry.Facility is not int control || !Enum.IsDefined((IceControl)control) ||
                   entry.Value!=Math.Truncate(entry.Value))
                    throw new InvalidDataException("探冰任务调度指令或规则无效。");
                var committed=world.SetIce((IceControl)control,checked((int)entry.Value));
                if(committed.Observations.Count!=0 || committed!=entry with {Observations=committed.Observations})
                    throw new InvalidDataException($"探冰任务指令 {entry.CommandId} 与当时的任务状态不符。");
                return;
            }
            if(entry.Kind is "StationSupply" or "StationModule")
            {
                if(!world.HasStation || entry.Observations is not {Count:0})
                    throw new InvalidDataException("轨道站指令或规则无效。");
                var committed=entry.Kind switch
                {
                    "StationSupply" when entry.Value==Math.Truncate(entry.Value) &&
                        Enum.IsDefined((StationSupply)checked((int)entry.Value)) =>
                        world.SetStationSupply((StationSupply)(int)entry.Value),
                    "StationModule" when entry.Value is 0 or 1 && entry.Facility is int part &&
                        Enum.IsDefined((StationPart)part) => world.SetStationModule((StationPart)part,entry.Value==1),
                    _=>throw new InvalidDataException("轨道站调度参数无效。")
                };
                // The empty list from JSON is a separate instance. Compare the
                // remaining value fields, including the previous switch state.
                if(committed.Observations.Count!=0 || committed!=entry with {Observations=committed.Observations})
                    throw new InvalidDataException($"轨道站指令 {entry.CommandId} 与当时的运行状态不符。");
                return;
            }
            var edit = entry.Kind switch
            {
                "Port" when entry.Facility is int line && entry.Amount is 0 or 1=>
                    world.PreviewPort((PortControl)line,entry.Amount==1)??throw new InvalidDataException("航站调度记录与当时情况不符。"),
                "Influence" when entry.Facility is int act=>world.PreviewInfluence(entry.TargetId,entry.RegionId,(Influence)act,entry.Amount,entry.Pattern,entry.CivId)
                    ?? throw new InvalidDataException("地表干涉的时间或条件不一致。"),
                "Rain"=>world.PreviewRain(entry.TargetId,entry.RegionId,entry.Amount)
                    ?? throw new InvalidDataException("局地降水记录与当时情况不符。"),
                "Guard" when entry.Facility is int hazard && world.Place(entry.CivId,entry.RegionId) is {} place=>
                    world.PreviewGuard(place.Id,(Danger)hazard)??throw new InvalidDataException("防护记录与当时情况不符。"),
                "Orbit" => world.PreviewOrbit(entry.TargetId, entry.Value),
                "Light" => world.PreviewLight(entry.Value),
                "Aid" => world.PreviewAid(entry.CivId, entry.RegionId, entry.Amount),
                "Road" when !world.LegacyReplay && entry.Facility is int kind && entry.Value is 0 or 1 =>
                    world.PreviewRoad(entry.CivId, entry.RegionId, kind, entry.Value == 1)
                    ?? throw new InvalidDataException($"道路指令 {entry.CommandId} 重复或目标不存在。"),
                "Seed" => world.PreviewSeed(entry.TargetId, entry.RegionId),
                "Inspire" => world.PreviewInspire(entry.CivId),
                "Signal" => world.PreviewSignal(entry.TargetId, entry.RegionId, entry.Pattern),
                _ => throw new InvalidDataException($"指令 {entry.CommandId} 的类型无法识别。")
            };
            if (edit.Id != entry.CommandId || edit.TargetId != entry.TargetId ||
                edit.CivId != entry.CivId || edit.RegionId != entry.RegionId ||
                edit.Value != entry.Value || edit.OldValue != entry.OldValue ||
                edit.ProjectId != entry.ProjectId || edit.Amount != entry.Amount || edit.Pattern != entry.Pattern ||
                edit.Facility != entry.Facility || edit.WitnessCount != entry.WitnessCount || !world.Confirm(edit))
                throw new InvalidDataException($"指令 {entry.CommandId} 与当时的世界状态不符。");
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException or InvalidOperationException)
        {
            throw new InvalidDataException($"指令 {entry.CommandId} 的参数无效。", ex);
        }
    }

    /// <summary>只列真实发生的输入、独立口述和年结算。年报中的来源副本不重复高亮。</summary>
    public static IReadOnlyList<ReplayPoint> Steps(World source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var points = new List<ReplayPoint>();
        foreach (var action in source.Events)
        {
            long through = action.CommandId ?? 0;
            points.Add(new(action.Seconds, through, source.SocietyYearAt(action.Seconds),
                action.Kind, $"W{action.Id:00}", action.Text, action.TargetId, action.RegionId,
                action.CivId, action.CommandId.HasValue, false));
            foreach (var observation in action.Observations)
                points.Add(new(action.Seconds, through, observation.Year,
                    observation.Anomaly ? "Anomaly" : "Witness", $"M{action.Id:00}.{observation.CivId + 1}",
                    observation.Text, observation.PlanetId, observation.RegionId, observation.CivId, false, false));
        }
        foreach (var report in source.Reports)
        foreach (var entry in report.Events)
            if (entry.SourceEventId == null && entry.Kind is not ("Witness" or "Anomaly"))
                points.Add(Annual(entry, report.EndSeconds));
        foreach (var life in source.EvolutionLog)
        {
            if (life.Kind == "Seed") continue;
            points.Add(new(life.Seconds, life.CommandId ?? 0, 0, life.Kind, $"L{life.Id:00}", life.Text, life.PlanetId,
                life.RegionId, life.CivId, false, false));
        }
        foreach (var d in source.DevelopmentHistory)
            if (d.Kind is "Complete" or "Ruin" or "Expand")
                points.Add(new(d.Seconds, 0, d.Year, d.Kind, $"D{d.Id:00}", d.Text, d.PlanetId, d.RegionId,
                    d.CivId, false, true));
        foreach (var e in source.DiplomacyHistory)
            points.Add(new(e.Seconds, 0, e.Year, e.Kind, $"P{e.Id:00}", e.Text, e.PlanetId, e.FromRegionId, e.FromCivId, false, e.Seconds > 0));
        var witnesses = source.Events.Where(e => e.Kind == "Signal")
            .SelectMany(e => e.Observations.Select(m => (Memory: m, e.CommandId)))
            .ToDictionary(e => (e.Memory.CivId, e.Memory.PlanetId, e.Memory.RegionId, e.Memory.Pattern, e.Memory.Year));
        foreach (var e in source.ObservationLog)
        {
            if (e.Kind == "Survey") continue;
            long command = e.IsAnnual ? 0 :
                witnesses[(e.CivId, e.PlanetId, e.RegionId, e.Pattern, e.ObservedYear)].CommandId ?? 0;
            points.Add(new(e.Seconds, command, e.Year, e.Kind, $"A{e.Id:00}", e.Text, e.PlanetId, e.RegionId, e.CivId, false, e.IsAnnual));
        }
        foreach (var e in source.OrbitHistory)
            if (e.Kind != "Maintenance")
                points.Add(new(e.Seconds, 0, e.Year, e.Kind, $"R{e.Id:00}", e.Text, e.PlanetId, e.RegionId, e.CivId, false, true));
        foreach (var e in source.RadioHistory)
            points.Add(new(e.Seconds, 0, e.Year, e.Kind, $"B{e.Id:00}", e.Text, e.PlanetId, e.RegionId,
                e.CivId, false, e.IsAnnual));
        foreach (var e in source.SkyHistory)
            points.Add(new(e.Seconds, 0, e.Year, e.Kind, $"Q{e.Id:00}", e.Text, e.PlanetId, e.RegionId,
                e.CivId, false, true));
        if(source.Ember is {} ember)
        {
            // Automatic events run before new inputs at the same second. An
            // immediate consequence of a control belongs just after that
            // command, even if a second change follows without a clock tick.
            using var controls=source.Events.Where(e=>e.Kind=="EmberControl").GetEnumerator();
            long at=-1,through=0;
            foreach(var e in ember.History)
            {
                if(e.At!=at){at=e.At;through=0;}
                if(e.Kind=="Control")
                {
                    if(!controls.MoveNext() || controls.Current.Seconds!=at || controls.Current.CommandId is not long id)
                        throw new InvalidDataException("重光指令记录与星际纪事的时刻不一致。");
                    through=id;
                    continue; // already present as an input with its W key
                }
                points.Add(new(at,through,source.SocietyYearAt(at),e.Kind,$"Z{e.Id:00}",e.Text,
                    ember.Source.Planet,ember.Source.Region,ember.Owner,false,false));
            }
        }
        // 稳定排序。年结算先于新年输入，口述紧随产生它的那条光序。
        return Array.AsReadOnly(points.OrderBy(p => p.Seconds).ThenByDescending(p => p.IsAnnual).ThenBy(p => p.ThroughCommandId).ToArray());
    }

    private static ReplayPoint Annual(HistoryEvent entry, long end) =>
        new(end, 0, entry.Year, entry.Kind, $"E{entry.Id:00}",
            entry.Text, entry.PlanetId, entry.RegionId, entry.CivId, false, true);

    /// <summary>定位当前时刻新出现的天气，或搜索此后最多 maxYears 次年结算。
    /// 未命中时返回原对象，不改变时刻、暂停状态或指令编号。</summary>
    public static JumpResult Jump(World source, string kind, int maxYears = 100, int civId = -1, int regionId = -1)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (kind is not ("Cold" or "Thaw" or "Migrate" or "Shortage" or "Open" or "Extinct"))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (maxYears is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(maxYears));
        if (civId < -1 || civId >= source.Civilizations.Count) throw new ArgumentOutOfRangeException(nameof(civId));
        if (regionId < -1 || regionId >= source.Regions(2).Count) throw new ArgumentOutOfRangeException(nameof(regionId));

        if (source.Geological) return new(false, source, null, "尚无聚落，请先推进到智慧种群定居。");
        var next = Copy(source);
        next.Paused = true;
        bool climate = kind is "Cold" or "Thaw";
        if (climate && CurrentWeather(next, kind, civId, regionId) is {} now)
            return new(true, next, now, now.Text);

        for (int i = 0; i < maxYears && !next.Geological; i++)
        {
            if(climate)
            {
                long end=next.SocialEpoch+next.Year*World.YearSeconds;
                do
                {
                    long tick=end;
                    if(next.HasPaths)
                        foreach(var effect in next.LandscapeChanges)
                            if(World.IsWeather(effect.Kind) && effect.Until>next.Seconds && effect.Until<tick)
                                tick=effect.Until;
                    var before=Conditions(next);
                    int start=next.Events.Count;
                    next.Step(tick-next.Seconds);
                    var trigger=next.Events.Count>start?next.Events[^1]:null;
                    if(Transition(next,trigger,before,kind,civId,regionId) is {} change)
                        return new(true,next,change,change.Text);
                }
                while(!next.Geological && next.Seconds<end);
                continue;
            }
            var report = next.FinishYear();
            foreach (var entry in report.Events)
            {
                if (entry.Kind != kind || !Matches(entry.CivId, entry.RegionId, civId, regionId)) continue;
                return new(true, next, Annual(entry, report.EndSeconds), entry.Text);
            }
        }
        return new(false, source, null, $"未来 {maxYears} 次年结算内没有匹配事件，保留原时刻。");
    }

    private static bool Matches(int civ, int region, int civId, int regionId) =>
        (civId < 0 || civ == civId) && (regionId < 0 || region == regionId);

    private static bool[] Conditions(World state) =>
        Enumerable.Range(1, 3).SelectMany(p => state.Regions(p).Select(r => state.Climate(p, r.Id).Cold)).ToArray();

    private static bool ChangesWeather(WorldEvent entry) =>
        entry.Kind is "Natural" or "Light" or "Orbit" or "Rain" ||
        entry.Kind=="Influence" && entry.Facility is int k && (World.IsWeather((Influence)k) || (Influence)k==Influence.Clear);

    // 不从文字“寒潮持续”反推转折。即使同秒经历多次调光，也只定位到现在仍有效的转折，
    // 且不撤回该秒已确认的其他操作。
    private static ReplayPoint? CurrentWeather(World state, string kind, int civId, int regionId)
    {
        var at = state.Events.Where(e => e.Seconds == state.Seconds).ToArray();
        bool expiry=state.HasPaths && state.LandscapeChanges.Any(e=>World.IsWeather(e.Kind) && e.Until==state.Seconds);
        if (!expiry && !at.Any(ChangesWeather)) return null;
        var probe = ReplayAt(state, Math.Max(0, state.Seconds - 1), state.Seconds == 0 ? 0 : long.MaxValue);
        var before = state.Seconds == 0 ? new bool[3 * 12] : Conditions(probe);
        if(probe.Settings!=state.Settings)probe=ReplayAt(state,state.Seconds,0);
        else probe.Step(state.Seconds-probe.Seconds);
        var upgrades=new Upgrades(state.Settings);
        upgrades.SkipCommitted(probe.NextCommandId);
        ReplayPoint? latest = Transition(probe,at.FirstOrDefault(e=>e.CommandId==null),before,kind,civId,regionId,state);
        before=Conditions(probe);
        foreach (var entry in at)
        {
            if(entry.CommandId==null)continue;
            Apply(probe,entry);
            upgrades.Commit(probe,entry.CommandId.Value);
            if (!ChangesWeather(entry)) continue;
            var candidate = Transition(probe, entry, before, kind, civId, regionId, state);
            if (candidate != null) latest = candidate;
            before = Conditions(probe);
        }
        if (latest == null) return null;
        return latest with { ThroughCommandId = at.LastOrDefault(e => e.CommandId != null)?.CommandId ?? 0 };
    }

    private static ReplayPoint? Transition(World state, WorldEvent? trigger, bool[] before, string kind,
        int civId, int regionId, World? final = null)
    {
        bool cold = kind == "Cold";
        foreach (var site in state.Settlements)
        {
            int id = site.RegionId, planet = site.PlanetId;
            if (trigger?.Kind == "Orbit" && trigger.TargetId != planet) continue;
            if (!Matches(site.CivId, id, civId, regionId) || before[(planet - 1) * 12 + id] == cold ||
                state.Climate(planet, id).Cold != cold || (final != null && final.Climate(planet, id).Cold != cold)) continue;
            var display = final ?? state;
            string action = cold ? "进入寒潮" : "寒潮解除";
            string text = $"{display.Regions(planet)[id].Name}{action}，温标 {display.Climate(planet, id).Temperature:0.00}";
            return new(state.Seconds, trigger?.CommandId ?? 0, state.Year, kind,
                trigger==null?$"天气{state.Seconds}":$"W{trigger.Id:00}",
                text, planet, id, site.CivId, trigger?.CommandId!=null, false);
        }
        return null;
    }
}
