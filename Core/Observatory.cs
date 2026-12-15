namespace Cosmos.Core;

/// <summary>观测台仅存可见证据。原始观测时刻和入档时刻分列，复测引用之前的两份档案。</summary>
public sealed record ObservationRecord(long Id, long Seconds, int Year, int PlanetId, int RegionId,
    int CivId, string Kind, string Text, string CivName, int Pattern, int ObservedYear, int DueYear,
    long ObservedSeconds)
{
    public bool IsAnnual { get; init; }
    public long? SourceObservationId { get; init; }
    public long? PreviousObservationId { get; init; }
    public long? DevelopmentId { get; init; }
}

public sealed partial class World
{
    private readonly List<ObservationRecord> _observationLog = [];
    private readonly Dictionary<(int Civ, int Planet, int Region, int Pattern), ObservationRecord> _archive = [];
    private readonly Dictionary<int, List<ObservationRecord>> _verifications = [];
    public IReadOnlyList<ObservationRecord> ObservationLog { get; private set; } = [];

    private ObservationRecord ObserveSky(int civ, int planet, int region, long seconds, int year,
        string kind, string text, int pattern = -1, int observedYear = 0, int due = 0, long observed = -1,
        bool annual = true, long? source = null, long? previous = null, long? development = null)
    {
        var record = new ObservationRecord(_observationLog.Count + 1L, seconds, year, planet, region, civ,
            kind, text, Civilizations[civ].Name, pattern, observedYear == 0 ? year : observedYear,
            due, observed < 0 ? seconds : observed)
        {
            IsAnnual = annual, SourceObservationId = source,
            PreviousObservationId = previous, DevelopmentId = development
        };
        _observationLog.Add(record);
        RememberObservation(record);
        return record;
    }

    // 只接收本次实际产生的新目击。同一地点、同一年度、同一节奏的重复输入没有新记录。
    private void ArchiveSignal(WorldEvent entry)
    {
        foreach (var memory in entry.Observations)
        {
            if (!Development(memory.CivId).Observatory || HomePlanet(memory.CivId) != memory.PlanetId) continue;
            FileObservation(memory, entry.Seconds, memory.Year, false);
        }
    }

    private void FileObservation(SignalMemory memory, long seconds, int year, bool annual)
    {
        int civ = memory.CivId, planet = memory.PlanetId, region = memory.RegionId, pattern = memory.Pattern;
        var key = (civ, planet, region, pattern);
        _archive.TryGetValue(key, out var last);
        if (last != null && last.ObservedYear >= memory.Year) return;
        string place = Regions(planet)[region].Name;
        var record = ObserveSky(civ, planet, region, seconds, year, "Archive",
            $"观测台收录{place}第 {memory.Year} 年的{SignalPatterns[pattern]}光序",
            pattern, memory.Year, observed: memory.Seconds, annual: annual);
        _archive[key] = record;
        if (last == null) return;

        // 两次同类目击只能给出待验证的间隔。建台时补录的旧口述可能已经跨过好几个间隔。
        int gap = memory.Year - last.ObservedYear;
        int due = year + gap - (year - memory.Year) % gap;
        var task = ObserveSky(civ, planet, region, seconds, year, "Verify",
            $"{place}两次{SignalPatterns[pattern]}相隔 {gap} 年，请在第 {due} 年留意夜空",
            pattern, memory.Year, due, memory.Seconds, annual, record.Id, last.Id);
        RememberSkyEvidence(task);
        if (!_verifications.TryGetValue(due, out var list)) _verifications[due] = list = [];
        list.Add(task);
    }

    private void OpenObservatory(YearReport report, SettlementReport site, long development)
    {
        int civ = site.CivId, planet = site.PlanetId, region = site.RegionId;
        ObserveSky(civ, planet, region, report.EndSeconds, report.Year, "Observatory",
            $"{Regions(planet)[region].Name}建成观测台，开始保存巡天和目击档案", development: development);
        foreach (var memory in Memories)
        {
            if (memory.CivId != civ || memory.PlanetId != planet) continue;
            if (!_rumors.TryGetValue((civ, planet, memory.RegionId, memory.Pattern), out var series) ||
                memory.Year < series.FirstYear || report.EndSeconds - series.LastSeen >= OralWindow) continue;
            FileObservation(memory, report.EndSeconds, report.Year, true);
        }
    }

    private void SurveySky(YearReport report)
    {
        foreach (var civ in report.Civilizations)
        {
            var state = Development(civ.Id);
            if (!civ.Alive || !state.Observatory || (report.Year - state.ObservatoryYear) % 3 != 0) continue;
            int planet = HomePlanet(civ.Id);
            var site = report.Rows.First(r => r.CivId == civ.Id && r.Population > 0);
            ObserveSky(civ.Id, planet, state.ObservatoryRegion, report.EndSeconds, report.Year, "Survey",
                FormattableString.Invariant($"巡天测得年均受光 {site.Climate.Flux:0.000}，第 {report.Year + 3} 年复测"),
                due: report.Year + 3);
        }
        if (!_verifications.Remove(report.Year, out var due)) return;
        foreach (var task in due)
        {
            int civ = task.CivId, planet = task.PlanetId, region = task.RegionId, pattern = task.Pattern;
            if (!Civilizations[civ].Alive || HomePlanet(civ) != planet || !Development(civ).Observatory) continue;
            var latest = _archive[(civ, planet, region, pattern)];
            bool matched = latest.ObservedYear == report.Year;
            string result = matched ? "如期复现，继续观测" : "本年未复现，保留过往档案";
            ObserveSky(civ, planet, region, report.EndSeconds, report.Year, "Result",
                $"{Regions(planet)[region].Name}复测{SignalPatterns[pattern]}，{result}",
                pattern, source: task.Id, previous: matched ? latest.Id : null);
        }
    }
}
