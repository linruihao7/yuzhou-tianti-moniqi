namespace Cosmos.Core;

public readonly record struct GrainClaim(int Office,int District,int Need,int Promised);

public sealed partial class World
{
    /// <summary>Cover conditional pledges first. Divide each pool by request
    /// size. Stable ids, never dictionary order, decide the final indivisible units.</summary>
    public static int[] DivideGrain(int available,IReadOnlyList<GrainClaim> claims)
    {
        if(available<0 || claims.Any(c=>c.Need<0 || c.Promised<0))throw new ArgumentOutOfRangeException(nameof(available));
        int[] order=Enumerable.Range(0,claims.Count).OrderBy(i=>claims[i].Office).ThenBy(i=>claims[i].District).ToArray();
        if(order.Select(i=>(claims[i].Office,claims[i].District)).Distinct().Count()!=order.Length)
            throw new ArgumentException("同一城市只能提交一份请求。",nameof(claims));
        var result=new int[claims.Count];
        var promises=Allocate(available,order.Select(i=>Math.Min(claims[i].Need,claims[i].Promised)).ToArray());
        var shares=Allocate(available-promises.Sum(),order.Select((i,n)=>claims[i].Need-promises[n]).ToArray());
        for(int i=0;i<order.Length;i++)result[order[i]]=promises[i]+shares[i];
        return result;
    }

