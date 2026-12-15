namespace Cosmos.Core;

public sealed partial class World
{
    private bool HavenAssigned(int person)=>Haven?.Person(person) is {Alive:true} p&&
        (p.Location!=0||p.Ticket==0||Haven.Flight(p.Ticket) is {Active:true});

    // Only call at a year boundary, after closing the previous shift. Every
    // newly named worker comes from an existing untracked seat in that town.
    private Resident? HavenVolunteer(FrontierPlace town,int age)
    {
        if(!town.Active||town.Population<=_living.Count(i=>Person(i)!.Home==town.Id))return null;
        var p=AddPerson(town,checked(_nextEmployeeId++),age,-1,-1);
        Memo(p,"Enroll","从母港现有居民名册登记，参加旋城招募",at:Seconds);
        return p;
    }

    private HavenPerson SignHaven(HavenProgram h,Resident p)
    {
        var member=new HavenPerson(p,1,0,SocialEpoch+p.Born*YearSeconds);
        h.Roster.Add(member);
        Remember(p with{Kind=-1,Position=-1,Sick=false});
        Memo(p,"HavenRoster","本年离开地表班组，等候移民航次",at:Seconds);
        return member;
    }
    private bool HavenFamily(HavenProgram h,FrontierPlace town)
    {
        bool Free(Resident c)=>c.Alive&&c.Home==town.Id&&c.Journey==0&&!c.Retired&&!c.Sick&&
            c.Age(ElapsedYears) is >=20 and <=36&&!StationAssigned(c.Id);
        var residents=_living.Select(i=>Person(i)!).Where(Free).ToArray();
        var founder=residents.FirstOrDefault(c=>c.Children==0&&Person(c.Partner) is {Children:0} spouse&&Free(spouse));
        var mate=founder!=null?Person(founder.Partner):null;
        if(town.Population-_living.Count(i=>Person(i)!.Home==town.Id)<4)return false;
        if(founder==null||mate==null)
        {
            founder=HavenVolunteer(town,24+StyleOf(Seed,town.Id,120,7))!;
            mate=HavenVolunteer(town,25+StyleOf(Seed,town.Id,121,6))!;
            founder=Remember(founder with{Partner=mate.Id,Married=ElapsedYears});
            mate=Remember(mate with{Family=founder.Family,Partner=founder.Id,Married=ElapsedYears});
            Memo(founder,"Family","与"+mate.Name+"成家，准备迁往合港站",mate.Id,Seconds);
            Memo(mate,"Family","与"+founder.Name+"成家，准备迁往合港站",founder.Id,Seconds);
        }
        h.Founder=SignHaven(h,founder).Id;h.Mate=SignHaven(h,mate).Id;
        h.Technician=SignHaven(h,HavenVolunteer(town,22)!).Id;
        h.Farmer=SignHaven(h,HavenVolunteer(town,23)!).Id;
        ReassignHomes();InvalidateIndustry();
        return true;
    }

    private void LeaveHavenPort(HavenProgram h,HavenFlight flight)
    {
        if(flight.Person==0)return;
        var p=h.Person(flight.Person)!;
        var r=Person(p.Id)!;
        if(!p.Alive||p.Location!=flight.From||p.Ticket!=flight.Id)throw new InvalidOperationException("船票和实际登船地点不符。");
        if(p.Location==0)
        {
            if(!r.Alive||r.Home!=h.Source.Town||r.Journey!=0)
                throw new InvalidOperationException("本人已离开原港。");
            ChangeResidents(h.Source.Town,-1);
            h.Departures++;
            r=Remember(r with{Home=0,Kind=-1,Position=-1,LastMove=ElapsedYears});
        }
        p.Location=-1;p.Module=0;p.Waiting=false;
        string text=$"{p.Name}凭 {flight.Id} 号船票从{h.Sites[flight.From].Name}登船，目的地{h.Sites[flight.To].Name}。";
        Memo(r,"HavenDepart",text,at:Seconds);HavenNote(h,"Depart",text,p.Id,flight.Id,flight.From);
    }

    private void ArriveHavenPort(HavenProgram h,HavenFlight flight)
    {
        if(flight.Person==0)return;
        var p=h.Person(flight.Person)!;
        if(!p.Alive||p.Location!=-1||p.Ticket!=flight.Id)throw new InvalidOperationException("同一船票重复入港。");
        p.Location=flight.To;
        if(flight.Type!=HavenTrip.Commute)
        {
            p.PreviousHome=p.Home;p.Home=flight.To;
        }
        var resident=Person(p.Id)!;
        if(p.Location==0)
        {
            var port=ResolvePort(h.Source)!;
            ChangeResidents(port.Id,1);
            h.Returns++;
            resident=Remember(resident with{Home=port.Id,Office=port.CivId,Planet=port.PlanetId,Region=port.RegionId,LastMove=ElapsedYears});
        }
        string action=flight.Type==HavenTrip.Commute?"到港换班，常住地不变":"完成入住";
        string text=$"{p.Name}抵达{h.Sites[p.Location].Name}，{action}。船票 {flight.Id}，{flight.Berth+1} 号泊位。";
        Memo(resident,"HavenArrive",text,at:Seconds);HavenNote(h,"Arrive",text,p.Id,flight.Id,p.Location);
    }

