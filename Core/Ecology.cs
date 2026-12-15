namespace Cosmos.Core;

/// <summary>一地一片林、一条矿脉。水量和鱼群按两相邻地区共用，Local 前缀是本区份额。
/// 所有年内计数截至当前模拟秒，季内天数从零起算。年度计划量单独列出。</summary>
public readonly record struct ResourceView
{
    public int PlanetId {get;init;}
    public int RegionId {get;init;}
    public int PatchId=>(PlanetId-1)*12+RegionId;
    public int Season {get;init;}
    public int SeasonDay {get;init;}
    public int Forest {get;init;}
    public int ForestMax {get;init;}
    public int Saplings {get;init;}
    public int Felled {get;init;}
    public int Regrown {get;init;}
    public long TotalFelled {get;init;}
    public long TotalRegrown {get;init;}
    public int OpeningForest {get;init;}
    public int Ore {get;init;}
    public int OreMax {get;init;}
    public int Mined {get;init;}
    public int OpeningOre {get;init;}
    public int Basin {get;init;}
    public int Water {get;init;}
    public int WaterMax {get;init;}
    public int OpeningWater {get;init;}
    public int Rain {get;init;}
    public int Draw {get;init;}
    public int LocalDraw {get;init;}
    public int LocalNeed {get;init;}
    public int SeasonalNeed {get;init;}
    public int SeasonalDraw {get;init;}
    public int Pasture {get;init;}
    public int Shoal {get;init;}
    public int Fish {get;init;}
    public int FishMax {get;init;}
    public int OpeningFish {get;init;}
    public int Catch {get;init;}
    public int Landed {get;init;}
    public int LocalCatch {get;init;}
    public int LocalLanded {get;init;}
    public int Recovery {get;init;}
    public int AtSea=>LocalCatch-LocalLanded;
    public int QuotaFishing {get;init;}
    public int Stumps=>ForestMax-Forest-Saplings;
}

public sealed partial class World
{
    public int Season=>SeasonAt(Seconds);
    public int SeasonAt(long seconds)
    {
        long relative=Math.Max(0,seconds-Math.Max(0,SocialEpoch));
        int day=(int)(relative/DaySeconds%365);
        return Settings.Ecological && relative/YearSeconds>=Settings.LegacyYears?
            Math.Min(3,day/91):day*4/365;
    }

    // No slot belongs to a town. Abandonment releases people and warehouses,
    // never the land. Two longitudes share one watershed on the same planet.
    private static int Patch(int planet,int region)=>(planet-1)*12+region;
    private readonly record struct Land(int MaxTrees,int Trees,int Young,int Nursery,
        int MaxOre,int Ore,int Pasture,int Vigor,long Felled,long Regrown);
    private readonly record struct BasinBalance(int Water,int Fish);
    private sealed record Opening(Land[] Land,BasinBalance[] Waters);
    private Opening? _ecology;
    private Opening Landscape()
    {
        if(_ecology!=null)return _ecology;
        var map=new Land[36];
        var waters=new BasinBalance[18];
        for(int i=0;i<map.Length;i++)
        {
            var region=Regions(1+i/12)[i%12];
            var stream=new SeedStream(unchecked((ulong)Seed ^ (0xA451122F7DA641C5UL*(ulong)(i+1))));
            int wood=10+(int)(14*region.Water)+stream.Next(0,5);
            int ore=stream.Next(71,94);
            map[i]=new(wood,wood,0,0,ore,ore,85,100,0,0);
            if(i%2==0)waters[i/2]=new(WaterCapacity*3/4,FishCapacity*3/4);
        }
        return _ecology=new(map,waters);
    }

