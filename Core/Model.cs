namespace Cosmos.Core;

/// <summary>半径相对母体，参考相位用弧度，时间从开局零秒起算。显示尺寸不进入内核。</summary>
public sealed record Body(int Id, string Name, int ParentId, double Radius,
    double PeriodDays, double Phase, long EpochSeconds, double Atmosphere)
{
    internal double AngleAt(long seconds)
    {
        if (ParentId < 0) return 0;
        var period = PeriodDays * World.DaySeconds;
        var elapsed = (seconds - EpochSeconds) % period;
        return (Phase + Math.Tau * (elapsed / period)) % Math.Tau;
    }
}

/// <summary>Id 和邻区编号均为星球内的局部编号，Capacity 为年基础产能。</summary>
public sealed record Region(int Id, string Name, double Offset, double Water, int Capacity,
    IReadOnlyList<int> Neighbors);

public readonly record struct Climate(double Flux, double Temperature, double Comfort,
    int Harvest, bool Cold, bool Habitable);

public readonly record struct FarmEstimate(int Population, int Initial, int Harvest, int Aid,
    int Demand, int Used, int Remaining, int Shortage);

/// <summary>预览只借用下一个指令编号。放弃这个值即取消，不占号也不改变世界。</summary>
public sealed record Preview(long Id, long Seconds, int TargetId, double OldValue,
    double Value, double Requested)
{
    internal object? Owner { get; init; }
    public string Kind { get; init; } = TargetId == 0 ? "Light" : "Orbit";
    public int CivId { get; init; } = -1;
    public int RegionId { get; init; } = -1;
    public int Amount { get; init; }
    public int Pattern { get; init; } = -1;
    public int ProjectId { get; init; } = -1;
    public int WitnessCount { get; init; }
    public int? Facility { get; init; }
    public bool IsRoad => Kind == "Road";
    public bool IsLight => Kind == "Light";
    public bool IsOrbit => Kind == "Orbit";
    public bool IsAid => Kind == "Aid";
    public bool IsSignal => Kind == "Signal";
    public bool IsSeed => Kind == "Seed";
    public bool IsInspire => Kind == "Inspire";
    public bool Clamped => (IsLight || IsOrbit) && Requested != Value;
}

public sealed record WorldEvent(long Id, long Seconds, int TargetId, string Kind, string Text)
{
    public string CivName { get; init; } = "";
    public double OldValue { get; init; }
    public double Value { get; init; }
    public long? CommandId { get; init; }
    public int CivId { get; init; } = -1;
    public int RegionId { get; init; } = -1;
    public int Amount { get; init; }
    public int Pattern { get; init; } = -1;
    public int ProjectId { get; init; } = -1;
    public int WitnessCount { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Facility { get; init; }
    public IReadOnlyList<SignalMemory> Observations { get; init; } = Array.Empty<SignalMemory>();
}

/// <summary>只有文明当时能看到的信息。目击时间、地点、节奏与口述文本都不含玩家指令编号。</summary>
public sealed record SignalMemory(int CivId, int PlanetId, int RegionId, int Pattern,
    int Year, long Seconds, bool Anomaly, string Text)
{
    public string CivName { get; init; } = "";
    public int PreviousYear { get; init; }
}
