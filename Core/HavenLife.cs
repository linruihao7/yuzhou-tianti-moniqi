namespace Cosmos.Core;

public sealed partial class World
{
    private void SealHaven(HavenProgram h)
    {
        foreach(var m in h.Sections.Where(m=>m.Active&&(m.Level==4||!h.Power)))
        {
            m.Stage=HavenStage.Sealed;m.Since=Seconds;
            HavenNote(h,"Seal",$"{m.Level} 级舱封闭，原住户转入开放舱或避险区。");
        }
        UpdateHavenLevel(h);
    }

    private void UpdateHavenLevel(HavenProgram h)
    {
        int level=3;
        foreach(var m in h.Sections)
        {
            if(!m.Active||!h.Power||!h.Life||h.Population==0)break;
            if(m.Level>=5&&(h.MaintenanceDue||h.OnDuty==0||h.Sites[1].Stores<2))break;
            if(m.Level==6&&(h.Food==0||!h.Sites[1].Farm||h.Sites[1].Stores<3))break;
            level=m.Level;
        }
        if(h.Level==level)return;
        h.Level=level;
        HavenNote(h,"Level",$"通过供能、维生和岗位复核，当前运行等级 {level}。保留原舱号。");
    }

    private void BuildHaven(HavenProgram h)
    {
        if(!h.Power||!h.Life||h.Population==0||h.OnDuty==0||h.MaintenanceDue)return;
        var s=h.Sites[1];int parts=FreeParts(h,s);
        var sealedSection=h.Sections.FirstOrDefault(m=>m.Stage==HavenStage.Sealed);
        if(sealedSection!=null)
        {
            if(parts==0)return;
            h.Spent.AddRange(IssueHavenParts(h,1));
            s.Parts--;s.UsedParts++;h.Repairs++;sealedSection.Repairs++;
            sealedSection.Stage=HavenStage.Trial;sealedSection.Since=Seconds;
            HavenNote(h,"Repair",$"{sealedSection.Level} 级舱消耗 1 份备件，原接口补焊，重新试压。");
            return;
        }
        if(h.ExpansionPaused)return;
        var m=h.Sections.FirstOrDefault(m=>!m.Active);
        if(m==null)
        {
            int level=h.Sections.Count+4;
            if(level>6||parts<3||s.Food<1||level>=5&&(!h.Sites[2].Active||!h.Sites[3].Active)||
                level==6&&(s.Workers<2||!s.Farm||!h.Supply))return;
            var lots=IssueHavenParts(h,3);
            InvestHaven(h,s,3);
            h.Sections.Add(new(level,h.Style,Seconds,lots));
            HavenNote(h,"Frame",$"{level} 级舱用 3 份在库构件铺设骨架，等待接通设备。",h.Founder,lots[0].Flight);
            return;
        }
        if(m.Stage==HavenStage.Frame)
        {
            m.Stage=HavenStage.Connecting;
            HavenNote(h,"Connect",$"{m.Level} 级舱接入供电、旋转轴承和维生管线。",h.Founder,m.Flight);
        }
        else if(m.Stage==HavenStage.Connecting)
        {
            m.Stage=HavenStage.Trial;m.InstalledAt=Seconds;
            HavenNote(h,"Trial",$"{m.Level} 级舱试转，验收前不开放床位。",h.Founder,m.Flight);
        }
        else if(m.Stage==HavenStage.Trial&&s.Food>0)
        {
            if(m.OnlineAt==0)
            {
                m.OnlineAt=Seconds;
                if(m.Level>=5&&h.Roster.LastOrDefault(p=>p.Location==1&&p.Id!=h.Founder) is {} occupant)
                {
                    occupant.Module=m.Id;
                    HavenNote(h,"Room",$"{occupant.Name}迁入新开放的 {m.Level} 级舱。",occupant.Id,m.Flight);
                }
            }
            m.Stage=HavenStage.Online;s.Stores=Math.Max(s.Stores,m.Level-3);
            if(m.Level==4&&h.Established==0)h.Established=Seconds;
            string label=m.Level switch{4=>"旋转居住站与温室",5=>"环形太空港与换班廊",_=>"轨道城市与地方服务区"};
            HavenNote(h,"Open",label+"通过试运行，开放 "+m.Capacity+" 个床位。",h.Founder,m.Flight);
        }
        m.Since=Seconds;
    }

