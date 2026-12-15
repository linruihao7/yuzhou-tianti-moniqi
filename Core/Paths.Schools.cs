namespace Cosmos.Core;

public sealed partial class World
{
    private void ClosePaths(YearReport report)
    {
        // Evaluate every town from the same completed year. An idea cannot hop
        // through several ports in one turn simply because of list ordering.
        var last=_schools.Values.ToArray();
        var groups=_living.Select(i=>_registry[i-1]).Where(r=>r.Home>0&&r.Journey==0&&r.Alive)
            .ToLookup(r=>r.Home);
        foreach(var town in _places.Where(p=>p.Active).ToArray())
        {
            int id=town.Id;
            if(!_schools.TryGetValue(id,out var s) || !HasCorrections && s.Civic!=town.CivId)
            {
                NewSchool(town);s=_schools[id];
            }
            // A charter or union transfers the same town after its accounts
            // close. Look up this year's work under the former authority,
            // then reassess staffing and maintenance under the new one.
            int previous=s.Civic;
            if(previous!=town.CivId)_schools[id]=s=s with {Civic=town.CivId};
            var row=report.Rows.FirstOrDefault(r=>r.CivId==previous && r.RegionId==town.RegionId && r.PlanetId==town.PlanetId);
            if(row==null || row.Population==0)continue;
            var adults=groups[id].Where(p=>p.Age(report.Year)>=16 && !p.Sick && !p.Retired).ToArray();
            var mentor=Person(s.Mentor);
            if(mentor is not {Alive:true,Retired:false,Sick:false,Journey:0} || mentor.Home!=id)
            {
                mentor=adults.MaxBy(r=>r.Skill+(r.Kind==7?4:0)+(r.Mother==s.Mentor && s.Mentor>0?2:0));
                if(mentor!=null && s.Mentor>0 && s.Level>0)
                    PathNote(town,"传承",mentor.Name+"接过"+Paths.Name(s.Focus)+"学派笔记",mentor.Id);
                s=s with{Mentor=mentor?.Id??0};
            }
            int age=CityAges.At(this,town.CivId);
            bool safe=row.Shortage==0 && row.FinalPopulation>0;
            int steady=safe?s.Stable+1:0;
            int cap=safe && (row.Harvest>=row.Demand || row.FoodReceived>0 || row.Remaining>0)?s.Capacity+1:Math.Max(0,s.Capacity-2);
            if(s.LocalAge<age && cap>=4 && report.Year>s.Transition+2)
            {
                s=s with{LocalAge=s.LocalAge+1,Transition=report.Year};cap=0;
                PathNote(town,"普及",CityAges.Title(this,s.LocalAge)+"的技艺已在本地投入使用",s.Mentor);
            }
            s=s with{Stable=steady,Capacity=cap};
            var depot=Inventory(id);
            if(depot==null)continue;
            var peer=last.FirstOrDefault(x=>x.Place!=id && x.Operating && x.Level>=3 &&
                x.Focus!=s.Focus && TradePlace(x.Place) is {Active:true} other &&
                (other.PlanetId==town.PlanetId && (row.Incoming>0 || depot.ReceivedLoads>0) &&
                 (other.CivId==town.CivId || _contracts.Any(o=>o.Buyer==id && o.Seller==x.Place && o.Stage==ContractStage.Delivered))));
            if(peer!=null && (s.Introduced&(1<<(int)peer.Focus))==0 && report.Year%7==id%7)
            {
                s=s with{Introduced=s.Introduced|(1<<(int)peer.Focus)};
                PathNote(town,"交流","商旅带来"+Paths.Technique(peer.Focus,peer.Line)+"的记录",s.Mentor);
            }
            if(report.Year>=s.NextReview && s.Level==0 && mentor!=null)
                s=ChooseSchool(s,town,row,depot,mentor);
            if(s.Level==0){_schools[id]=s;continue;}
            bool crisis=CrisisAt(id) is {Active:true};
            bool powered=_industry.TryGetValue(DistrictKey(town.CivId,town.RegionId),out var yard) &&
                yard.Yards[5].Received>0;
            bool energy=s.LocalAge<4 || s.Focus is not (PathKind.Digital or PathKind.Machine) &&
                s.Second is not (PathKind.Digital or PathKind.Machine) || powered;
            bool wet=s.Focus is not (PathKind.Living or PathKind.Habitat) &&
                s.Second is not (PathKind.Living or PathKind.Habitat) || Landscape().Waters[Patch(town.PlanetId,town.RegionId)/2].Water>4;
            int staff=s.Second==PathKind.Common?2:3;
            bool service=safe && !crisis && energy && wet && mentor!=null && adults.Length>=staff;
            string reason=!safe?"缺粮，先照顾居民":crisis?"救灾占用人手":!energy?"缺电，设备停转":
                !wet?"水源不足，等待恢复":mentor==null || adults.Length<2?"正在寻找接班人":adults.Length<staff?"联合工坊缺少协作人员":"";
            int pace=service?1:0;
            if(service && s.Level==2 && s.Focus==PathKind.Mind && s.Line==1 && mentor!.Skill>5)pace++;
            int level=s.Level;
            int trials=s.Trials+pace;
            bool refusal=s.Declined;
            int next=s.NextReview;
            bool decide=service && report.Year>=next && (level<3 || s.Service>0);
            if(decide && level==1 && trials>=6 && s.LocalAge>=1)
            {
                if(depot.Available>0)
                {
                    FundStudy(town,"地方试制",report.EndSeconds);level=2;trials=0;next=report.Year+6;
                    PathNote(town,"试点",Paths.Technique(s.Focus,s.Line)+"开始试用，领用 1 份材料",s.Mentor);
                }
                else reason="等待本镇交来一份材料";
            }
            else if(decide && level==2 && trials>=12 && s.LocalAge>=2)
            {
                level=3;trials=0;next=report.Year+18;
                PathNote(town,"应用",Paths.Technique(s.Focus,s.Line)+"向普通家庭开放",s.Mentor);
            }
            else if(decide && level==3 && s.LocalAge>=5 && trials>=18 &&
                s.Focus!=PathKind.Common && !refusal)
            {
                int willing=adults.Count(p=>(PersonPath(p.Id)??(Consents(p,s.Focus)?s.Focus:PathKind.Common))==s.Focus);
                bool approved=willing*2>adults.Length && NoiseAt(id,s.Since,404+(int)s.Focus,100)>=16;
                if(!approved)
                {
                    refusal=true;
                    PathNote(town,"表决","居民保留原有生活，只采用"+Paths.Technique(s.Focus,s.Line),s.Mentor);
                }
                else if(depot.Available<3)reason="飞升设施缺少 3 份本地材料";
                else
                {
                    for(int i=0;i<3;i++)FundStudy(town,"飞升设施",report.EndSeconds);
                    level=4;trials=0;next=report.Year+12;
                    PathNote(town,"飞升",Paths.Name(s.Focus)+"飞升通过，愿意参与 "+willing+" 人，保留不同意者",s.Mentor);
                }
            }
            if(s.Focus==PathKind.Common && level>=3)refusal=true;
            if(decide && level==4 && s.Second==PathKind.Common && trials>=12 && s.LocalAge>=5)
            {
                int learned=s.Introduced|s.UsedClues;
                var options=Enum.GetValues<PathKind>().Where(k=>k!=PathKind.Common && k!=s.Focus &&
                    (learned&(1<<(int)k))!=0).ToArray();
                if(options.Length>0 && depot.Available>=2 && NoiseAt(id,report.Year,95,100)<50)
                {
                    var second=options[NoiseAt(id,s.Attempts,96,options.Length)];
                    if(adults.Length>=3 && adults.Count(p=>Consents(p,second)) * 2>adults.Length)
                    {
                        FundStudy(town,"融合试验",report.EndSeconds);
                        s=s with{Second=second};
                        PathNote(town,"融合",Paths.Name(s.Focus)+"与"+Paths.Name(second)+"的联合工坊投用",s.Mentor);
                    }
                    else PathNote(town,"保留","居民暂缓引入"+Paths.Name(second)+"，维持现有工坊",s.Mentor);
                }
                next=report.Year+12;
            }
            if(service && level>=3 && ((report.Year-s.Since)%8==0 || s.Level>=3 && s.Service==0))
            {
                int need=s.Second==PathKind.Common?1:2;
                if(Inventory(id)!.Available>=need)
                {
                    for(int i=0;i<need;i++)FundStudy(town,"学派维护",report.EndSeconds);
                    s=s with {Service=8};
                }
                else s=s with{Service=0};
            }
            else if(level>=3 && s.Level<3)s=s with{Service=8};
            if(level>=3 && s.Service==0){service=false;reason="缺乏维护材料，等待本地修复";}
            bool active=service && level>=2;
            if(active!=s.Operating && s.Level>=2)PathNote(town,active?"恢复":"停运",active?Paths.Technique(s.Focus,s.Line)+"恢复运转":reason,s.Mentor);
            if(level>=4 && active)
            {
                foreach(var adult in adults)
                {
                    if(_chosenBodies.ContainsKey(adult.Id))continue;
                    var path=Consents(adult,s.Focus)?s.Focus:PathKind.Common;
                    _chosenBodies[adult.Id]=path;
                    unchecked{_pathSeal=(_pathSeal^(uint)adult.Id^(uint)path)*1099511628211UL;}
                }
            }
            int participants=level<4?0:groups[id].Count(p=>PersonPath(p.Id)==s.Focus);
            if(level==4 && active && !adults.Any(p=>PersonPath(p.Id)==s.Focus))
            {
                active=false;reason="本地没有愿意参与的在岗者";
            }
            int holdouts=level<4?0:groups[id].Count(p=>PersonPath(p.Id)==PathKind.Common);
            if(reason.Length==0)
                reason=level switch{
                    1=>s.LocalAge<1?"等待稳定农庄与工匠":$"收集证据 {Math.Min(6,trials)}/6",
                    2=>s.LocalAge<2?"等待市集和师徒推广":$"试用 {Math.Min(12,trials)}/12",
                    3=>refusal?"保留原身，维持民用":s.LocalAge<5?"民用普及，等待现代公共服务":"正在评议是否飞升",
                    _=>"维护中，允许保留原身"};
            s=s with{Level=level,Trials=trials,NextReview=next,Declined=refusal,Operating=active,Reason=reason,
                Participants=participants,Holdouts=holdouts};
            _schools[id]=s;
        }
        foreach(int id in _schools.Keys.ToArray())
            if(TradePlace(id) is not {Active:true})_schools.Remove(id);
        foreach(var c in Civilizations)if(!c.Alive){_practices.Remove(c.Id);_holdEra.Remove(c.Id);_practiceReasons.Remove(c.Id);}
        CloseLand(report);
    }