    /// <summary>按使用者稳定编号分配同一资源，返回值顺序仍与请求顺序一致。</summary>
    public static int[] ShareResource(int available, params (int SiteId,int Amount)[] applications)
    {
        ArgumentNullException.ThrowIfNull(applications);
        if(applications.Length==1)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(available);
            ArgumentOutOfRangeException.ThrowIfNegative(applications[0].Amount);
            return [Math.Min(available,applications[0].Amount)];
        }
        var order=Enumerable.Range(0,applications.Length).OrderBy(i=>applications[i].SiteId).ToArray();
        for(int j=1;j<order.Length;j++)
            if(applications[order[j]].SiteId==applications[order[j-1]].SiteId)
                throw new ArgumentException("同一设施只能请求一次。",nameof(applications));
        var awards=Allocate(available,order.Select(i=>applications[i].Amount).ToArray());
        var result=new int[order.Length];
        for(int j=0;j<order.Length;j++)result[order[j]]=awards[j];
        return result;
    }

    /// <summary>年度内调整配额，返回每处尚可采集的份额。已完成的量不可撤销。</summary>
    public static int[] RemainingQuota(int opening,params (int SiteId,int Completed,int Pending)[] requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        var total=new (int SiteId,int Amount)[requests.Length];
        int capacity=opening;
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        for(int i=0;i<requests.Length;i++)
        {
            var r=requests[i];
            ArgumentOutOfRangeException.ThrowIfNegative(r.Completed);
            ArgumentOutOfRangeException.ThrowIfNegative(r.Pending);
            if(r.Completed>capacity)throw new ArgumentException("已采集量超过地块开账余量。",nameof(requests));
            capacity-=r.Completed;
            total[i]=(r.SiteId,checked(r.Completed+r.Pending));
        }
        // An unrelated command must not reweight the two claimants just
        // because one yard completed its batches earlier in the year.
        var fair=ShareResource(opening,total);
        if(capacity==opening)return fair;
        for(int i=0;i<requests.Length;i++)
            total[i]=(requests[i].SiteId,Math.Max(0,fair[i]-requests[i].Completed));
        // A changed production schedule can give a site a theoretical share
        // below its actual production. Only the uncut remainder is divisible.
        return ShareResource(capacity,total);
    }

    // Work is computed from opening balances + immutable command cuts. In
    // particular, visiting a yard cannot grant it first claim to a resource.
    private static void Reserve(Works[] town,int kind,int remaining)
    {
        if(town.Length==1 && town[0].Sites[kind]==null)return;
        int committed=0;
        var requests=new (int SiteId,int Completed,int Pending)[town.Length];
        int requested=0;
        for(int i=0;i<town.Length;i++)
        {
            var place=town[i].Place;
            var site=town[i].Sites[kind];
            int prior=site?.Prior.Completed.Made??0;
            committed+=prior;
            int net=site==null?0:site.Move(site.End).Made-prior;
            requests[i]=(DistrictKey(place.CivId,place.RegionId),prior,net);
            requested+=net;
        }
        if(committed>remaining)throw new InvalidOperationException("已采集量超过地块开账余量。");
        // A full and isolated yard has no further demand. Do not withhold
        // permissions from its neighbours for batches it cannot complete.
        int available=remaining-committed;
        if(available>requested)return;
        var grants=RemainingQuota(remaining,requests);
        for(int i=0;i<town.Length;i++)
        {
            if(town[i].Sites[kind] is not {} y)continue;
            if(available>0 && requests[i].Pending==0)continue;
            y.ExtractionLimit=y.Prior.Completed.Made+grants[i];
            y.Shared=available>0 && town.Length>1 && grants[i]<requests[i].Pending;
            if(grants[i]>0)continue;
            // Extraction can cease while the driver still has work to finish.
            var old=y.Prior.At>0?y.Prior.Completed:new Batch(y.Initial.Stock,y.Initial.Load,0,0,0,y.Initial.Leg,y.Shut);
            if(old.Stock+old.Load==0 && old.Leg==0)y.Trips=0;
        }
    }

    private (int Timber,int Ore) Collected(int patch,long until)
    {
        int timber=0,ore=0;
        for(int civ=0;civ<Civilizations.Count;civ++)
        {
            if(!_currentWork.TryGetValue(DistrictKey(civ,patch%12),out var town) ||
                town.Place.PlanetId!=1+patch/12)continue;
            timber+=town.Sites[0]?.Move(until).Made??0;
            ore+=town.Sites[2]?.Move(until).Made??0;
        }
        return (timber,ore);
    }

    /// <summary>当前模拟秒的已发生结果。未启用生态的旧世界没有资源地块。</summary>
    public ResourceView Resources(int planet,int region)
    {
        CheckPlanet(planet);
        if((uint)region>=12)throw new ArgumentOutOfRangeException(nameof(region));
        if(!Ecological)return default;
        int patch=Patch(planet,region);
        var land=Landscape().Land[patch];
        var water=Landscape().Waters[patch/2];
        var view=new ResourceView
        {
            PlanetId=planet,RegionId=region,ForestMax=land.MaxTrees,OpeningForest=land.Trees,
            Forest=land.Trees,Saplings=land.Young+land.Nursery,
            TotalFelled=land.Felled,TotalRegrown=land.Regrown,OreMax=land.MaxOre,
            OpeningOre=land.Ore,Ore=land.Ore,Pasture=land.Pasture,
            Basin=patch/2,Shoal=patch/2,OpeningWater=water.Water,Water=water.Water,
            WaterMax=WaterCapacity,FishMax=FishCapacity,OpeningFish=water.Fish,Fish=water.Fish
        };
        if(Geological)return view;
        long start=SocialEpoch+(Year-1)*YearSeconds;
        if(_workAt!=start || _workCommand!=NextCommandId)Forecast();
        var cycle=Seasons();
        var (cut,mined)=Collected(patch,Seconds);
        int season=Season,day=Day-1-91*season;
        ref readonly var q=ref cycle.Terms[patch,season];
        var previous=season==0?default:cycle.Terms[patch,season-1];
        int grown=cycle.Mature[patch];
        int caught=q.Quota+(cycle.Terms[patch^1,season].Quota);
        return view with
        {
            Season=season,SeasonDay=day,Felled=cut,Regrown=grown,Forest=land.Trees+grown-cut,
            TotalFelled=land.Felled+cut,TotalRegrown=land.Regrown+grown,
            Saplings=land.Young+land.Nursery-grown,Mined=mined,Ore=land.Ore-mined,
            Water=q.Water,Rain=q.Rain,Draw=q.Draw,LocalDraw=q.LocalDraw,LocalNeed=q.LocalNeed,
            SeasonalDraw=q.LocalDraw-previous.LocalDraw,SeasonalNeed=q.LocalNeed-previous.LocalNeed,
            Pasture=q.Pasture,Recovery=q.Recovery,Fish=q.Fish+(day<20?caught:0),
            Catch=q.Catch-(day<20?caught:0),Landed=q.Catch-(day<55?caught:0),
            QuotaFishing=q.Quota,LocalCatch=q.LocalCatch-(day<20?q.Quota:0),
            LocalLanded=q.LocalCatch-(day<55?q.Quota:0)
        };
    }

    // Called exactly once at the real year boundary, before the departing
    // crews are removed. Growth advances a cohort only in a suitable wet year.
    private void CloseEcology()
    {
        var open=Landscape();
        var cycle=Seasons();
        long end=SocialEpoch+Year*YearSeconds;
        var next=new Opening(new Land[36],new BasinBalance[18]);
        for(int i=0;i<36;i++)
        {
            var a=open.Land[i];
            var (cut,mined)=Collected(i,end);
            ref readonly var final=ref cycle.Terms[i,3];
            int growth=cycle.Mature[i];
            int trees=a.Trees+growth-cut,ore=a.Ore-mined;
            if(HasHazards)
            foreach(var c in _rescues.Values)
            {
                if(c.Kind!=Danger.Fire || c.Burned<=c.FireLoss || Patch(c.Planet,c.Region)!=i)continue;
                int lost=Math.Min(trees,c.Burned-c.FireLoss);
                c.FireLoss+=lost;trees-=lost;
                if(lost>0)LogRescue(c,"林木损失",0,lost,"年结扣除烧毁林木，未计入原木产出");
                // A scorched plot cannot burn the same tree in a later year.
                c.Burned=c.FireLoss;
            }
            int young=a.Young-growth,seed=a.Nursery;
            int vigor=(int)Math.Round(Climate(1+i/12,i%12).Comfort*100);
            int moisture=final.LocalNeed>0?100*final.LocalDraw/final.LocalNeed:final.Water;
            if(vigor>0 && moisture>=25)
            {
                int promotion=Math.Min(seed,1+Math.Min(vigor,moisture)/20);
                young+=promotion;
                seed-=promotion;
                int shoots=Math.Min(a.MaxTrees-trees-young-seed,1+Math.Min(vigor,moisture)/16);
                seed+=shoots;
            }
            if(trees<0 || ore<0 || young<0 || seed<0 || trees+young+seed>a.MaxTrees)
                throw new InvalidOperationException("自然储量与采集账不一致。");
            int maxTrees=a.MaxTrees,maxOre=a.MaxOre;
            if(HasPaths && _landEdits.Count!=0)
            {
                if(AddedToLandscape(i,Influence.Woods,end)){maxTrees+=16;seed+=16;}
                if(AddedToLandscape(i,Influence.Vein,end)){maxOre+=32;ore+=32;}
            }
            next.Land[i]=new(maxTrees,trees,young,seed,maxOre,ore,final.Pasture,vigor,
                a.Felled+cut,a.Regrown+growth);
            if(i%2==0)next.Waters[i/2]=new(final.Water,final.Fish);
        }
        _ecology=next;
        _seasons=null;
    }

    private object EcologySnapshot()=>new
    {
        Opening=Landscape(),
        Yards=_industry.OrderBy(t=>t.Key).Select(t=>new { District=t.Key,
            Counters=t.Value.Yards.Select(y=>new {y.PeakStock,y.FullSeconds}).ToArray() }).ToArray(),
        CutCounters=_cuts.OrderBy(t=>t.Key).Select(t=>new { Yard=t.Key,t.Value.Completed.PeakStock,
            t.Value.Completed.FullSeconds,t.Value.Completed.BatchNumber }).ToArray()
    };
    private void WriteEcology(BinaryWriter writer)
    {
        var opening=Landscape();
        foreach(var a in opening.Land)
        {
            writer.Write(a.MaxTrees);writer.Write(a.Trees);writer.Write(a.Young);writer.Write(a.Nursery);
            writer.Write(a.MaxOre);writer.Write(a.Ore);writer.Write(a.Pasture);writer.Write(a.Vigor);
            writer.Write(a.Felled);writer.Write(a.Regrown);
        }
        foreach(var b in opening.Waters){writer.Write(b.Water);writer.Write(b.Fish);}
    }
}
