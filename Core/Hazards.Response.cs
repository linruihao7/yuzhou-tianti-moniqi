namespace Cosmos.Core;

public sealed partial class World
{
    private Crisis StartRescue(FrontierPlace p,Danger kind,bool guarded,int force)
    {
        FreezeWork();
        int precaution=guarded?8:Math.Clamp((force-42)/2,17,29);
        int people=Math.Max(1,Math.Min(p.Population,precaution*p.Population/100));
        int helpers=Math.Min(guarded?4:8,FreeHands(p.Id));
        if(HasService(p.CivId,p.RegionId,PathKind.Mind,0))
        {
            helpers=Math.Min(helpers+4,FreeHands(p.Id));
            PathNote(p,"搜救","值守者汇集呼救，派出 "+helpers+" 人搜救",SchoolAt(p.Id)!.Mentor);
        }
        var c=new Crisis
        {
            Id=_incidents.Count+1,Place=p.Id,Office=p.CivId,Planet=p.PlanetId,Region=p.RegionId,
            Kind=kind,Start=Seconds,Protected=guarded,Incident=1+_hitCount.GetValueOrDefault(p.Id),
            Evacuated=people,People=people,Rescuers=helpers,Response=Response.Leaving,Force=force,
            StageAt=Seconds,StageEnd=Seconds+(helpers>=4?12:24)*DaySeconds,LastClock=Seconds
        };
        _hitCount[p.Id]=c.Incident;_lastHazardYear[p.Id]=Year;
        _incidents.Add(c);_rescues[p.Id]=c;
        InvalidateIndustry();
        LogRescue(c,Crisis.Label(kind),people,0,guarded?"外围受灾，防护线内居民留守":"旧街受威胁，向高地转移");
        return c;
    }

    private void CountService(Crisis c)
    {
        int days=checked((int)((Seconds-c.LastClock)/DaySeconds));
        c.WorkDays+=days*c.Rescuers;
        if(c.Response==Response.Building)c.Construction+=days*c.Rescuers;
        c.LastClock=Seconds;
    }

    private void ChangeRefuge(Crisis c)
    {
        CountService(c);
        c.StageAt=Seconds;c.StageEnd=0;
        switch(c.Response)
        {
            case Response.Leaving:
                c.Response=Response.Safe;
                LogRescue(c,"安置",c.People,0,"抵达临时营地，仍属原聚落人口");
                DispatchRelief(c);
                break;
            case Response.Building:
                c.Repaired=c.Homes;
                if(c.Action is Adaptation.Levee or Adaptation.Firebreak)
                    _shields[c.Place]=new(c.Place,c.Kind,c.Paid,c.Rescuers,c.Clear,Seconds,true);
                c.Response=Response.Returning;c.StageEnd=Seconds+12*DaySeconds;
                LogRescue(c,"返家",c.People,c.Paid,Crisis.Name(c.Action)+"完工，沿原路回家");
                break;
            case Response.Returning:
                EndRefuge(c,false);
                break;
        }
    }

    private void EndRefuge(Crisis c,bool moved)
    {
        if(!c.Active)return;
        if(!Geological && Seconds<SocialEpoch+Year*YearSeconds-1)FreezeWork();
        if(c.InTransit>0)ReturnSupplies(c);
        if(c.CampFood>0)
        {
            int amount=c.CampFood;
            int home=TradePlace(c.Place) is {Active:true}?c.Place:Seat(c.Office)?.Id??c.Place;
            MoveGoods(home,Goods.Rations,amount,"营地余粮退库");c.SentBack+=amount;
        }
        c.ClosedMask=0;c.Rescuers=0;c.People=0;
        c.Response=moved?Response.Resettled:Response.Reopened;
        c.Finish=Seconds;c.StageAt=Seconds;c.StageEnd=0;
        LogRescue(c,moved?"另择新居":"恢复生活",moved?c.Displaced:c.Evacuated,c.SentBack,
            moved?"人口按最后一次安置去向入账":"救援班组返回原岗，余粮入库");
        InvalidateIndustry();
    }

    // A paid order cannot share the food or driver of a relief shipment.
    // Use the relief route, separate from regular trade on the lower streets.
    private bool HelpReachable(FrontierPlace origin,Crisis c)=>
        origin.Active && origin.PlanetId==c.Planet && origin.Id!=c.Place && origin.RegionId!=c.Region &&
        CanPass(origin.CivId,c.Office) && !PassageClosed(origin.CivId,origin.RegionId,3) &&
        !PassageClosed(c.Office,c.Region,3) && !RoadClosed(origin.CivId,origin.RegionId,4);