    private void RunHaven(HavenProgram h)
    {
        if(h.TotalRiders==0&&h.Departures>0&&h.Active==0&&!h.Roster.Any(p=>p.Alive&&p.Ticket==0))
        {
            h.Level=3;h.Review=long.MaxValue;
            foreach(var m in h.Sections.Where(m=>m.Active)){m.Stage=HavenStage.Sealed;m.Since=Seconds;}
            HavenNote(h,"Retired","最后一位住户离开，保留原港、旧舱、窗口与余货。");
            return;
        }
        bool shift=h.Cycle>=16||h.Cycle%3==0;
        bool broken=!h.Supply||!h.SpareSupply;
        if(shift)
        {
            h.Interruptions=broken?h.Interruptions+1:0;
            if(h.Established!=0)
            {
                AccountHavenPower(h);
                MaintainHaven(h,broken);
            }
            foreach(var p in h.Roster.Where(p=>p.OnDuty))p.Shifts++;
        }
        BuildHaven(h);
        AssignHaven(h);
        foreach(var s in h.Sites.Skip(1))OperateHavenSite(h,s,shift);
        AssignHaven(h);UpdateHavenLevel(h);
        if(shift||h.Cycle<16)SelectHavenRoute(h);
        DiscussHaven(h);
        DispatchHaven(h);
        SupplyHaven(h);
        AssignHaven(h);UpdateHavenLevel(h);
    }

    private static void AccountHavenPower(HavenProgram h)
    {
        int made=h.Power?12:0;
        int use=Math.Min(made+h.Battery,2+h.Sections.Count(m=>m.Active)*2+h.Sites.Skip(1).Count(s=>s.Active));
        int available=h.Battery+made-use;
        h.Generated+=made;h.Draw+=use;h.Curtailed+=Math.Max(0,available-6);h.Battery=Math.Min(6,available);
    }

    private void MaintainHaven(HavenProgram h,bool broken)
    {
        var station=h.Sites[1];int free=FreeParts(h,station);
        // A missed delivery removes the spare margin first. Deferred work
        // is retired one item per shift, using a part actually on the shelf.
        bool paused=free<3&&broken||h.Unrepaired>0;
        if(paused&&!h.ExpansionPaused)HavenNote(h,"Pause","零件库存触及检修底线，暂停扩建，先保留维生工位。");
        h.ExpansionPaused=paused;
        if(h.Unrepaired>0&&free>0&&h.Power)
        {
            h.Spent.AddRange(IssueHavenParts(h,1));station.Parts--;station.UsedParts++;free--;h.Unrepaired--;h.Repairs++;
            HavenNote(h,"Repair",$"领用 1 份零件修复旧欠项，尚余 {h.Unrepaired} 项。");
        }
        if(broken||h.Cycle%4==0)
        {
            if(free>0){h.Spent.AddRange(IssueHavenParts(h,1));station.Parts--;station.UsedParts++;h.Repairs++;}
            else h.Unrepaired++;
        }
        if(h.Unrepaired>0&&!h.MaintenanceDue)
        {
            h.ExpansionPaused=true;
            HavenNote(h,"Alarm","维生接头缺件，维修告急。船坞停工，登记撤离候补。");
            SealHaven(h);
        }
        h.MaintenanceDue=h.Unrepaired>0;
        if(!h.MaintenanceDue&&!broken)
        {
            h.ExpansionPaused=false;
            foreach(var resident in h.Roster)resident.Waiting=false;
        }
    }

