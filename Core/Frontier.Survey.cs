namespace Cosmos.Core;

public sealed partial class World
{
    private static double Unit(double x)=>Math.Clamp(x,0,1);
    private int MaxHeadcount(int planet,int region)=>planet==2 && region==4?
        Settings.ValleyCapacity:Regions(planet)[region].Capacity*10;

    // Only adjacent districts have been surveyed. Capacity is frozen for the
    // year, including reservations made by parties that departed last year.
    public IReadOnlyList<FrontierSite> Survey(int civ,int region)
    {
        if(Place(civ,region) is not {} town)return [];
        var spaces=new int[12];
        for(int i=0;i<12;i++)spaces[i]=MaxHeadcount(town.PlanetId,i);
        foreach(var city in Settlements)
            if(city.PlanetId==town.PlanetId)spaces[city.RegionId]=Math.Max(0,spaces[city.RegionId]-city.Population);
        ReserveCamps(town.PlanetId,spaces);
        return SurveySites(town,spaces,null).AsReadOnly();
    }

    private void ReserveCamps(int planet,int[] spaces)
    {
        foreach(var t in _trails)
            if(t!=null && t.Crew.PlanetId==planet)
                spaces[t.Crew.Target]=Math.Max(0,spaces[t.Crew.Target]-t.Crew.People);
    }

    private bool Gate(int civ,int region,int yard,Preview? preview)=>
        preview is { IsRoad:true } && preview.CivId==civ && preview.RegionId==region && preview.Facility==yard?
            preview.Value==1:RoadClosed(civ,region,yard);

    private List<FrontierSite> SurveySites(FrontierPlace town,int[] spaces,Preview? preview)
    {
        int planet=town.PlanetId,source=town.RegionId,civ=town.CivId;
        var map=Regions(planet);
        double pref=MigrationPreference(civ);
        bool blocked=Gate(civ,source,2,preview);
        var results=new List<FrontierSite>(4);
        var seasons=Seasons();
        foreach(int i in map[source].Neighbors)
        {
            int patch=Patch(planet,i);
            var local=Landscape().Land[patch];
            var zone=map[i];var climate=Climate(planet,i,preview);
            int distance=(i/4==source/4?95:118)+(int)Math.Round(25*(1-zone.Water));
            int water=seasons.Terms[patch,3].Water;
            int timber=local.Trees+seasons.Mature[patch],raw=timber+local.Ore;
            int risk=(int)Math.Round(100*Unit(.40*(1-climate.Comfort)+.35*(1-zone.Water)+
                .25*(1-Unit(water/40d))));
            bool taken=Settlements.Any(s=>s.PlanetId==planet && s.RegionId==i);
            bool reserved=_trails.Any(t=>t?.Crew is {} q && q.PlanetId==planet && q.Target==i);
            string reason=taken?"已有主城，避免争用现有农地":reserved?"已有队伍预留营地":
                spaces[i]<1?"可接纳人数已满":blocked?"矿场工具运输道路封闭":
                climate.Cold || !climate.Habitable?"气温不宜安营":water<6?"枯水季存水不足":
                climate.Harvest<8?"无法维持首年食物供应":"";
            bool viable=reason.Length==0;
            double income=Unit(.34*Unit(climate.Harvest/95d)+.26*Unit(water/54d)+
                .24*Unit(raw/95d)+.16*Unit(spaces[i]/160d));
            double like=pref*Unit(raw/100d)+(1-pref)*Unit(climate.Harvest/110d);
            bool reuse=_abandoned.Contains(patch);
            double learned=reuse?.55:.5;
            double cost=Unit(distance/300d+risk/180d);
            int score=(int)Math.Round(Option("Camp","营地",viable,"",income,like,learned,cost).Score);
            if(viable)reason=(reuse?"可复用旧址地基，":"")+ $"余水 {water}，木矿 {raw}，可接纳 {spaces[i]} 人，路程 {distance} 天";
            results.Add(new(i,water,raw,spaces[i],distance,risk,score,viable,reason));
        }
        results.Sort((a,b)=>a.Available!=b.Available?b.Available.CompareTo(a.Available):
            a.Score!=b.Score?b.Score.CompareTo(a.Score):a.RegionId.CompareTo(b.RegionId));
        for(int i=0;i<results.Count;i++)
        {
            var s=results[i];
            if(!s.Available)continue;
            results[i]=s with {Reason=(i==0?"优先勘察，":s.Score==results[0].Score?"同分按地区编号候补，":"综合得分较低，")+s.Reason};
        }
        return results;
    }

