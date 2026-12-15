namespace Cosmos.Core;

public sealed partial class World
{
    // Inventory belongs to one trail until annual registration. Travel and
    // construction milestones are exact clock events, never viewport updates.
    private sealed record Trail(FrontierTrip Crew,long Next,int Supply,int Packed,long Time,bool Reuse);
    private long NextTrailSeconds
    {
        get
        {
            long next=long.MaxValue;
            foreach(var t in _trails) if(t!=null && t.Next<next)next=t.Next;
            return next;
        }
    }

    public IReadOnlyList<FrontierTrip> Expeditions
    {
        get
        {
            if(!Array.Exists(_trails,t=>t!=null))return [];
            var active=new List<FrontierTrip>(2);
            foreach(var t in _trails)
            {
                if(t==null)continue;
                var q=t.Crew;
                double progress=q.Stage is TrailStage.Travel or TrailStage.Return?
                    Unit((Seconds-q.Departed)/(double)Math.Max(1,q.Arrival-q.Departed)):1;
                active.Add(q with {Progress=progress});
            }
            return active.AsReadOnly();
        }
    }

    private void StepTrailClock()
    {
        for(int civ=0;civ<_trails.Length;civ++)
            if(_trails[civ] is {} t && t.Next==Seconds)
                _trails[civ]=ChangeStage(t,null,true);
    }

    private Trail ChangeStage(Trail t,Preview? preview,bool commit)
    {
        var q=t.Crew;
        long at=t.Next;
        string kind;
        if(q.Stage==TrailStage.Return)
        {
            q=q with {Reason="已回到母城，等待本年末恢复户籍",Progress=1};
            t=t with {Next=long.MaxValue};
            kind="Home";
        }
        else
        {
            int quarter=Math.Min(3,(int)((at-SocialEpoch)%YearSeconds/DaySeconds)/91);
            int level=Seasons().Terms[Patch(q.PlanetId,q.Target),quarter].Water;
            var climate=Climate(q.PlanetId,q.Target,preview);
            int daily=(q.People+9)/10;
            // Normal work uses one year's rations over the five checkpoints.
            // Outside the comfortable range, heat loss or spoilage increases
            // needs. Never spend the separate ration reserved for the return.
            int phase=(int)q.Stage;
            int eat=daily*(phase+1)/5-daily*phase/5;
            int extra=climate.Comfort<.75?(int)Math.Ceiling(daily*(1-climate.Comfort)/5):0;
            eat+=extra;
            int spend=q.Stage switch
            {
                TrailStage.Travel=>0,TrailStage.Tents=>2,TrailStage.Store=>1,
                TrailStage.Water=>t.Reuse?0:2,_=>3
            };
            string fail=!climate.Habitable || climate.Cold?"气温不宜继续定居":level<3?"取水点干涸":
                q.Food<eat+daily?"口粮不足，保留回程粮":q.Tools<spend?"工具不足":"";
            if(fail.Length>0)
            {
                // An outbound survey cuts a trail while carrying a building kit.
                // Returning light along it takes half as many days, rounded up.
                // Five gates end by day 273, return by 340 at the longest.
                long back=at+((t.Time/DaySeconds+1)/2)*DaySeconds;
                q=q with {Stage=TrailStage.Return,Departed=at,Arrival=back,Progress=0,
                    Reason=fail+"，全队携余物折返",Food=Math.Max(0,q.Food-daily)};
                t=t with {Next=back};
                kind="Retreat";
            }
            else
            {
                TrailStage stage=q.Stage+1;
                string why=stage switch
                {
                    TrailStage.Tents=>"已到达，搭起帐篷，尚未登记为聚落",
                    TrailStage.Store=>"临时仓库存放随队口粮",
                    TrailStage.Water=>$"勘定取水点，流域余水 {level}",
                    TrailStage.Road=>t.Reuse?"旧路地基可用，节约两份工具":"连接营地与母城的道路施工",
                    _=>"首批住房落成，等待年末登记，次年开始生产"
                };
                if(extra>0)why+=$"，冷热损耗额外用粮 {extra} 份";
                q=q with {Stage=stage,Progress=1,Reason=why,Food=q.Food-eat,Tools=q.Tools-spend};
                t=t with {Next=stage==TrailStage.Homes?long.MaxValue:at+35*DaySeconds};
                kind=stage==TrailStage.Tents?"Arrive":"Build";
            }
        }
        if(commit)
        {
            var town=_places[q.ParentId-1];
            _receipts[q.Id-1]=_receipts[q.Id-1] with {FoodUsed=t.Supply-q.Food,ToolsUsed=t.Packed-q.Tools,
                Result=q.Stage.Label()};
            Notice(at,Year,town,q.Id,kind,$"{Regions(q.PlanetId)[q.Target].Name} · {q.Reason}。余粮 {q.Food}，工具 {q.Tools}");
        }
        return t with {Crew=q};
    }