    private void OperateHavenSite(HavenProgram h,HavenSite s,bool shift)
    {
        if(!s.Active)return;
        bool staffed=s.Workers>0;
        bool ore=s.Id==2&&s.Ore>0&&h.Freight<7&&!h.Protection&&h.Supply;
        var shore=HasLake&&s.Id==3?Lake?.Region:null;
        bool wet=s.Id==3&&h.Water&&h.Freight<7&&
            (shore==null||shore.OldPort||shore.NewPort&&shore.Farm);
        s.Mine=ore&&staffed;
        s.Farm=staffed&&(wet||s.Id==1&&h.Power&&h.Sections.Any(m=>m.Level==4&&m.Active));
        s.Lab=staffed&&s.Id==3&&s.Samples>0&&(!wet||h.Prospect||h.Route==HavenRoute.DeepSpace);
        var previous=s.Role;
        s.Role=s.Id==1?HavenRole.Transfer:s.Lab?HavenRole.Research:s.Mine?HavenRole.Mine:
            s.Farm?HavenRole.Farm:!staffed||!h.Supply?HavenRole.Remote:HavenRole.Transfer;
        s.Reason=s.Role switch
        {
            HavenRole.Mine=>$"有矿源和出口，{s.Workers} 人轮班，余矿 {s.Ore}",
            HavenRole.Farm=>"冰原取水口畅通，温室有人值守",
            HavenRole.Research=>$"样品记录 {s.Samples} 份，转用实验工位",
            HavenRole.Remote=>"等待人员或补给走廊恢复",
            _=>s.Id==1?"旋转住区与固定港分开值班":"运费或资源限制，保留转运工位"
        };
        if(previous!=s.Role)HavenNote(h,"Role",s.Name+" · "+s.Reason,site:s.Id);
        if(!shift)return;
        if(s.Lab)s.Research+=s.Workers;
        if(s.Mine&&s.Parts<5&&h.Cycle%2==0)
        {s.Ore--;s.Mined++;s.Parts++;}
        if(s.Farm&&s.Food<12)
        {
            int harvest=s.Id==3?shore is {Farm:true,NewPort:true}?3+shore.Crops/25:3:h.Level>=6?Math.Min(5,2+s.Workers):2;
            if(shore is {Farm:true,NewPort:true})shore.Harvest+=harvest;
            s.Harvest+=harvest;s.Food+=harvest;
        }
        int available=FreeFood(h,s);int head=s.Population;
        bool ration=head>0&&available<head*2;
        if(ration)s.Rations++;
        int meals=Math.Min(available,ration?(head+1)/2:head);
        s.Consumed+=meals;s.Food-=meals;
        if(meals<head)s.Shortage+=head-meals;
        foreach(var p in h.Roster.Where(p=>p.Location==s.Id).OrderBy(p=>p.Meals).ThenBy(p=>p.Id).Take(meals))p.Meals++;
        if(s.Id>=2&&FreeParts(h,s)>0&&h.Cycle%8==0){s.Parts--;s.UsedParts++;h.Repairs++;}
        if(s.Id>=2&&s.Stores<3&&FreeParts(h,s)>=4&&staffed&&!h.ExpansionPaused)
        {InvestHaven(h,s,1);s.Stores++;}
    }

    private void DispatchHaven(HavenProgram h)
    {
        // The three initial moves share the surface depot with the original
        // ticket. Their supplies were reserved at the same opening.
        foreach(var (id,to) in new[]{(h.Founder,1),(h.Mate,1),(h.Technician,2),(h.Farmer,3)})
        {
            var p=h.Person(id)!;
            if(!p.Alive||p.Location!=0||p.Ticket>0||!h.Supply||!h.Life||!h.Power)continue;
            BookHaven(h,0,to,HavenTrip.Move,id,1,3);
        }
        foreach(var p in h.Roster.Where(p=>p.Location>0&&p.Location!=p.Home&&h.Flight(p.Ticket) is {Type:HavenTrip.Commute,Active:false}))
            BookHaven(h,p.Location,p.Home,HavenTrip.Commute,p.Id);
        if(h.MaintenanceDue||!h.Life||!h.Power)
        {
            // One available rescue berth per dispatch. Keep a caretaker and
            // parents of young children near the emergency food supply.
            var candidates=h.Roster.Where(p=>p.Location==1&&p.Age(Seconds)>=16&&p.Id!=h.Founder&&
                h.Flight(p.Ticket) is not {Active:true}).OrderBy(p=>p.Id==h.Mate?0:1).ThenBy(p=>p.Id).ToArray();
            foreach(var p in candidates)p.Waiting=true;
            if((h.Unrepaired>=2||h.Population>h.Capacity)&&candidates.FirstOrDefault() is {} chosen)
            {
                int refuge=h.Sites[3] is {Active:true,Food:>=2}&&h.Water?3:0;
                BookHaven(h,1,refuge,HavenTrip.Evacuate,chosen.Id);
            }
            return;
        }
        if(h.Supply&&h.SpareSupply&&h.Cooperation&&h.Level>=5&&h.Cycle%8==0&&h.Sites[2].Active&&h.OnDuty>=2)
        {
            var employee=h.Roster.FirstOrDefault(p=>p.Location==1&&p.OnDuty&&p.Id!=h.Founder&&p.Id!=h.Grandchild);
            if(employee!=null)BookHaven(h,1,2,HavenTrip.Commute,employee.Id);
        }
    }

