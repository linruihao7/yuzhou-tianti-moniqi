namespace Cosmos.Core;

/// <summary>每颗行星至多一个中继工程。出资累计只含建造材料，维护单独记账。</summary>
public sealed record RelayState(int PlanetId, int RegionId = -1, int OwnerId = -1, int PartnerId = -1,
    string Status = "None", int Invested = 0, int OwnerPaid = 0, int PartnerPaid = 0, int ProposedYear = 0,
    int ReadyYear = 0, int LaunchYear = 0, int MissedYears = 0, string Reason = "尚无提案")
{
    public bool Joint => PartnerId >= 0;
    public bool Active => Status == "Online";
    public bool Visible => Status is "Online" or "Offline";
    public string OwnerName { get; init; } = "";
    public string PartnerName { get; init; } = "";
}

/// <summary>保存最近一次决策时可见的三个方案。立项后不随库存变化重算旧提案。</summary>
public sealed record RelayProposal(int CivId, int Year, DecisionOption Solo, DecisionOption Joint,
    DecisionOption Wait, string Choice, string Reason);

/// <summary>Before、After 为出资方材料余额，DevelopmentId 回指同一笔 D 账。</summary>
public sealed record OrbitEvent(long Id, long Seconds, int Year, int PlanetId, int RegionId,
    int CivId, int PartnerId, string Kind, string Text, string CivName,
    int Amount, int Before, int After, int Invested, long? DevelopmentId)
{
    public RelayProposal? Proposal { get; init; }
}

public sealed partial class World
{
    private readonly RelayState[] _stations = [new(1), new(2), new(3)];
    private RelayProposal[] _proposals = [EmptyProposal(0), EmptyProposal(1)];
    private readonly List<OrbitEvent> _orbitHistory = [];
    public IReadOnlyList<RelayState> Stations { get; private set; } = [];
    public IReadOnlyList<RelayProposal> Proposals { get; private set; } = [];
    public IReadOnlyList<OrbitEvent> OrbitHistory { get; private set; } = [];

    private void InitializeOrbit()
    {
        Stations = Array.AsReadOnly(_stations);
        Proposals = Array.AsReadOnly(_proposals);
        OrbitHistory = _orbitHistory.AsReadOnly();
        ObservationLog = _observationLog.AsReadOnly();
    }

    public RelayState Station(int planetId)
    {
        CheckPlanet(planetId);
        return _stations[planetId - 1];
    }

    public RelayProposal Proposal(int civId)
    {
        if (civId < 0 || civId >= _proposals.Length) throw new ArgumentOutOfRangeException(nameof(civId));
        return _proposals[civId];
    }

    public bool CanTransmit(int civId)
    {
        var station = Station(HomePlanet(civId));
        return station.Active && Civilizations[civId].Alive && Development(civId).Communication &&
            (station.OwnerId == civId || station.PartnerId == civId);
    }

    private static RelayProposal EmptyProposal(int id)
    {
        const string missing = "尚未完成轨道工程";
        return new(id, 0,
            Option("Solo", "独建", false, missing, 0, 0, 0, 1),
            Option("Joint", "合建", false, missing, 0, 0, 0, 1),
            Option("Wait", "暂缓", true, missing, 1, .5, .5, 0), "Wait", missing);
    }
}
