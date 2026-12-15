namespace Cosmos.Core;

public sealed partial class World
{
    // Derived from Events in command order. A save needs only the original input
    // stream, including the planet and the distinct facility at this address.
    private readonly Dictionary<(int Civ, int Region, int Kind), List<WorldEvent>> _roadOrders = [];
    internal bool HasRoadOrders => _roadOrders.Count != 0;

    public bool RoadClosed(int civ, int region, int kind) =>
        RoadClosedAt(civ, region, kind, Seconds);

    /// <summary>查询当秒最后一条有效指令。未下令时默认通行，未来预测沿用现状。</summary>
    internal bool RoadClosedAt(int civ, int region, int kind, long seconds) =>
        ClosureAt(civ, region, kind, seconds) != null;

    private WorldEvent? ClosureAt(int civ, int region, int kind, long seconds)
    {
        if (!HasRoadOrders || !_roadOrders.TryGetValue((civ, region, kind), out var orders))
            return null;
        int lo = 0, hi = orders.Count;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (orders[mid].Seconds <= seconds) lo = mid + 1;
            else hi = mid;
        }
        if (lo == 0 || orders[lo - 1].Value == 0) return null;
        var order = orders[lo - 1];
        // A settlement disappears at the year boundary, before any commands at
        // that same second. Its successor (possibly on another planet) inherits
        // no closure, while queries for the earlier occupation remain valid.
        for (int i = _ruins.Count - 1; i >= 0; --i)
        {
            var ruin = _ruins[i];
            if (ruin.Seconds <= order.Seconds) break;
            if (ruin.Seconds <= seconds && ruin.CivId == civ && ruin.RegionId == region &&
                ruin.PlanetId == order.TargetId) return null;
        }
        return order;
    }

    /// <summary>封闭或恢复一处设施的进出道路。未开工、已经消亡或没有变化时不占指令号。</summary>
    public Preview? PreviewRoad(int civ, int region, int kind, bool closed)
    {
        if ((uint)civ >= Civilizations.Count || (uint)region >= 12 || (uint)kind >= FieldNetwork.Count ||
            !Civilizations[civ].Alive || RoadClosed(civ, region, kind) == closed) return null;
        var site = Settlements.FirstOrDefault(s => s.CivId == civ && s.RegionId == region && s.Population > 0);
        if (site == null || Industry(civ, region, kind) is null) return null;
        int value = closed ? 1 : 0;
        return new Preview(_nextCommand, Seconds, site.PlanetId, 1 - value, value, value)
        {
            Kind = "Road", Owner = _identity, CivId = civ, RegionId = region, Facility = kind
        };
    }

    public bool SetRoadClosed(int civ, int region, int kind, bool closed) =>
        PreviewRoad(civ, region, kind, closed) is { } order && Confirm(order);

    private void IndexRoadOrder(WorldEvent entry)
    {
        var key = (entry.CivId, entry.RegionId, entry.Facility!.Value);
        if (!_roadOrders.TryGetValue(key, out var orders)) _roadOrders[key] = orders = [];
        orders.Add(entry);
        InvalidateIndustry();
        if(HasTrade)CheckTradeRoads();
        if(HasHazards)CheckReliefRoads();
    }
}
