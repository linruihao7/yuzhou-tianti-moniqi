namespace Cosmos.Core;

/// <summary>每条信号记录发射时两端的名称、母星、坐标和光程。回传使用新的编号和距离。</summary>
public sealed record RadioMessage(long Id, long SentSeconds, long ArrivalSeconds,
    int FromCivId, int ToCivId, int FromPlanetId, int ToPlanetId, int FromRegionId, int ToRegionId,
    string FromName, string ToName, int Pattern, double Distance, double FromX, double FromY,
    double ToX, double ToY, long? ReplyToId, string Status)
{
    public long DelaySeconds => ArrivalSeconds - SentSeconds;
    public string Source => "Interstellar";
}

/// <summary>PreviousId 指向前一步的 RadioEvent；与 MessageId 处于不同的编号空间。</summary>
public sealed record RadioEvent(long Id, long Seconds, int Year, string Kind, long MessageId,
    int CivId, int PlanetId, int RegionId, string CivName, string Text, int TrustBefore, int TrustAfter,
    int AlertBefore, int AlertAfter, long? PreviousId)
{
    public string Source => "Interstellar";
    public bool IsAnnual { get; init; }
    public DecisionOption? Respond { get; init; }
    public DecisionOption? KeepSilent { get; init; }
}

public sealed record RadioRelation(bool Contacted = false, int Trust = 0, int Alert = 0);

public sealed partial class World
{
    public const int SecondsPerUnit = 500;
    private readonly List<RadioMessage> _messages = [];
    private readonly List<RadioEvent> _radioHistory = [];
    private readonly SortedSet<(long Arrival, long Id)> _inFlight = [];
    private readonly List<long> _awaitingDecision = [];
    private long _nextTransmission = long.MaxValue;
    private readonly Dictionary<(int, int), RadioRelation> _contacts = [];
    private static readonly RadioRelation NoContact = new();

    public IReadOnlyList<RadioMessage> Messages { get; private set; } = [];
    public IReadOnlyList<RadioEvent> RadioHistory { get; private set; } = [];
    public long NextMessageSeconds => _inFlight.Count == 0 ? _nextTransmission :
        Math.Min(_nextTransmission, _inFlight.Min.Arrival);

    // 用母星对识别联系，文明席位在绝收后可由另一行星接替。
    private static (int, int) PairKey(int first, int second) => (Math.Min(first, second), Math.Max(first, second));
    public RadioRelation RadioRelations => _contacts.GetValueOrDefault(PairKey(HomePlanet(0), HomePlanet(1)), NoContact);

    public static long TravelSeconds(double distance)
    {
        double travel = distance * SecondsPerUnit;
        if (!double.IsFinite(travel) || travel < 0 || travel >= long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(distance));
        return (long)Math.Ceiling(travel);
    }

    private void PrepareFarTide()
    {
        _homePlanets[1] = 3;
        _bodies[2] = _bodies[2] with { Phase = 0 };
        _bodies[3] = _bodies[3] with { Phase = Settings.Opposite ? Math.PI : 0, Atmosphere = 12 };
        var coast = Regions(3).ToArray();
        coast[4] = coast[4] with { Water = 1, Capacity = 120, Offset = 4 };
        _regions[2] = Array.AsReadOnly(coast);
    }

    private void InitializeRadio()
    {
        Messages = _messages.AsReadOnly();
        RadioHistory = _radioHistory.AsReadOnly();
        if (!Settings.Interstellar) return;

        // 两座站均在开局前建好，初始投入和余额分列。没有虚构的开局前指令、年报和提案。
        foreach (var site in Settlements)
        {
            var name = Civilizations[site.CivId].Name;
            _stations[site.PlanetId - 1] = new RelayState(site.PlanetId, site.RegionId, site.CivId,
                Status: "Online", Invested: RelayCost, OwnerPaid: RelayCost, Reason: "开局前已在轨，每年维护费 2 材料")
                { OwnerName = name };
        }
        _nextTransmission = Settings.FirstTransmissionSeconds;
        if (_nextTransmission == Seconds) ProcessRadioClock();
    }
}