    private sealed record PioneerBid(FrontierPlace Origin,FrontierSite? Site,int Wanted,string Reason,
        DecisionOption Move,DecisionOption Hold,bool Approved);

    private void ConsiderExpansion(List<Account> accounts,int[][] spaces,Preview? preview)
    {
        foreach(var civ in Civilizations)
        {
            // One major action per civilisation. Emergency movement and relief
            // are booked before any investment in a voluntary expedition.
            if(!civ.Alive || _trails[civ.Id]!=null || accounts.Any(a=>a.CivId==civ.Id && a.Shortage>0) ||
                HasHazards && _rescues.Values.Any(c=>c.Active && c.Office==civ.Id))continue;
            Account? selected=null;
            foreach(var a in accounts)
            {
                if(a.CivId!=civ.Id || a.Target>=0 || a.Population<150 || a.Plan is not {} work)continue;
                var town=Place(a.CivId,a.RegionId)!;
                var m=_markets[Address(a.CivId,a.RegionId)];
                if(Year-town.Founded<2 || m.LastScout>0 && Year-m.LastScout<3)continue;
                var land=Landscape().Land[Patch(a.PlanetId,a.RegionId)];
                int mining=work.Sites[2]?.Move(work.End).Made??0;
                bool scarce=land.Ore-mining<=land.MaxOre/8 && (town.Trade==TownTrade.Mine || m.Idle is >0 and <=3);
                bool water=a.CropPercent<80 && a.Population>MaxHeadcount(a.PlanetId,a.RegionId)/2;
                bool crowded=a.Population>=MaxHeadcount(a.PlanetId,a.RegionId)*.98 && a.Harvest<a.Demand;
                if(!scarce && !water && !crowded)continue;
                string why=scarce?"本地矿层接近采尽":water?"旱季压低了收成":"当地人口接近承载上限";
                var choices=SurveySites(town,spaces[a.PlanetId],preview);
                var best=choices.FirstOrDefault(x=>x.Available);
                int request=Math.Min(160,a.Population*12/100);
                int provisions=Provisions(request);
                string stop=best==null?choices.FirstOrDefault(x=>x.Reason.Contains("封闭"))?.Reason??"附近没有安全的空地":
                    a.Remaining<provisions+(a.Demand+3)/4?"余粮不够同时供应母城和队伍":
                    Development(a.CivId).Materials<ToolCost(a.PlanetId,best.RegionId)?"工具材料不足":"";
                bool eligible=stop.Length==0;
                double preference=MigrationPreference(a.CivId);
                double gain=best==null?0:Unit(.45+best.Score*.005);
                double cost=best==null?1:Unit(best.Distance/300d+best.Risk*.005);
                var go=Option("Pioneer","派出拓荒队",eligible,eligible?why+"，"+best!.Reason:stop,
                    gain,preference,.6,cost);
                var stay=Option("Stay","留守转业",true,"保留人手与工具，等待下一次勘察",.64,1-preference,.5,0);
                bool depart=eligible && (go.Score>stay.Score+1e-10 ||
                    Math.Abs(go.Score-stay.Score)<1e-10 && a.Start.LastAction=="Pioneer");
                string note=why+"。"+(depart?"优先拓荒":!eligible?stop:"留守转业综合得分更高");
                a.Scout=new(town,best,request,note,go,stay,depart);
                if(depart && (selected==null || go.Score>selected.Scout!.Move.Score ||
                    go.Score==selected.Scout!.Move.Score && a.RegionId<selected.RegionId))selected=a;
            }
            foreach(var a in accounts)
            {
                if(a.CivId!=civ.Id || a.Scout is not {} p)continue;
                if(a!=selected)
                {
                    if(p.Approved)a.Scout=p=p with {Approved=false,Reason="本年度优先由另一座聚落组织队伍"};
                    a.Alternative=p.Move with {Reason=p.Reason};
                    a.Choice=p.Hold with {Reason=p.Reason};
                    continue;
                }
                a.Choice=p.Move;a.Alternative=p.Hold;a.Request=p.Wanted;a.Target=p.Site!.RegionId;
            }
        }
    }

    private static int Provisions(int n)=>2*((n+9)/10)+2;
    private int ToolCost(int planet,int target)=>_abandoned.Contains(Patch(planet,target))?6:8;
}