    private void SupplyHaven(HavenProgram h)
    {
        var home=h.Sites[0];var ring=h.Sites[1];
        if(h.Cycle<3)return;
        int needFood=0,needParts=0;
        foreach(var site in h.Sites.Skip(1))
        {
            if(!site.Active)continue;
            int target=site.Id==1?Math.Max(5,site.Population*2):5;
            int spares=site.Id==1?4+Math.Min(3,h.Unrepaired):2;
            site.NeedFood=Math.Max(0,target-FreeFood(h,site)-h.Current.Where(t=>t.To==site.Id).Sum(t=>t.Food));
            site.NeedParts=Math.Max(0,spares-FreeParts(h,site)-h.Current.Where(t=>t.To==site.Id).Sum(t=>t.Parts));
            needFood+=site.NeedFood;needParts+=site.NeedParts;
        }
        needFood=Math.Max(0,needFood-Math.Max(0,FreeFood(h,ring)-Math.Max(5,ring.Population*2)));
        needParts=Math.Max(0,needParts-Math.Max(0,FreeParts(h,ring)-4));
        if(!h.Supply||!h.SpareSupply)DeclineHavenShipment(h,needParts);
        // Food aid can still travel during a parts embargo. New regular
        // imports under a restored treaty wait for ratification.
        if(h.Supply&&(h.Cooperation||!h.SpareSupply)&&FreeHavenShip(h,0)!=null&&!h.Current.Any(t=>t.Type==HavenTrip.Freight&&t.From==0))
        {
            int food=Math.Clamp(needFood-h.Current.Where(t=>t.To==1&&t.Type!=HavenTrip.Freight).Sum(t=>t.Food),0,6);
            int parts=h.SpareSupply?Math.Min(6,needParts):0;
            if(food>0||parts>0)
            {
                StockHaven(h,Math.Max(0,food-FreeFood(h,home)),Math.Max(0,parts-FreeParts(h,home)));
                food=Math.Min(food,FreeFood(h,home));parts=Math.Min(parts,FreeParts(h,home));
                if(food+parts>0)BookHaven(h,0,1,HavenTrip.Freight,0,food,parts);
            }
        }
        // One interplanetary cargo license shared by both sites. Queued
        // demand ages, so the same destination cannot win every tie.
        foreach(var s in h.Sites.Skip(2).Where(s=>s.Active).OrderByDescending(s=>s.Waiting)
            .ThenByDescending(s=>s.NeedFood).ThenBy(s=>s.Id))
        {
            if(s.NeedFood+s.NeedParts==0)continue;
            if(h.Current.Any(t=>t.To==s.Id&&t.Type==HavenTrip.Freight))continue;
            int available=Math.Max(0,FreeFood(h,ring)-Math.Max(1,ring.Population));
            int food=Math.Min(3,Math.Min(available,s.NeedFood));
            int parts=h.SpareSupply?Math.Min(s.NeedParts,Math.Max(0,FreeParts(h,ring)-2)):0;
            bool busy=h.Current.Any(t=>t.Type==HavenTrip.Freight&&t.From==1)||FreeHavenShip(h,1)==null;
            HavenFlight? order=!busy&&h.Supply&&food+parts>0?BookHaven(h,1,s.Id,HavenTrip.Freight,0,food,parts):null;
            string why=order!=null?"分配剩余运力":!h.Supply?"母港停航，消耗库存":busy?"共用航线，候补下一班":"仓储不足，改用本地货源";
            if(order==null)s.Waiting++;
            h.Orders.Add(new(Seconds,s.Id,s.NeedFood,s.NeedParts,available,(1+h.Freight)*(s.Id==2?2:4),order?.Id??0,why));
        }

    }
}
