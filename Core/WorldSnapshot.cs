namespace Cosmos.Core;

public sealed partial class World
{
    // 仅记录档案来源与重开参数。分支 ID、镜头、停表状态都不参与世界演化摘要。
    public string BranchId { get; private set; } = Guid.NewGuid().ToString("N");
    public string ParentId { get; private set; } = "";
    public string ParentRevisionId { get; private set; } = "";
    private double _openingRadius = 1;
    public double OpeningRadius
    {
        get => _openingRadius;
        set { RequireRootTimeline(); _openingRadius = value; }
    }

    internal void CopyMetadataFrom(World source) =>
        SetMetadata(source.BranchId, source.ParentId, source.ParentRevisionId, source.OpeningRadius);

    internal void SetMetadata(string branchId, string parentId, string parentRevisionId, double radius)
    {
        BranchId = branchId;
        ParentId = parentId;
        ParentRevisionId = parentRevisionId;
        OpeningRadius = radius;
    }

    /// <summary>在模拟线程同步采集。所有字典显式排序，状态校验不依赖哈希表枚举顺序。</summary>
    internal object Capture()
    {
        return new
        {
            Settings, OpeningRadius, Seconds, Paused, Luminosity, NaturalFactor, Bodies,
            Regions = Enumerable.Range(1, 3).Select(planet => new
            {
                PlanetId = planet, Areas = Regions(planet),
                Cold = Enumerable.Range(0, 12).Select(area => _cold[planet - 1, area])
            }),
            SocietyStart, SocialEpoch, SocialPeriods, HomePlanets = Civilizations.Select(c => HomePlanet(c.Id)), Biospheres, EvolutionLog, Developments, DevelopmentHistory, Ruins,
            Settlements, Civilizations, Events, Reports, AnnualDigests, Memories,
            Relations, DiplomacyHistory, Stations, Proposals, OrbitHistory, ObservationLog, SkyHistory,
            Messages, RadioHistory, RadioRelations,
            IndustryState = HasCouncil ? ChapterSnapshot() : Frontier
                ? (object)new { Works = IndustrySnapshot(), Places, Expeditions, FrontierLog, FrontierBalances }
                : IndustrySnapshot(),
            Scheduler = new
            {
                GeographyState = _geographyState, NextCommandId, NextEventId = Events.Count + 1L,
                NextHistoryId = _nextHistory, NextSettlementSecond = Geological ? -1 : SocialEpoch + Year * YearSeconds, NextEvolutionSeconds,
                PendingCommands = Array.Empty<long>(),
                NextMessageId = Messages.Count + 1L, NextMessageSeconds, NextTransmission = _nextTransmission,
                InFlight = _inFlight.Select(item => item.Id), AwaitingDecision = _awaitingDecision,
                CurrentYearActions = _surfaceActions.Select(e => e.Id),
                Received = Enumerable.Range(0, Civilizations.Count).Select(civ =>
                    Enumerable.Range(0, 12).Select(region => _received[civ, region])),
                LastSignals = _lastPattern.OrderBy(x => x.Key).Select(x =>
                    new { x.Key.Planet, x.Key.Region, Pattern = x.Value }),
                OralHistory = _rumors.OrderBy(x => x.Key).Select(x =>
                    new { x.Value.Last, x.Value.FirstYear, x.Value.LastSeen })
            },
            Digest = Digest()
        };
    }
}