    private void AgeHaven(HavenProgram h)
    {
        foreach(var p in h.Roster.Where(x=>x.Alive))
        {
            var r=Person(p.Id)!;
            if(p.Location==0)
            {
                // A return to the surface gives the local census authority
                // over all subsequent moves, births and deaths.
                if(!r.Alive)
                {
                    p.Died=Seconds;p.Location=-2;
                    HavenNote(h,"Death",$"{p.Name}在地表离世，仍可查原船票和后代。",p.Id,p.Ticket,0);
                }
                continue;
            }
            if(p.Location==-1||p.Age(Seconds)<p.Lifetime)continue;
            if(h.Flight(p.Ticket) is {Active:true} t)CancelHaven(h,t,"乘员离世，释放座位。");
            int last=p.Location;
            p.Died=Seconds;p.Location=-2;p.Module=0;p.Waiting=false;h.Deaths++;
            var gone=Remember(r with{Died=ElapsedYears,Kind=-1,Position=-1,Sick=false});_closedPeople++;
            string text=$"{p.Name}在{h.Sites[last].Name}离世，享年 {p.Age(Seconds)} 岁。保留旧居与亲属档案。";
            Memo(gone,"Death",text,at:Seconds);HavenNote(h,"Death",text,p.Id,p.Ticket,last);
        }
    }

    private void HavenBaby(HavenProgram h,HavenPerson parent,HavenPerson mate,int generation)
    {
        var a=Person(parent.Id)!;var b=Person(mate.Id)!;
        var newborn=AddPerson(ResolvePort(h.Source)!,checked(_nextEmployeeId++),0,-1,-1,a.Family,a.Generation+1,b.Id,a.Id);
        newborn=Remember(newborn with{Home=0});
        Remember(a with{Children=a.Children+1,LastChild=ElapsedYears});
        Remember(b with{Children=b.Children+1,LastChild=ElapsedYears});
        var baby=new HavenPerson(newborn,generation,1,Seconds);
        h.Roster.Add(baby);h.Births++;
        if(generation==2)h.Child=baby.Id;else h.Grandchild=baby.Id;
        Memo(a,"Child","在旋转城迎来"+baby.Name,baby.Id,Seconds);
        Memo(b,"Child","在旋转城迎来"+baby.Name,baby.Id,Seconds);
        Memo(newborn,"Birth","在旋转城出生，只计入轨道人口",parent.Id,Seconds);
        HavenNote(h,"Birth",$"{a.Name}与{b.Name}的孩子{baby.Name}在旋转城出生。第 {generation} 代，沿用祖籍{h.Sites[0].Name}。",baby.Id);
    }

    private void GrowHavenFamily(HavenProgram h)
    {
        if(ResolvePort(h.Source) is not {Active:true} city)return;
        bool CanGrow()=>h.Food>1&&h.Life&&h.Power&&h.Level>=4&&h.Population<h.Capacity;
        if(h.Child==0&&h.Established>0&&Seconds-h.Established>=YearSeconds/2&&CanGrow()&&
           h.Person(h.Founder) is {Location:1} parent&&h.Person(h.Mate) is {Location:1} spouse&&parent.Age(Seconds)<=44)
            HavenBaby(h,parent,spouse,2);
        else if(h.Person(h.Child) is {Location:1} heir&&h.Grandchild==0&&heir.Age(Seconds) is >=20 and <=41)
        {
            if(heir.Partner==0&&CanGrow()&&h.Supply&&FreeHands(city.Id)>2&&
                FreeHavenShip(h,0)!=null&&HavenVolunteer(city,heir.Age(Seconds)+1) is {} partner)
            {
                var a=Person(heir.Id)!;
                partner=Remember(partner with{Partner=a.Id,Family=a.Family,Married=ElapsedYears});
                Remember(a with{Partner=partner.Id,Married=ElapsedYears});
                heir.Partner=partner.Id;
                var companion=SignHaven(h,partner);
                Memo(partner,"Family","与"+heir.Name+"成家，申请乘船团聚",heir.Id,Seconds);
                Memo(a,"Family","与"+partner.Name+"成家，等待亲人抵港",partner.Id,Seconds);
                BookHaven(h,0,1,HavenTrip.Move,companion.Id);
            }
            else if(heir.Age(Seconds)>=23&&CanGrow()&&h.Person(heir.Partner) is {Location:1} other)
                HavenBaby(h,heir,other,3);
        }
        if(h.Person(h.Grandchild) is {Location:1} young&&young.Age(Seconds)>=18&&young.PreviousHome==0&&
           young.Home==1&&!h.Log.Any(e=>e.Kind=="Decision"&&e.Person==young.Id)&&FreeHavenShip(h,1)!=null)
        {
            int to=!h.Life||h.Route==HavenRoute.Home||!h.Power?0:
                HasLake&&Lake is {Region:{NewPort:true,Farm:true,Population:<4}}&&h.Supply&&h.Freight<=4?3:
                h.Sites[2] is {Active:true,Ore:>0}&&h.Supply&&!h.Protection&&h.Freight<=4&&h.Route!=HavenRoute.Habitat?2:1;
            string why=to==0?"维生或地表保障优先，申请回到祖居":to==3?"湖岸新港有农田和岗位，申请迁往远汐":to==2?"碎银尚有矿源和工位，沿通航走廊迁居":
                "外迁运费、保护区或当地岗位限制，决定留在旋城";
            HavenNote(h,"Decision",$"{young.Name}年满 {young.Age(Seconds)} 岁。{why}。",young.Id);
            if(to!=1)BookHaven(h,1,to,HavenTrip.Move,young.Id);
        }
    }