    private DiplomacyPlan Negotiate(List<Account> accounts,Preview? preview,bool settled)
    {
        var states=new Dictionary<(int,int),RelationState>(_relations);
        var exchanges=new List<DiplomacyEvent>();
        var grouped=accounts.GroupBy(a=>a.CivId).ToDictionary(g=>g.Key,g=>g.OrderBy(a=>a.RegionId).ToArray());
        long close=SocialEpoch+Year*YearSeconds;
        var used=new HashSet<(int,int)>();
        var hungry=grouped.Where(p=>p.Value.Any(a=>a.Shortage>0)).Select(p=>p.Key).ToHashSet();
        string prefix=settled?"":"预演 · ";
        int Stock(Account a)=>Math.Max(0,a.Remaining-a.SafetyReserve);
        foreach(var pair in _relations)
            if(pair.Value.PledgeYear!=0 && pair.Value.PledgeYear<=Year)
                states[pair.Key]=pair.Value with {PledgeYear=0,PledgedBy=-1,PledgedTo=-1,PledgedAmount=0,PledgeEventId=null};
        var donors=accounts.Where(a=>!hungry.Contains(a.CivId) || _relations.Values.Any(p=>
            p.PledgeYear==Year && p.PledgedBy==a.CivId)).OrderByDescending(a=>_relations.Values.Any(p=>
                p.PledgeYear==Year && p.PledgedBy==a.CivId)).ThenByDescending(Stock).ThenBy(a=>a.CivId).ThenBy(a=>a.RegionId);
        foreach(var donor in donors)
        {
            int from=donor.CivId;
            int available=hungry.Contains(from)?0:Stock(donor);
            var wants=new List<(Account Target,GrainClaim Claim,string Block)>();
            foreach(int to in hungry.Order())
            {
                if(from==to || used.Contains(PairKey(from,to)))continue;
                var t=Mutual(from,to);
                // The population on the other side is not consulted before contact.
                if(!t.Contacted || t.LastYear==Year || t.PlanetId!=donor.PlanetId)continue;
                int promised=t.PledgedBy==from && t.PledgedTo==to && t.PledgeYear==Year?t.PledgedAmount:0;
                if(available<=0 && promised<=0) continue;
                var town=grouped[to].Where(a=>a.Shortage>0).OrderByDescending(a=>a.Shortage).ThenBy(a=>a.RegionId).FirstOrDefault();
                if(town==null)continue;
                string road=PassageReason(from,to,preview);
                if(road=="" && (Gate(from,donor.RegionId,4,preview) || Gate(to,town.RegionId,4,preview)))road="当地转运场封路";
                double attitude=promised>0 || Settings.Cooperation?1:.57+.43*MigrationPreference(from);
                var share=Option("Share","运送余粮",available>0,"扣除安全储备后再分配",1,attitude,(100+t.Trust)/200d,.3);
                var retain=Option("Retain","增加储粮",true,"为下一年储粮",1,.5,.5,0);
                if(road=="" && promised==0 && share.Score<=retain.Score)road="议会选择保留储备";
                wants.Add((town,new(to,town.RegionId,road==""?town.Shortage:0,promised),road));
            }
            if(wants.Count==0)continue;
            int[] amounts=DivideGrain(available,wants.Select(w=>w.Claim).ToArray());
            for(int i=0;i<wants.Count;i++)
            {
                var (receiver,claim,reason)=wants[i];
                int to=receiver.CivId,need=receiver.Shortage;
                var key=PairKey(from,to);
                used.Add(key);
                var old=Mutual(from,to);
                int amount=amounts[i];
                bool breach=amount<Math.Min(claim.Promised,need);
                string kind=amount>0?"Food":breach?"Breach":"Refuse";
                int trust=breach?RelationState.AdjustTrust(old.Trust,false):amount>0?RelationState.AdjustTrust(old.Trust,true):old.Trust;
                string giver=Civilizations[from].Name,recipient=Civilizations[to].Name;
                string detail=reason!=""?reason:$"共 {wants.Count} 方求粮，余量 {available}，申请 {need}，分到 {amount}";
                if(breach)detail+=$"，未能兑现 {Math.Min(need,claim.Promised)} 粮";
                long id=_diplomacyHistory.Count+exchanges.Count+1;
                var item=new DiplomacyEvent(id,close,Year,kind,donor.PlanetId,from,donor.RegionId,to,
                    receiver.RegionId,amount,old.Trust,trust,$"{prefix}{giver} → {recipient} · {detail}，信任 {old.Trust} → {trust}")
                    {FromName=giver,ToName=recipient,Requested=need,Available=available,Reserve=donor.SafetyReserve,
                     PledgeEventId=claim.Promised>0?old.PledgeEventId:null};
                exchanges.Add(item);
                var next=states[key] with {Trust=trust,LastYear=Year,Cooperative=JointIntent(trust) && trust>=0,
                    FoodTotal=checked(old.FoodTotal+amount)};
                if(amount>0)
                {
                    donor.FoodSent+=amount;receiver.FoodReceived+=amount;
                    CalculateBalance(donor);CalculateBalance(receiver);
                    if(donor.Remaining<donor.SafetyReserve || receiver.Shortage!=need-amount)
                        throw new InvalidOperationException("援粮超过可用库存或重复入库。");
                    next=next with {PledgeYear=Year+1,PledgedBy=from,PledgedTo=to,PledgedAmount=amount,PledgeEventId=id};
                }
                states[key]=next;
            }
        }

        // Older histories scheduled lessons immediately after food relief.
        // R1.1 waits for the expedition decision and final production plan.
        if(!HasCorrections || !HasPaths)
            CouncilLessons(grouped,hungry,used,states,exchanges,preview,settled);
        return new DiplomacyPlan(states.GetValueOrDefault((0,1))??new()) {Exchanges=exchanges.ToArray(),Treaties=states};
    }

