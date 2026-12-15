namespace Cosmos.Core;

/// <summary>白湾实验参数。援粮仅在第一年进入对应起始聚落，迁徙倾向越高越愿意离开。</summary>
public sealed partial record CivSettings(bool NaturalPopulation = true, int BayStock = 24, int RidgeStock = 150,
    double BayPreference = .85, double RidgePreference = .15, int ValleyCapacity = 240,
    int BayAid = 0, int RidgeAid = 0, bool Primordial = false, bool Cooperation = false,
    bool Interstellar = false, bool Cautious = false, bool Opposite = false, long FirstTransmissionSeconds = 0)
{
    public static CivSettings Partnership => new(BayStock: 0, RidgeStock: 240, Cooperation: true);
    public static CivSettings FarTide => new(BayStock: 120, RidgeStock: 120, Interstellar: true);

    // Omitting inactive values preserves the exact format-4 byte stream.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Ecological { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int LegacyYears { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Frontier { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int FrontierYears { get; init; }

    internal void Validate()
    {
        ValidateHistory();
        if (Frontier ? !Ecological || FrontierYears < LegacyYears : FrontierYears != 0)
            throw new ArgumentOutOfRangeException(nameof(FrontierYears));
        if (LegacyYears < 0 || (!Ecological && LegacyYears != 0))
            throw new ArgumentOutOfRangeException(nameof(LegacyYears));
        if (Primordial && Cooperation)
            throw new ArgumentException("原初星海和同星球合作预设不能同时启用。", nameof(Cooperation));
        if (Interstellar && (Primordial || Cooperation))
            throw new ArgumentException("远汐来信与其他开局互斥。", nameof(Interstellar));
        if (!Interstellar && (Cautious || Opposite || FirstTransmissionSeconds != 0))
            throw new ArgumentException("跨行星开局参数只用于远汐来信。", nameof(Interstellar));
        if (FirstTransmissionSeconds < 0 || FirstTransmissionSeconds >= (long)int.MaxValue * World.YearSeconds)
            throw new ArgumentOutOfRangeException(nameof(FirstTransmissionSeconds));
        if (BayStock is < 0 or > 1_000_000) throw new ArgumentOutOfRangeException(nameof(BayStock));
        if (RidgeStock is < 0 or > 1_000_000) throw new ArgumentOutOfRangeException(nameof(RidgeStock));
        if (!(BayPreference is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(BayPreference));
        if (!(RidgePreference is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(RidgePreference));
        if (ValleyCapacity is < 0 or > 10_000) throw new ArgumentOutOfRangeException(nameof(ValleyCapacity));
        if (BayAid is < 0 or > 200) throw new ArgumentOutOfRangeException(nameof(BayAid));
        if (RidgeAid is < 0 or > 200) throw new ArgumentOutOfRangeException(nameof(RidgeAid));
    }
}

public sealed record Settlement(int CivId, int RegionId, int Population, int Stock, int HungryYears)
{
    public int PlanetId { get; init; } = 2;
    public string LastAction { get; init; } = "";
}

/// <summary>迁出人次和缺粮年数从开局累计，同一文明同年多地缺粮只计一年。</summary>
public sealed record CivStatus(int Id, string Name, int Population, int Stock, int Migrated,
    int ShortageYears, int SettlementCount, bool Alive);

public sealed record DecisionOption(string Kind, string Name, double Score, bool Available,
    string Reason, double Survival, double Preference, double Experience, double Cost);

/// <summary>Population、Initial 为期初人口和粮食。新落点首行期初为零，次年才可参与生产。</summary>
public sealed record SettlementReport(int CivId, int RegionId, int Population, int Initial,
    int Harvest, int Aid, int Demand, int Used, int Remaining, int Shortage, int Births, int Deaths,
    int Incoming, int Outgoing, int FinalPopulation, int TargetId, Climate Climate,
    DecisionOption Choice, DecisionOption Alternative, long EventId)
{
    public int PlanetId { get; init; } = 2;
    public int FoodReceived { get; init; }
    public int FoodSent { get; init; }
    public int SafetyReserve { get; init; }
}

/// <summary>Causes 为直接条件，Influences 为共同输入，均在同一年报中先于本事件。
/// SourceEventId 为上游天象或玩家指令在 World.Events 中的事件号。</summary>
public sealed record HistoryEvent(long Id, int Year, int CivId, int RegionId, string Kind, string Text,
    IReadOnlyList<long> Causes, IReadOnlyList<long> Influences)
{
    public string CivName { get; init; } = "";
    public long? SourceEventId { get; init; }
    public double OldValue { get; init; }
    public double Value { get; init; }
    public int PlanetId { get; init; } = 2;
    public int Pattern { get; init; } = -1;
}

public sealed record YearReport(int Year, IReadOnlyList<SettlementReport> Rows,
    IReadOnlyList<HistoryEvent> Events, IReadOnlyList<CivStatus> Civilizations)
{
    /// <summary>实际年界绝对秒。无活跃聚落时的空预览没有年界。</summary>
    public long EndSeconds { get; init; } = -1;
    public RelationState Relations { get; init; } = new();
    public IReadOnlyList<DiplomacyEvent> Diplomacy { get; init; } = [];
}
