using System.Security.Cryptography;

namespace Cosmos.Core;

/// <summary>同星球的双边关系。PledgedAmount 为次年仍有缺口时承诺的最高保供额。</summary>
public sealed record RelationState(bool Contacted = false, int ContactYear = 0, int PlanetId = -1,
    int Trust = 0, int LastYear = 0, bool Cooperative = false, int FoodTotal = 0, int KnowledgeTotal = 0)
{
    public int PledgeYear { get; init; }
    public int PledgedBy { get; init; } = -1;
    public int PledgedTo { get; init; } = -1;
    public int PledgedAmount { get; init; }
    public long? PledgeEventId { get; init; }

    public static int AdjustTrust(int trust, bool fulfilled)
    {
        if (trust is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(trust));
        return Math.Clamp(trust + (fulfilled ? 10 : -15), -100, 100);
    }
}

/// <summary>From/To 分别为粮食或知识的提供方与接受方。SourceEventId 指向同年年报中的 E 事件。</summary>
public sealed record DiplomacyEvent(long Id, long Seconds, int Year, string Kind, int PlanetId,
    int FromCivId, int FromRegionId, int ToCivId, int ToRegionId, int Amount,
    int TrustBefore, int TrustAfter, string Text)
{
    public string FromName { get; init; } = "";
    public string ToName { get; init; } = "";
    public int ProjectId { get; init; } = -1;
    public int Reserve { get; init; }
    public int Requested { get; init; }
    public int Available { get; init; }
    public long? SourceEventId { get; init; }
    public long? PledgeEventId { get; init; }
    public DecisionOption? Offer { get; init; }
    public DecisionOption? Retain { get; init; }
}

public sealed partial class World
{
    private readonly List<DiplomacyEvent> _diplomacyHistory = [];
    private byte[] _diplomacyHash = new byte[32];
    public RelationState Relations { get; private set; } = new();
    public IReadOnlyList<DiplomacyEvent> DiplomacyHistory { get; private set; } = [];

    private bool JointIntent(int trust) => trust >= (Settings.Cooperation ? 0 : 20);

    private void InitializeDiplomacy()
    {
        DiplomacyHistory = _diplomacyHistory.AsReadOnly();
        var contact = FirstContact(Settlements, Seconds, Year);
        if (contact is null) return;
        Relations = new(true, Year, contact.PlanetId, Cooperative: JointIntent(0));
        RememberDiplomacy(contact);
    }

    private DiplomacyEvent? FirstContact(IEnumerable<Settlement> locations, long seconds, int year)
    {
        foreach (var left in locations.Where(s => s.CivId == 0 && s.Population > 0))
        foreach (var right in locations.Where(s => s.CivId == 1 && s.Population > 0))
        {
            if (left.PlanetId != right.PlanetId) continue;
            var places = Regions(left.PlanetId);
            if (left.RegionId != right.RegionId && !places[left.RegionId].Neighbors.Contains(right.RegionId))
                continue;
            string from = Civilizations[0].Name, to = Civilizations[1].Name;
            string text = $"{from}与{to}在{places[left.RegionId].Name}、{places[right.RegionId].Name}建立接触，信任 0";
            return new DiplomacyEvent(_diplomacyHistory.Count + 1L, seconds, year, "Contact", left.PlanetId,
                0, left.RegionId, 1, right.RegionId, 0, 0, 0, text) { FromName = from, ToName = to };
        }
        return null;
    }

    private void CommitDiplomacy(YearReport report)
    {
        Relations = report.Relations;
        foreach (var item in report.Diplomacy) RememberDiplomacy(item);
    }

    private void RememberDiplomacy(DiplomacyEvent item)
    {
        _diplomacyHistory.Add(item);
        using var stream = new MemoryStream(256);
        using var w = new BinaryWriter(stream);
        w.Write(_diplomacyHash);
        w.Write(item.Id);
        w.Write(item.Seconds);
        w.Write(item.Year);
        w.Write(item.Kind);
        w.Write(item.PlanetId);
        w.Write(item.FromCivId);
        w.Write(item.FromRegionId);
        w.Write(item.FromName);
        w.Write(item.ToCivId);
        w.Write(item.ToRegionId);
        w.Write(item.ToName);
        w.Write(item.Amount);
        w.Write(item.ProjectId);
        w.Write(item.Reserve);
        w.Write(item.Requested);
        w.Write(item.Available);
        w.Write(item.TrustBefore);
        w.Write(item.TrustAfter);
        w.Write(item.SourceEventId ?? 0);
        w.Write(item.PledgeEventId ?? 0);
        if (item.Offer is { } offer) WriteOption(w, offer);
        if (item.Retain is { } retain) WriteOption(w, retain);
        _diplomacyHash = SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    private void WriteDiplomacy(BinaryWriter w)
    {
        w.Write(Settings.Cooperation);
        w.Write(_diplomacyHash);
        w.Write(_diplomacyHistory.Count);
        w.Write(Relations.Contacted);
        w.Write(Relations.ContactYear);
        w.Write(Relations.PlanetId);
        w.Write(Relations.Trust);
        w.Write(Relations.LastYear);
        w.Write(Relations.Cooperative);
        w.Write(Relations.FoodTotal);
        w.Write(Relations.KnowledgeTotal);
        w.Write(Relations.PledgeYear);
        w.Write(Relations.PledgedBy);
        w.Write(Relations.PledgedTo);
        w.Write(Relations.PledgedAmount);
        w.Write(Relations.PledgeEventId ?? 0);
    }
}