    private bool Consents(Resident p,PathKind k)=>NoiseAt(p.Id,p.Family,300+(int)k,100)<61+(p.Preference%4)*4;
    private void FundStudy(FrontierPlace town,string reason,long at)
    {
        TakeSupplies(town.CivId,town.Id,1,reason,at);
        PublishCapital(town.CivId);
    }

    private LocalSchool ChooseSchool(LocalSchool s,FrontierPlace p,SettlementReport r,Warehouse depot,Resident mentor)
    {
        int water=(int)(Regions(p.PlanetId)[p.RegionId].Water*10);
        int contact=s.Introduced,signals=_memories.Count(m=>m.PlanetId==p.PlanetId&&m.RegionId==p.RegionId);
        int[] weights=[18,13+Math.Min(14,signals*4)+(r.Incoming>0?6:0),
            12+(depot.RepairsDue?9:0)+(p.Trade==TownTrade.Mine?12:0)+(r.Population<450?5:0),
            11+water+(r.Shortage>0?7:0),6+(r.Population>600?7:0),5+water/2];
        for(int i=0;i<weights.Length;i++)
        {
            if((contact&(1<<i))!=0)weights[i]+=10;
            // Clues use a separate local decision below.
            if(mentor.Preference%weights.Length==i)weights[i]+=6;
        }
        int roll=NoiseAt(p.Id,s.Since,s.Attempts+570,weights.Sum());
        int pick=0;while(pick<weights.Length-1 && (roll-=weights[pick])>=0)pick++;
        // A new subject must change the question asked. Reusing a roll on
        // equally sized cumulative tables made some towns ignore every clue.
        if(s.UsedClues!=0)
        {
            int choice=-1,best=int.MinValue;
            for(int i=0;i<weights.Length;i++)
            {
                if((s.UsedClues&(1<<i))==0)continue;
                int fit=Math.Min(88,65+weights[i]);
                int margin=fit-NoiseAt(p.Id,s.Since,1100+i,100);
                if(margin>0 && margin>best){best=margin;choice=i;}
            }
            if(choice>=0)pick=choice;
            else if((s.UsedClues&(1<<pick))==0)
                PathNote(p,"婉拒",mentor.Name+"暂未采用线索，继续调查当地需求",mentor.Id);
        }
        int line=NoiseAt(p.Id,s.Attempts+1,858+pick,2);
        var k=(PathKind)pick;
        var source=(s.UsedClues&(1<<pick))!=0?"追查留下的线索":(contact&(1<<pick))!=0?"学习外地技艺":
            k switch{PathKind.Mind=>"调查守夜口述",PathKind.Machine=>"解决搬运缺工",PathKind.Living=>"研究当地水土",
                PathKind.Digital=>"整理师徒档案",PathKind.Habitat=>"修复林地与河网",_=>"改善市集与救济"};
        PathNote(p,"选路",mentor.Name+source+"，尝试"+Paths.Technique(k,line),mentor.Id);
        return s with{Focus=k,Line=line,NextReview=Year+6,Attempts=s.Attempts+1,Level=1,Trials=0,Reason=source};
    }

    private bool HasService(int civ,int region,PathKind kind,int line=-1)
    {
        if(!HasPaths || Place(civ,region) is not {} town ||
            SchoolAt(town.Id) is not {Operating:true,Level:>=2} s)return false;
        return s.Focus==kind && (line<0 || s.Line==line || s.Level==4 && s.Participants>0) ||
            kind!=PathKind.Common && s.Second==kind && s.Level==4;
    }
    public int TownAge(int civ,int region)
    {
        int age=CityAges.At(this,civ);
        if(!HasPaths || Place(civ,region) is not {} town || SchoolAt(town.Id) is not {} s)return age;
        return Math.Min(age,s.LocalAge);
    }
}
