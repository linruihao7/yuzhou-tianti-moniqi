namespace Cosmos.Core;

/// <summary>一个文明只有一个当前项目。Labor 是按当前人口可提供的年度研究点数。</summary>
public sealed record DevelopmentState(int CivId, string Stage, int ProjectId, string Project,
    int Progress, int Required, int Materials, int MaterialCost, int SurplusYears, int Labor,
    bool Storage, bool Irrigation, bool Workshop, bool CanInspire, string Missing, string Next)
{
    public bool Observatory { get; init; }
    public int ObservatoryYear { get; init; }
    public int ObservatoryRegion { get; init; } = -1;
    public bool Communication { get; init; }
    public bool OrbitalEngineering { get; init; }
    public int FedYears { get; init; }
}

/// <summary>独立的发展账本。SourceEventId 指向该年报的 E 事件，Id 使用 D 编号。</summary>
public sealed record DevelopmentEvent(long Id, long Seconds, int Year, int CivId, int PlanetId,
    int RegionId, string Kind, string Text, int ProjectId, int MaterialsBefore, int Produced,
    int Spent, int MaterialsAfter, int OldProgress, int Progress, long? SourceEventId)
{
    public string CivName { get; init; } = "";
    public int Knowledge { get; init; }
    public long? DiplomacyEventId { get; init; }
}

/// <summary>遗址保留原地名和弃置当年的 D 事件，不因后来重新定居而改写。</summary>
public sealed record Ruin(int CivId, int PlanetId, int RegionId, int Year, long Seconds,
    long EventId, string Name)
{
    public string CivName { get; init; } = "";
}

public sealed partial class World
{
    private const int StorageProject = 0;
    private const int IrrigationProject = 1;
    private const int WorkshopProject = 2;
    private const int AstronomyProject = 3;
    private const int CommunicationProject = 4;
    private const int EngineeringProject = 5;
    private const int PeoplePerPoint = 50;
    private DevelopmentState[] _developments = [Vacant(0), Vacant(1)];
    private readonly List<DevelopmentEvent> _developmentHistory = [];
    // Append-only derived index. Keep both queries distinct: founding style
    // checks the historical name, while the physical site checks its address.
    private readonly Dictionary<(int Civ,int Planet,int Region,string? Name),long> _foundations=[];
    private int _indexedDevelopment;
    internal long LastFoundation(Settlement s,string? name,long since)
    {
        while(_indexedDevelopment<_developmentHistory.Count)
        {
            var e=_developmentHistory[_indexedDevelopment++];
            if(e.Kind!="Expand")continue;
            _foundations[(e.CivId,e.PlanetId,e.RegionId,e.CivName)]=e.Seconds;
            _foundations[(e.CivId,e.PlanetId,e.RegionId,null)]=e.Seconds;
        }
        return _foundations.TryGetValue((s.CivId,s.PlanetId,s.RegionId,name),out long t) && t>=since ? t : -1;
    }
    private readonly List<Ruin> _ruins = [];

    public IReadOnlyList<DevelopmentState> Developments { get; private set; } = [];
    public IReadOnlyList<DevelopmentEvent> DevelopmentHistory { get; private set; } = [];
    public IReadOnlyList<Ruin> Ruins { get; private set; } = [];

    public DevelopmentState Development(int civId)
    {
        if (civId < 0 || civId >= _developments.Length) throw new ArgumentOutOfRangeException(nameof(civId));
        return _developments[civId];
    }

    /// <summary>仅有人居住的区域属于政区。同区共居时，两支文明都保有这片区域。</summary>
    public IReadOnlyList<int> Territory(int civId)
    {
        _ = Development(civId);
        return Array.AsReadOnly(Settlements.Where(s => s.CivId == civId && s.Population > 0)
            .Select(s => s.RegionId).Distinct().Order().ToArray());
    }

    private static DevelopmentState Vacant(int civId) =>
        new(civId, "未定居", -1, "无", 0, 0, 0, 0, 0, 0, false, false, false, false,
            "尚无聚落", "等待第一处聚落");

    private void InitializeDevelopment()
    {
        Developments = Array.AsReadOnly(_developments);
        DevelopmentHistory = _developmentHistory.AsReadOnly();
        Ruins = _ruins.AsReadOnly();
        foreach (var civ in Civilizations)
            if (civ.Alive) EstablishDevelopment(civ.Id);
    }

    private void EstablishDevelopment(int civId)
    {
        // 白湾预设从成熟农业社会开始，已有仓储和一座工坊的材料预算。
        // 原初定居从零材料开始，按偏好在两条农业路线之间选择一条。
        // 合作开局只提前建好工坊。70 材料可承担三项研究，余量仍需和本地生产一起筹建。
        var state = Vacant(civId) with
        {
            Storage = !Primordial, Workshop = Settings.Cooperation,
            Materials = Primordial ? 0 : Settings.Cooperation ? 70 : 20
        };
        // 只在开局赋予现成工业设施，消亡后接替名额的其他文明从零研究起步。
        if ((Settings.Interstellar || IsDeparture) && Seconds == 0)
            state = state with
            {
                Workshop = true, Materials = 200, Observatory = true,
                ObservatoryRegion = Settlements.Single(s => s.CivId == civId).RegionId,
                Communication = true, OrbitalEngineering = true
            };
        _proposals[civId] = EmptyProposal(civId);
        _developments[civId] = DescribeDevelopment(state, Civilizations[civId].Population, false);
    }