    // When the last local shift retires, a willing resident can fill that
    // particular opening. Never issue a ticket for a seat already in transit,
    // or refill an evacuation with a new ground worker.
    private void ReplaceHavenWorker(HavenProgram h)
    {
        if(!h.Supply||!h.SpareSupply||!h.Cooperation||h.MaintenanceDue||!h.Power||!h.Life||h.Established==0||
            h.Review==long.MaxValue||FreeHavenShip(h,0)==null||ResolvePort(h.Source) is not {Active:true} city||
            city.CivId!=h.Owner||city.Population<100||!GroundStationReady(city)||PassageClosed(h.Owner,city.RegionId,4))return;
        foreach(var s in h.Sites.Skip(1))
        {
            if(!s.Active||h.Current.Any(t=>t.To==s.Id&&t.Person>0)||
                h.Roster.Any(p=>p.Alive&&p.Home==s.Id&&p.Age(Seconds) is >=16 and <66)||
                s.Id==1&&s.Residents>=h.Capacity||s.Id==2&&s.Ore==0||
                s.Id>1&&s.Population>0||!h.Roster.Any(p=>p.Home==s.Id&&(!p.Alive||p.Age(Seconds)>=66)))continue;
            if(FreeHands(city.Id)<3||HavenVolunteer(city,22+StyleOf(Seed,city.Id,h.Roster.Count,10)) is not {} candidate)return;
            var member=SignHaven(h,candidate);
            var t=BookHaven(h,0,s.Id,HavenTrip.Move,member.Id)!;
            HavenNote(h,"Relief",s.Name+"缺少接班人，"+member.Name+"从原城补岗。",member.Id,t.Id,s.Id);
            return;
        }
    }

    private void AssignHaven(HavenProgram h)
    {
        foreach(var m in h.Sections)m.Occupants=0;
        foreach(var site in h.Sites){site.Population=site.Residents=site.Workers=0;}
        foreach(var p in h.Roster)
        {
            if(p.Alive)h.Sites[p.Home].Residents++;
            p.OnDuty=false;
            if(p.Location<0){p.Job=p.Alive?"乘船在途":"已故";continue;}
            var site=h.Sites[p.Location];site.Population++;
            if(p.Location==0){p.Job=HavenAssigned(p.Id)?"母港待发":"地表居民";continue;}
            if(p.Location==1)
            {
                var room=h.Sections.FirstOrDefault(m=>m.Id==p.Module&&m.Occupants<m.Capacity)??
                    h.Sections.Where(m=>m.Occupants<m.Capacity).OrderBy(m=>m.Occupants).FirstOrDefault();
                p.Module=room?.Id??0;
                if(room!=null)room.Occupants++;
            }
            int age=p.Age(Seconds);
            string job=age<16?"成长中":age>=66?"退休":p.Waiting?"撤离候补":p.Location switch
            {
                2=>site.Mine?"矿场轮班":site.Lab?"样品研究":"基地保养",
                3=>site.Lab?"冰芯研究":site.Farm?"冰原农场":"基地保养",
                _ when !h.Power=>"停电待岗",
                _ when h.MaintenanceDue=>p.Id==h.Founder?"应急维修":"待业",
                _ when h.ExpansionPaused=>"配给与巡检",
                _ when p.Id==h.Founder=>h.Level<4?"温室安装":"温室维护",
                _ when p.Id==h.Mate=>"维生值班",
                _ when h.Route==HavenRoute.DeepSpace=>"深空观测",
                _=>"港口调度"
            };
            p.OnDuty=job is not ("成长中" or "退休" or "待业" or "停电待岗" or "撤离候补");
            if(p.OnDuty)site.Workers++;
            if(job==p.Job)continue;
            p.Job=job;
            HavenNote(h,"Job",$"{p.Name}在{site.Name}转为{job}。",p.Id,p.Ticket,site.Id);
        }
    }
}
