namespace Cosmos.Core;

public enum TownTrade { Mixed, Farm, Mine, Port }
public enum TrailStage { Travel, Tents, Store, Water, Road, Homes, Return }

// Town numbers and expedition numbers are stable for the lifetime of a history.
// Founding and closure years use the local social calendar. Zero means still active.
public sealed record FrontierPlace(int Id,int ParentId,int CivId,int PlanetId,int RegionId,int Founded,
    int Ended,int Population,int Stock,TownTrade Trade,string Reason)
{
    public bool Active => Ended==0;
}

public sealed record FrontierTrip(int Id,int ParentId,int CivId,int PlanetId,int Origin,int Target,
    int People,int Food,int Tools,long Departed,long Arrival,TrailStage Stage,double Progress,string Reason);
public sealed record FrontierSite(int RegionId,int Water,int Resources,int Capacity,int Distance,
    int Risk,int Score,bool Available,string Reason);
public sealed record FrontierNews(long Seconds,int Year,int CivId,int PlanetId,int RegionId,
    int PlaceId,int TripId,string Kind,string Text);

// This scenario uses the same clock and road command as a normal game.
public static class FrontierStory
{
    public const int Planet=2, Civ=0, Region=0, Seed=20261212, OpeningYear=8;
    public const string Condition="关闭矿场道路";

    public static World Create() => new(Seed, CivSettings.Partnership with { Ecological=true, Frontier=true });

    public static World Start()
    {
        var world=Create();
        world.Step((OpeningYear-1)*World.YearSeconds);
        return world;
    }

    public static bool Change(World world) => world.SetRoadClosed(Civ,Region,2,true);
}

public static class FrontierNames
{
    public static string Label(this TownTrade t) => t switch
    {
        TownTrade.Farm=>"农镇", TownTrade.Mine=>"矿镇", TownTrade.Port=>"港镇", _=>"混合镇"
    };

    public static string Label(this TrailStage stage) => stage switch
    {
        TrailStage.Travel=>"赶路", TrailStage.Tents=>"扎营", TrailStage.Store=>"建临时仓库",
        TrailStage.Water=>"取水", TrailStage.Road=>"修路", TrailStage.Homes=>"建住房", _=>"折返"
    };
}