    private DevelopmentState DescribeDevelopment(DevelopmentState state, int population, bool hungry)
    {
        if (population == 0)
            return state with { Stage = "遗址", ProjectId = -1, Project = "无", Progress = 0,
                Required = 0, MaterialCost = 0, Labor = 0, CanInspire = false,
                Missing = "已无在住聚落", Next = "可回看遗址与最后的选择" };

        int labor = Math.Min(10, population / PeoplePerPoint);
        if(HasPaths && !state.OrbitalEngineering)
            return DescribePathProject(state,labor,hungry);
        if (state.OrbitalEngineering)
            return state with { Stage = "工业", ProjectId = -1, Project = "无", Progress = 0,
                Required = 0, MaterialCost = 0, Labor = labor, CanInspire = false,
                Missing = "轨道工程已完成", Next = "连续两年足粮后，评估中继站提案" };

        bool agricultural = state.Storage || state.Irrigation;
        double preference = MigrationPreference(state.CivId);
        int project = state.Communication ? EngineeringProject : state.Observatory ? CommunicationProject
            : state.Workshop ? AstronomyProject : agricultural ? WorkshopProject
            : preference >= .5 ? IrrigationProject : StorageProject;
        string projectName = project switch
        {
            StorageProject => "仓储",
            IrrigationProject => "灌溉",
            WorkshopProject => "工坊",
            AstronomyProject => "天文",
            CommunicationProject => "通信",
            _ => "轨道工程"
        };
        string next = project switch
        {
            StorageProject => "粮食入库不再损耗，解锁工坊",
            IrrigationProject => "收成提高至基准的 120%，解锁工坊",
            WorkshopProject => "建成后每处盈余聚落年产 20 材料",
            AstronomyProject => "建造观测台，归档目击并开始巡天",
            CommunicationProject => "取得通信知识，解锁轨道工程",
            _ => "连续两年足粮后即可评估中继站提案"
        };
        int points = project == WorkshopProject ? 40 : 20;
        int materials = agricultural ? 20 : 10;
        var missing = new List<string>(4);
        if (!agricultural && state.Progress == 0 && state.SurplusYears < 3)
            missing.Add($"连续盈余 {state.SurplusYears}/3 年");
        if (state.Materials < materials) missing.Add($"还缺 {materials - state.Materials} 材料");
        if (labor == 0) missing.Add($"劳力不足 {PeoplePerPoint} 人");
        if (hungry) missing.Add("缺粮，暂停研究");
        bool inspire = missing.Count == 0 && state.Progress < points;
        if (state.Progress == points) missing.Add("进度已满，待年末验收");
        return state with
        {
            Stage = state.Workshop ? "工业" : agricultural ? "农业" : "聚落", ProjectId = project, Project = projectName,
            Required = points, MaterialCost = materials, Labor = labor, CanInspire = inspire,
            Missing = string.Join("，", missing), Next = next
        };
    }

    /// <summary>进度可由启迪补满。每年只能在生存结算后验收一项，不能用启迪直接解锁下项。</summary>
    public Preview PreviewInspire(int civId)
    {
        var project = Development(civId);
        if (!project.CanInspire) throw new InvalidOperationException(project.Missing);
        var site = Settlements.Where(s => s.CivId == civId && s.Population > 0)
            .OrderByDescending(s => s.Population).ThenBy(s => s.RegionId).First();
        int bonus = Math.Min(project.Required / 4, project.Required - project.Progress);
        return new Preview(_nextCommand, Seconds, site.PlanetId, project.Progress,
            project.Progress + bonus, project.Required / 4)
        {
            Kind = "Inspire", Owner = _identity, CivId = civId, RegionId = site.RegionId,
            ProjectId = project.ProjectId, Amount = bonus
        };
    }

    private void CommitInspire(Preview p)
    {
        var state = Development(p.CivId);
        _developments[p.CivId] = DescribeDevelopment(state with { Progress = (int)p.Value },
            Civilizations[p.CivId].Population-(_trails[p.CivId]?.Crew.People??0), false);
        string text = $"{Civilizations[p.CivId].Name} · 启迪{state.Project} +{p.Amount} 点，"
            + $"{p.OldValue} → {p.Value}/{state.Required}，待年末核对材料和劳力";
        var entry = new WorldEvent(_events.Count + 1L, Seconds, p.TargetId, p.Kind, text)
        {
            CommandId = _nextCommand++, CivId = p.CivId, CivName = Civilizations[p.CivId].Name, RegionId = p.RegionId,
            ProjectId = p.ProjectId, Amount = p.Amount, OldValue = p.OldValue, Value = p.Value
        };
        _events.Add(entry);
        RememberInput(entry);
    }

    // 先分摊同区基础产量，再只对本文明的份额施加改良。仓储保留原预设的足额入库。
    private int ModifiedHarvest(int civId, int harvest)
    {
        var state = Development(civId);
        int ratio = state.Irrigation ? 12 : state.Storage ? 10 : 9;
        return (harvest * ratio + 5) / 10;
    }

    // 白湾实验仍按 5% 舍入。原初与跨行星自然人口模式另有持续绝收后的末户弃置规则。
    // 不能拿 HungryYears 替代逐年核对，有收成的缺粮年、靠救济吃饱的年份都会中断计数。
    private bool ShouldAbandon(Settlement start, int shortage, int harvest)
    {
        const int duration = 10;
        if ((!Frontier && !Primordial && !Settings.Interstellar) || !Settings.NaturalPopulation || start.Population > 9 || shortage <= 0 ||
            harvest != 0 || start.HungryYears < duration - 1 || _reports.Count < duration - 1)
            return false;
        for (int i = 1; i < duration; i++)
        {
            var previous = _reports[^i];
            if (previous.Year != Year - i || !previous.Rows.Any(r => r.CivId == start.CivId &&
                r.PlanetId == start.PlanetId && r.RegionId == start.RegionId && r.Population > 0 &&
                r.FinalPopulation > 0 && r.Harvest == 0 && r.Shortage > 0)) return false;
        }
        return true;
    }
}