    private void CouncilLessons(Dictionary<int,Account[]> grouped,HashSet<int> hungry,HashSet<(int,int)> used,
        Dictionary<(int,int),RelationState> states,List<DiplomacyEvent> exchanges,Preview? preview,bool settled)
    {
        long close=SocialEpoch+Year*YearSeconds;
        string prefix=settled?"":"预演 · ";
        bool localStudy=HasCorrections && HasPaths;
        foreach(int student in grouped.Keys.Order())
        {
            if(hungry.Contains(student))continue;
            var tech=Development(student);
            if(tech.ProjectId<0 || tech.Materials<tech.MaterialCost ||
                (localStudy?FrozenEra(student):!tech.CanInspire || tech.Labor<=0))continue;
            int ProgressOf(DevelopmentState d)=>preview is {IsInspire:true} && preview.CivId==d.CivId?(int)preview.Value:d.Progress;
            foreach(int teacher in grouped.Keys.Order())
            {
                if(teacher==student || used.Contains(PairKey(teacher,student)) || hungry.Contains(teacher) ||
                    !Mutual(teacher,student).Contacted || PassageReason(teacher,student,preview)!="")continue;
                var d=Development(teacher);
                bool completed=tech.ProjectId switch
                {
                    StorageProject=>d.Storage,IrrigationProject=>d.Irrigation,WorkshopProject=>d.Workshop,
                    MarketProject when localStudy=>CityAges.At(this,teacher)>=2,
                    GuildProject when localStudy=>CityAges.At(this,teacher)>=3,
                    AstronomyProject=>d.Observatory,CommunicationProject=>d.Communication,EngineeringProject=>d.OrbitalEngineering,_=>false
                };
                int target=completed?tech.Required:d.ProjectId==tech.ProjectId?Math.Min(tech.Required,ProgressOf(d)):0;
                int points=Math.Min(3,target-ProgressOf(tech));
                if(points<=0)continue;
                if(localStudy)
                {
                    points=Math.Min(points,LessonAllowance(tech,grouped[student]));
                    if(points<=0)break;
                }
                var key=PairKey(teacher,student);
                var t=states[key];
                int trust=RelationState.AdjustTrust(t.Trust,true);
                var a=grouped[teacher].OrderByDescending(s=>s.Population).First();
                var b=grouped[student].OrderByDescending(s=>s.Population).First();
                exchanges.Add(new DiplomacyEvent(_diplomacyHistory.Count+exchanges.Count+1L,close,Year,"Knowledge",
                    a.PlanetId,teacher,a.RegionId,student,b.RegionId,points,t.Trust,trust,
                    $"{prefix}{Civilizations[teacher].Name}与{Civilizations[student].Name}分享{tech.Project}知识 {points} 点")
                    { FromName=Civilizations[teacher].Name,ToName=Civilizations[student].Name,ProjectId=tech.ProjectId });
                states[key]=t with {LastYear=Year,Trust=trust,Cooperative=JointIntent(trust),KnowledgeTotal=t.KnowledgeTotal+points};
                used.Add(key);
                break;
            }
        }
    }

    private DiplomacyPlan ContactsAtClose(DiplomacyPlan plan,List<Account> accounts,IReadOnlyList<CivStatus> totals,
        Preview? preview,bool settled)
    {
        var states=plan.Treaties!;
        var events=plan.Exchanges!.ToList();
        if(HasCorrections && HasPaths && states.Count!=0)
        {
            var grouped=accounts.Where(a=>a.Population>0).GroupBy(a=>a.CivId)
                .ToDictionary(g=>g.Key,g=>g.OrderBy(a=>a.RegionId).ToArray());
            // Receiving relief does not reopen a slot for teaching this year.
            var hungry=accounts.Where(a=>a.Shortage>0 || a.FoodReceived>0).Select(a=>a.CivId).ToHashSet();
            var used=states.Where(p=>p.Value.LastYear==Year).Select(p=>p.Key).ToHashSet();
            CouncilLessons(grouped,hungry,used,states,events,preview,settled);
        }
        foreach(var key in states.Keys.ToArray())
            if(!totals[key.Item1].Alive || !totals[key.Item2].Alive)
                states[key]=states[key] with {Contacted=false,Cooperative=false};
        var homes=accounts.Select(a=>new Settlement(a.CivId,a.RegionId,a.FinalPopulation,a.Remaining,0){PlanetId=a.PlanetId});
        foreach(var (a,b) in Neighbours(homes))
        {
            var key=PairKey(a.CivId,b.CivId);
            if(states.ContainsKey(key))continue;
            states[key]=new(true,Year,a.PlanetId,Cooperative:JointIntent(0));
            events.Add(Meeting(a,b,SocialEpoch+Year*YearSeconds,_diplomacyHistory.Count+events.Count+1));
        }
        return new DiplomacyPlan(states.GetValueOrDefault((0,1))??new()) {Exchanges=events.ToArray(),Treaties=states};
    }
}