    private void DispatchRelief(Crisis c)
    {
        if(c.Supplied>0 || c.Response!=Response.Safe || c.Clear>0)return;
        foreach(var donor in _places.Where(p=>HelpReachable(p,c))
            .OrderByDescending(p=>Regions(c.Planet)[c.Region].Neighbors.Contains(p.RegionId)).ThenBy(p=>p.Id))
        {
            if(!_depots.TryGetValue(donor.Id,out var d) || d.Rations<1 || FreeHands(donor.Id)<1)continue;
            int amount=Math.Min(d.Rations,Math.Clamp(2+c.People/32,3,12));
            // Reserve the driver before the trade market can accept another job.
            MoveGoods(donor.Id,Goods.Rations,-amount,"邻镇救援发车");
            c.Supplied=c.InTransit=amount;c.Donor=donor.Id;
            c.AidStart=Seconds;c.AidEnd=Seconds+(Regions(c.Planet)[c.Region].Neighbors.Contains(donor.RegionId)?24:42)*DaySeconds;
            LogRescue(c,"救援出发",1,amount,Regions(c.Planet)[donor.RegionId].Name+"调出仓中口粮");
            return;
        }
    }
    private void CheckReliefRoads()
    {
        if(!HasHazards)return;
        foreach(var c in _rescues.Values)
        {
            if(!c.Active || c.InTransit<1)continue;
            var donor=_places[c.Donor-1];
            if(!donor.Active){ReturnSupplies(c);continue;}
            if(!HelpReachable(donor,c))
            {
                if(c.StoppedAt!=0)continue;
                c.StoppedAt=Seconds;
                LogRescue(c,"救援受阻",1,c.InTransit,"司机持货等待，货未入营");
            }
            else if(c.StoppedAt>0)
            {
                long delay=Seconds-c.StoppedAt;
                c.AidDelay+=delay;c.AidEnd+=delay;c.StoppedAt=0;
                LogRescue(c,"救援继续",1,c.InTransit,"道路恢复，沿原路继续");
            }
        }
    }
    private void ReceiveRelief(Crisis c)
    {
        if(!HelpReachable(_places[c.Donor-1],c)){CheckReliefRoads();return;}
        c.Received+=c.InTransit;c.InTransit=0;
        LogRescue(c,"口粮到营",c.People,c.Received,"营地签收，司机归队");
    }
    private void ReturnSupplies(Crisis c)
    {
        var donor=_places[c.Donor-1];
        var target=donor.Active?donor.Id:Seat(donor.CivId)?.Id??donor.Id;
        MoveGoods(target,Goods.Rations,c.InTransit,"救援余货退回");
        c.Returned+=c.InTransit;c.InTransit=0;c.StoppedAt=0;
        LogRescue(c,"救援退回",1,c.Returned,"撤营或供给点迁移，原物退回");
    }