    private void SettleCamps(List<Account> accounts,Climate[][] climates,Preview? preview)
    {
        foreach(var trail in _trails)
        {
            if(trail==null)continue;
            var t=trail;
            // Preview only. At real close all milestones were already delivered
            // by AdvanceTo; projecting here cannot mutate the trail or the log.
            while(t.Next!=long.MaxValue)t=ChangeStage(t,preview,false);
            var q=t.Crew;
            bool returned=q.Stage==TrailStage.Return;
            int destination=returned?q.Origin:q.Target;
            var account=accounts.Find(a=>a.CivId==q.CivId && a.RegionId==destination);
            if(account==null)
            {
                account=new(new(q.CivId,destination,0,0,0){PlanetId=q.PlanetId},climates[q.PlanetId][destination])
                {
                    Choice=Option("Found","营地建城",true,"先靠口粮安定，来年再收获",1,0,0,0),
                    Alternative=Option("Stay","继续扎营",false,"住房已经完工",0,0,0,0)
                };
                accounts.Add(account);
            }
            account.Incoming+=q.People;
            account.Remaining+=q.Food;
            account.CampIn=t;
        }
    }

    private void CommitExpansion(List<Account> accounts,long end)
    {
        Array.Clear(_equipped);Array.Clear(_refunded);
        // Returnees and new settlers leave the transit register exactly once.
        foreach(var a in accounts)
        {
            if(a.CampIn is not {} t)continue;
            var q=t.Crew;
            _trails[q.CivId]=null;
            _refunded[q.CivId]+=q.Tools;
            _refundAt[q.CivId]=q.Origin;
            bool returned=q.Stage==TrailStage.Return;
            int newId=returned?0:_places.Count+1;
            var bill=_receipts[q.Id-1];
            _receipts[q.Id-1]=bill with {EndYear=Year,NewPlaceId=newId,Result=returned?"折返":"建城",
                FoodUsed=t.Supply-q.Food,ToolsUsed=t.Packed-q.Tools,FoodDelivered=q.Food,ToolsReturned=q.Tools};
            if(returned)
                Notice(end,Year,_places[q.ParentId-1],q.Id,"Return",$"{q.People} 人恢复户籍，退回 {q.Food} 粮、{q.Tools} 份工具");
            else
                AdmitTown(a,q.ParentId,q.Id,end);
        }
        foreach(var a in accounts.Where(x=>x.Population==0 && x.CampIn==null))
        {
            var source=accounts.FirstOrDefault(x=>x.CivId==a.CivId && x.Target==a.RegionId && x.Outgoing>0);
            AdmitTown(a,source==null?0:_addresses[Address(source.CivId,source.RegionId)],0,end);
        }
        foreach(var a in accounts)
        {
            if(a.Population==0)continue;
            int key=Address(a.CivId,a.RegionId);
            var town=_places[_addresses[key]-1];
            if(a.Scout is {} survey)
            {
                _markets[key]=_markets[key] with {LastScout=Year};
                string target=survey.Site==null?"":$"，首选{Regions(a.PlanetId)[survey.Site.RegionId].Name}";
                string scores=$"，拓荒 {Math.Round(survey.Move.Score)} 分、留守 {Math.Round(survey.Hold.Score)} 分";
                string reason=survey.Approved && a.Outgoing==0?"名额由其他迁移队伍用尽，留守":survey.Reason;
                Notice(end,Year,town,0,"Survey",reason+target+scores);
            }
            if(a.Outgoing<=0)continue;
            string to=Regions(a.PlanetId)[a.Target].Name;
            if(a.Choice.Kind!="Pioneer")
            {
                Notice(end,Year,town,0,"Migrate",$"缺粮 {a.Shortage}，{a.Outgoing} 人迁往{to}，余粮 {a.Remaining}");
                continue;
            }
            var site=a.Scout!.Site!;
            long time=site.Distance*DaySeconds;
            int tools=ToolCost(a.PlanetId,a.Target);
            _equipped[a.CivId]=tools;
            var q=new FrontierTrip(_receipts.Count+1,town.Id,a.CivId,a.PlanetId,a.RegionId,a.Target,
                a.Outgoing,a.Rations,tools,end,end+time,TrailStage.Travel,0,a.Scout.Reason);
            _trails[a.CivId]=new(q,end+time,a.Rations,tools,time,tools==6);
            _receipts.Add(new(q.Id,q.CivId,q.PlanetId,q.Origin,q.Target,q.People,q.Food,q.Tools,0,0,0,0,Year,0,0,"途中"));
            Notice(end,Year,town,q.Id,"Depart",$"{q.People} 人前往{to}。从母城带走 {q.Food} 份粮食、{q.Tools} 份工具，预计 {site.Distance} 天到达");
        }
    }

    private void AdmitTown(Account a,int parent,int trip,long end)
    {
        bool revived=_abandoned.Contains(Patch(a.PlanetId,a.RegionId));
        string reason=revived?"重新定居旧址，沿用原地块余量":trip==0?"缺粮迁入，年末安置":"住房落成，营地获准建城";
        var town=RegisterTown(new(a.CivId,a.RegionId,a.FinalPopulation,a.Remaining,0){PlanetId=a.PlanetId},
            parent,Year,reason);
        Notice(end,Year,town,trip,"Found",$"{Regions(a.PlanetId)[a.RegionId].Name} · {reason}，{a.Incoming} 人，余粮 {a.Remaining}，次年开始生产");
        if(revived)Notice(end,Year,town,trip,"Revive","重新使用原有地基，工人、车辆、道路状态与仓库重新登记");
    }
}