    private void RunRecovery(Crisis c)
    {
        CountService(c);
        if(c.Response!=Response.Safe)return;
        if(c.Rescuers==0)c.Rescuers=Math.Min(4,FreeHands(c.Place));
        DispatchRelief(c);
        if(c.Waiting>0 && Industry(c.Office,c.Region,6) is {Closed:false} clinic &&
            clinic.Workers.FirstOrDefault(w=>!w.Sick && !w.Driver) is {} medic &&
            LocalWorks(_places[c.Place-1])?.Sites[6] is {} service && service.First<=Seconds)
        {
            // A clinic shift needs real supplies. One kit can treat four
            // people, freeing the infirmary once the last patient recovers.
            int remaining=c.TreatmentKits*4-c.Treated;
            if(remaining==0 && Capital(c.Office)>0)
            {
                TakeSupplies(c.Office,c.Place,1,"临时诊疗用品",Seconds);
                PublishCapital(c.Office);c.TreatmentKits++;remaining=4;
            }
            int treated=Math.Min(c.Waiting,Math.Min(remaining,Math.Max(1,service.Hands-service.Ill)));
            if(treated>0)
            {
                c.Physician=medic.Id;c.Treated+=treated;
                LogRescue(c,"巡诊",treated,c.TreatmentKits,medic.Name+"到营地照护伤病居民");
            }
        }
        if(c.CampFood>0)
        {
            c.Eaten++;
            LogRescue(c,"营地供餐",c.People,1,"使用邻镇送来的口粮");
        }
        else if(c.Clear==0)c.FoodGap++;
        if(c.Clear==0 || c.Action==Adaptation.Move)return;
        int wealth=Capital(c.Office);
        bool repeat=c.Incident>=2 && (!c.Protected || c.Breached);
        bool failed=Seconds-c.Clear>=144*DaySeconds;
        if(repeat || failed)
        {
            c.Action=Adaptation.Move;
            LogRescue(c,"申请迁址",c.People,0,repeat?"两次受灾后，寻找风险较低的邻区":"原址材料不足，考虑另择新居");
            return;
        }
        // Keep three local units in reserve. A poor town can still repair
        // its homes and reconsider relocation after another season.
        int repair=Math.Max(1,(c.Homes+3)/4);
        bool upgrade=(!c.Protected || c.Breached) && wealth>=repair+9 && c.Homes>=4;
        int units=repair+(upgrade?6:0);
        if(wealth<units || c.Rescuers==0)return;
        c.Action=upgrade?(c.Kind==Danger.Flood?Adaptation.Levee:Adaptation.Firebreak):Adaptation.Repair;
        TakeSupplies(c.Office,c.Place,units,Crisis.Name(c.Action),Seconds);
        PublishCapital(c.Office);c.Paid=units;
        c.Response=Response.Building;c.StageAt=Seconds;
        c.StageEnd=Seconds+(24+12*((units*2+c.Rescuers-1)/c.Rescuers))*DaySeconds;
        LogRescue(c,"复建",c.Rescuers,units,Crisis.Name(c.Action)+"，物资已从仓库扣除");
    }
    private void ProposeResettlement(List<Account> accounts,Climate[][] climates,int[][] spaces)
    {
        foreach(var a in accounts)
        {
            if(Place(a.CivId,a.RegionId) is not {} p || CrisisAt(p.Id) is not {Active:true} c)continue;
            if(c.Action!=Adaptation.Move)
            {
                if(c.People>0 && a.Target>=0)
                {
                    // Sheltered residents cannot simultaneously join a regular
                    // migration. Unaffected households can move as before.
                    a.Request=Math.Min(a.Request,Math.Max(0,a.Population-a.Deaths-c.People));
                    if(a.Request==0){a.Target=-1;(a.Choice,a.Alternative)=(a.Alternative,a.Choice);}
                }
                continue;
            }
            int target=Regions(a.PlanetId)[a.RegionId].Neighbors
                .Where(i=>climates[a.PlanetId][i].Habitable && !climates[a.PlanetId][i].Cold &&
                    spaces[a.PlanetId][i]>0 && _trails[a.CivId]?.Crew.Target!=i &&
                    !_rescues.Values.Any(r=>r.Active && r.Planet==a.PlanetId && r.Region==i))
                .OrderByDescending(i=>Math.Min(spaces[a.PlanetId][i],climates[a.PlanetId][i].Harvest*10))
                .ThenBy(i=>i).FirstOrDefault(-1);
            int request=Math.Min(c.People,Math.Min(a.Population-a.Deaths,a.Population*3/10));
            if(target<0 || request<=0)continue;
            a.Target=target;a.Request=request;
            a.Alternative=Option("Stay","修复旧街",true,"原址风险仍高，复建材料不足",.32,.2,.1,.7);
            a.Choice=Option("Migrate","异地安置",true,Regions(a.PlanetId)[target].Name+"有空位，避开旧灾区",.95,.8,1,.25);
        }
    }
    private void CloseHazardYear(YearReport report)
    {
        foreach(var c in _rescues.Values)
        {
            if(!c.Active)continue;
            var p=TradePlace(c.Place)!;
            var row=report.Rows.FirstOrDefault(r=>r.CivId==c.Office && r.RegionId==c.Region);
            if(c.Action==Adaptation.Move && row is {Outgoing:>0})
            {
                c.Destination=row.TargetId;
                int n=Math.Min(c.People,row.Outgoing);
                c.Displaced+=n;c.People-=n;
                LogRescue(c,"安置入城",n,0,Regions(c.Planet)[row.TargetId].Name+"按接纳名额实际入城");
            }
            if(!p.Active || c.People==0){EndRefuge(c,true);continue;}
            c.People=Math.Min(c.People,p.Population);
            if(p.CivId!=c.Office)c.Office=p.CivId;
        }
        foreach(int id in _shields.Keys.Where(i=>!_places[i-1].Active).ToArray())_shields.Remove(id);
        CheckReliefRoads();
    }
}
