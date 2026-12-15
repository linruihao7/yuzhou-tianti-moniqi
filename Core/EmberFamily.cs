namespace Cosmos.Core;

public sealed partial class World
{
    private void FoundEmberDock(EmberProgram p,FrontierPlace city)
    {
        var dock=p.Dock;
        // Register sixteen existing, previously untracked seats. The root
        // population loses those exact seats, not the later ship manifest.
        ChangeResidents(city.Id,-16);
        for(int i=0;i<16;i++)
        {
            var r=AddPerson(city,checked(_nextEmployeeId++),18+StyleOf(Seed,i,17,9),-1,-1);
            r=Remember(r with{Home=0,LastMove=ElapsedYears});
            var a=new EmberPerson(r,Seconds-(ElapsedYears-r.Born)*YearSeconds,EmberPlace.Home){Location=EmberPlace.Dock};
            p.Roster.Add(a);p.Living.Add(a);p.Departures++;
            p.Moves.Add(new(Seconds,-1,(int)EmberPlace.Dock,a.Id,0,"从母港名册调入码头公社"));
            Memo(r,"EmberDock","离开地表班组，参加重光码头建设",at:Seconds);
        }
        p.Pioneer=p.Roster[0].Id;dock.Family=p.Roster[0].Family;
        dock.Built=Seconds;dock.Batch=++_weatherBatch;dock.Charge=6;dock.Pressure=100;
        dock.Operator=p.CharterOffice;
        p.Tenure.Add(new(Seconds,dock.Id,p.Owner,dock.Operator,"母港交付，码头公社自治"));
        p.Stock-=4;p.DockCost=4;p.TotalFood=6;
        p.Depot.Add(new(dock.Batch,Seconds,p.Owner,p.Source,4,"码头",dock.Id,0));
        EmberNote(p,"Dock",$"{p.Roster[0].Name}与另十五人组建码头公社，母港实迁十六人，转交六份口粮。",dock.Id,person:p.Pioneer);
    }
    private void BoardEmber(EmberProgram p,EmberFlight t)
    {
        var group=t.Kind switch
        {
            EmberTrip.Ark=>p.Roster.Where(a=>a.Alive&&a.Location==EmberPlace.Dock&&a.Age(Seconds) is >=18 and <=42)
                .OrderByDescending(a=>a.Id==p.Pioneer).Take(8),
            EmberTrip.Evacuate=>p.Roster.Where(a=>a.Alive&&a.Location==EmberPlace.Dock),
            _=>p.Roster.Where(a=>a.Alive&&a.Location==EmberPlace.Colony&&a.Generation>1&&a.Age(Seconds) is >=18 and <45)
                .OrderByDescending(a=>a.Family==p.Dock.Family).ThenByDescending(a=>a.Generation).Take(2)
        };
        foreach(var a in group.ToArray())
        {
            ChangeEmberPlace(p,a,t.Kind==EmberTrip.Return?EmberPlace.Return:EmberPlace.Ark,t.Id,"凭名册登船");
            t.Passengers++;
        }
        t.Crew=t.Passengers;
        if(t.Passengers==0)return;
        if(t.Kind==EmberTrip.Ark)
        {
            p.Food-=12;p.ArkFood=t.Food=12;p.ArkParts=10;
        }
        if(t.Kind==EmberTrip.Return)p.Returnee=p.Roster.First(a=>a.Ticket==t.Id).Id;
    }
    private void ChangeEmberPlace(EmberProgram p,EmberPerson a,EmberPlace place,int flight,string reason)
    {
        p.Moves.Add(new(Seconds,(int)a.Location,(int)place,a.Id,flight,reason));
        a.LastLocation=a.Location;a.Location=place;a.Ticket=place is EmberPlace.Ark or EmberPlace.Return?flight:0;
        Memo(Person(a.Id)!,"EmberMove",reason+" · 航次 "+flight,at:Seconds);
    }
    private void MoveEmberPassengers(EmberProgram p,EmberFlight t,EmberPlace place,string reason)
    {
        foreach(var a in p.Roster.Where(a=>a.Alive&&a.Ticket==t.Id))
        {
            ChangeEmberPlace(p,a,place,t.Id,reason);t.DeliveredPeople++;
        }
        if(t.Crew!=t.DeliveredPeople)throw new InvalidOperationException("方舟乘员与船票不一致。");
        t.Crew=0;
    }
    private void LandEmber(EmberProgram p,EmberFlight t)
    {
        if(t.Kind==EmberTrip.Ark)
        {
            if(p.Founded>0||t.Crew==0)throw new InvalidOperationException("方舟没有有效建城名册。");
            p.Founded=Seconds;p.ColonyFirstOre=p.ColonyOre=3400+StyleOf(Seed,p.Destination.Region,712,240);
            p.ColonyFood+=p.ArkFood;p.ArkFood=t.Food=0;p.ArkParts=0;
            p.Destination=p.Destination with{Town=p.ColonyOffice};
            EmberNote(p,"Founded",$"流萤 · {p.DestinationName}新港登记 {t.Crew} 人，保留原船票和祖籍。",p.ColonyOffice,t.Id,p.Heir);
            if(p.Blackout)
            {
                p.Blackout=false;p.Offline=Seconds;p.Signal=false;p.NextContact=Seconds+49*YearSeconds;
                EmberNote(p,"Offline","按预约关闭接收端四十九年。两端独立管账，已发送的信件仍会抵达。");
            }
            SendEmber(p,EmberPost.News,1,0,"殖地已经落成，申请恢复物资交换。");
            SendEmber(p,EmberPost.Order,0,1,"原港要求将新港改作转运仓，限三年核准。");
        }
        if(t.Kind==EmberTrip.Evacuate)p.LaterHousing=t.Delivered*5;
        p.ColonyStock+=t.Delivered;
        MoveEmberPassengers(p,t,EmberPlace.Colony,"抵达流萤，登记本地常住人口");
    }
    private void EmberDeath(EmberProgram p,EmberPerson a,string cause)
    {
        var resident=Remember(Person(a.Id)! with{Died=ElapsedYears,Kind=-1,Position=-1});_closedPeople++;
        a.Died=Seconds;p.Deaths++;int ticket=a.Ticket;
        p.Living.Remove(a);p.Gone.Add(a);
        if(ticket!=0){var t=p.Trips[ticket-1];t.Crew--;t.Deaths++;}
        p.Moves.Add(new(Seconds,(int)a.Location,(int)EmberPlace.Lost,a.Id,ticket,cause));
        a.LastLocation=a.Location;a.Location=EmberPlace.Lost;a.Ticket=0;
        Memo(resident,"Death",cause,at:Seconds);
        EmberNote(p,"Death",$"{a.Name}离世，{cause}。第 {a.Generation} 代，保留家谱。",flight:ticket,person:a.Id);
    }
    private void GrowEmber(EmberProgram p,EmberPlace place,int cap,int ticket=0)
    {
        // An ageing population can add bunks within existing families.
        // A full census without any young people must not ban replacement births.
        int occupants=p.Count(place);
        if(occupants>=cap&&(place!=EmberPlace.Colony||occupants>=cap+8||
           p.Living.Count(a=>a.Location==place&&a.Age(Seconds)<18)>=cap/4)||ResolvePort(p.Source) is not {} origin)return;
        var adults=p.Living.Where(a=>a.Location==place&&a.Ticket==ticket&&a.Children<4&&
                a.Age(Seconds) is >=21 and <=44&&(a.LastBirth==0||Seconds-a.LastBirth>=3*YearSeconds))
            .OrderBy(a=>a.Children).ThenByDescending(a=>a.Age(Seconds)).ThenBy(a=>a.Id).ToArray();
        if(adults.Length<2)return;
        var pair=(from x in adults from y in adults where x.Id!=y.Id&&x.Family!=y.Family&&
            (x.Father==0||x.Father!=y.Father)&&(x.Mother==0||x.Mother!=y.Mother)&&
            x.Mother!=y.Id&&x.Father!=y.Id&&y.Mother!=x.Id&&y.Father!=x.Id select (x,y)).FirstOrDefault();
        var (a,b)=pair;
        if(a==null||b==null)return;
        // Alternate between the parents' surnames, favouring the smaller local
        // family. Neither generation nor family is inferred from the camera.
        int membersA=p.Living.Count(x=>x.Alive&&x.Location==place&&x.Family==a.Family);
        int membersB=p.Living.Count(x=>x.Alive&&x.Location==place&&x.Family==b.Family);
        if(membersA>membersB||membersA==membersB&&(b.Family==p.Dock.Family||
            a.Family!=p.Dock.Family&&(p.Births&1)!=0))(a,b)=(b,a);
        int generation=Math.Max(a.Generation,b.Generation)+1;
        var newborn=AddPerson(origin,checked(_nextEmployeeId++),0,-1,-1,a.Family,generation,b.Id,a.Id);
        newborn=Remember(newborn with{Home=0});
        foreach(var parent in new[]{a,b})
        {
            var r=Person(parent.Id)!;
            parent.Children++;parent.LastBirth=Seconds;
            Remember(r with{Children=r.Children+1,LastChild=ElapsedYears});
            Memo(r,"Child","迎来"+newborn.Name,newborn.Id,Seconds);
        }
        var child=new EmberPerson(newborn,Seconds,place){Ticket=ticket};
        p.Roster.Add(child);p.Living.Add(child);p.Births++;
        if(ticket!=0){var t=p.Trips[ticket-1];t.Births++;t.Crew++;if(p.Heir==0)p.Heir=child.Id;}
        string site=place switch{EmberPlace.Ark=>"方舟",EmberPlace.Dock=>"码头公社",_=>"流萤新港"};
        Memo(newborn,"Birth","在"+site+"出生，祖籍沿用母港",a.Id,Seconds);
        EmberNote(p,"Birth",$"{site}迎来第 {generation} 代的{child.Name}，父母为{a.Name}和{b.Name}。",flight:ticket,person:child.Id);
    }
    private void FailEmberFlight(EmberProgram p,EmberFlight t,string cause)
    {
        foreach(var a in p.Roster.Where(a=>a.Alive&&a.Ticket==t.Id))EmberDeath(p,a,cause);
        t.Failed=Seconds;t.Leg=EmberLeg.Failed;t.Since=Seconds;t.Due=long.MaxValue;
        p.Traffic.Remove(t);
        EmberNote(p,"Lost",$"航次 {t.Id} 因{cause}停航，{t.Cargo} 份残料跟随船体，保留最后航迹。",t.Ship,t.Id);
    }
    private void OperateEmberArk(EmberProgram p,EmberFlight t)
    {
        if(t.Crew==0){FailEmberFlight(p,t,"最后一名乘员离世");return;}
        p.ArkWear++;
        if(p.ArkWear>=7)
        {
            p.Faults++;
            if(!p.Recycling||p.ArkParts==0||t.Cargo==0){FailEmberFlight(p,t,"再生舱无法修复");return;}
            p.ArkParts--;t.Cargo--;t.Used++;p.CargoUsed++;p.ArkWear=0;
            EmberNote(p,"Fault",$"方舟过滤器故障，领用一份备件，余 {p.ArkParts} 份。",t.Ship,t.Id);
        }
        int need=(t.Crew+3)/4;
        int harvest=p.Recycling&&t.Crew>=2?Math.Min(6,need+1):0;
        t.Produced+=harvest;t.Food+=harvest;p.TotalFood+=harvest;
        int used=Math.Min(need,t.Food);t.Food-=used;t.Consumed+=used;p.Consumed+=used;
        p.ArkFood=t.Food;
        if(used<need){FailEmberFlight(p,t,"船内断粮");return;}
        if(t.Food>=4)GrowEmber(p,EmberPlace.Ark,19,t.Id);
    }
    private void SettleEmber(EmberProgram p)
    {
        int year=p.YearsElapsed+1;
        if(p.Stress||p.Dock.Built==0)
        {
            p.Books.Add(new(year,Seconds,p.Light,p.Shade,0,p.Panels.Count,p.Online,p.Output,0,0,0,0,0,p.Ore,p.Received,p.Reason));
            return;
        }
        // A game-year ageing curve for the existing star. Public light
        // controls remain independently reversible and affect actual output.
        int light=Math.Max(970,1000-Math.Max(0,year-20)/3);
        if(light!=p.Light)
        {
            if(Lake is {} l)AccrueLake(l);
            p.Light=light;RefreshCold();InvalidateIndustry();
            if(Lake is {} lake)RefreshLake(lake);
        }
        if(p.Sunset&&Seconds-p.Dock.Built>=27*YearSeconds&&p.Interrupted==0)
        {
            p.Sunset=false;p.Maintenance=false;p.Interrupted=Seconds;
            EmberNote(p,"Sunset","停修预约生效，失效板架不再自动更换。");
        }
        foreach(var a in p.Living.Where(a=>a.Age(Seconds)>=a.Lifetime).ToArray())EmberDeath(p,a,"寿终");
        if(p.Ark is {Active:true,Departed:>0} ark)OperateEmberArk(p,ark);
        OperateEmberHome(p,year);
        if(p.Founded!=0)OperateEmberColony(p,year);
        foreach(var relay in p.Relays)
        {
            if(!relay.Online)continue;
            if(relay.System==1&&p.Colony>0)relay.Charge=Math.Min(155,relay.Charge+1);
            else if(--relay.Charge==0)
            {
                relay.Dark=Seconds;EmberNote(p,"RelayDark",$"第 {relay.System+1} 星系无人中继耗尽储能。",relay.Id);
            }
        }
        p.Books.Add(new(year,Seconds,p.Light,p.Shade,p.Harvest,p.Panels.Count,p.Online,p.Output,p.Home,p.Travellers,
            p.Colony,p.Births,p.Deaths,p.Ore,p.Received,p.Reason));
    }
    private void OperateEmberHome(EmberProgram p,int year)
    {
        var d=p.Dock;
        int before=p.Births,need=(p.Home+3)/4;
        p.Harvest=p.Home==0?0:Math.Min(12,Math.Max(0,(need+3)*(p.Light-p.Shade)/1000)+Math.Min(2,p.Output/3000));
        p.TotalFood+=p.Harvest;p.Food+=p.Harvest;
        int used=Math.Min(need,p.Food);p.Food-=used;p.Consumed+=used;
        if(p.Extinct==0)
        {
            if(p.Maintenance&&p.Stock-p.Reserved>0)d.Wear=Math.Max(0,d.Wear-1);
            else d.Wear++;
            if(p.Home>0&&p.Food>=8&&p.Evacuation==0)GrowEmber(p,EmberPlace.Dock,25);
            if(p.Evacuation==0&&d.Wear>=78&&p.Light<=975&&p.Home>0)
            {
                p.Evacuation=Seconds;
                EmberNote(p,"Evacuate",$"光度只余 {p.Light}‰，码头失修 {d.Wear} 年。议会提议按已签协议撤往流萤。",d.Id);
            }
            if(p.Home==0)CloseEmberCommune(p);
        }
        else if(d.Dark==0)
        {
            d.Wear++;d.Charge=Math.Max(0,d.Charge-1);d.Pressure=Math.Max(0,d.Pressure-18);
            if(d.Charge==0)
            {
                d.Dark=Seconds;d.Pressure=0;p.Output=0;
                EmberNote(p,"Dark","最后一格蓄电耗尽，船坞停转失压，舱段与铭牌留在原位。",d.Id);
            }
        }
        string choice=p.Extinct!=0?"原公社已撤空":p.Evacuation!=0?"等待撤离船":p.Maintenance?"续供船坞":"封存检修线";
        p.Records.Add(new(Seconds,year,0,p.Home,p.Births-before,p.Roster.Count(a=>a.Died==Seconds&&a.LastLocation==EmberPlace.Dock),
            p.Food,p.Harvest,used,p.Stock,p.Extracted-p.LastExtraction,p.Signal,choice));
        p.LastExtraction=p.Extracted;
    }
    private void OperateEmberColony(EmberProgram p,int year)
    {
        int before=p.Births,work=p.Living.Count(a=>a.Location==EmberPlace.Colony&&a.Age(Seconds) is >=16 and <66);
        int need=(p.Colony+3)/4;
        int food=need==0?0:Math.Max(0,Math.Min(128-p.ColonyFood,Math.Min(need+2,work+2)));
        int mined=Math.Min(p.ColonyOre,Math.Min(work/2,Math.Max(0,64-p.ColonyStock)));
        p.ColonyStock+=mined;p.ColonyOre-=mined;p.ColonyMined+=mined;
        p.ColonyFood+=food;p.TotalFood+=food;p.ColonyHarvest+=food;
        int used=Math.Min(p.ColonyFood,need);
        p.ColonyFood-=used;p.Consumed+=used;
        if(p.ColonyFood>=6&&work>=2)GrowEmber(p,EmberPlace.Colony,p.LandingCapacity);
        string choice=p.Colony==0?"聚落空置":p.ColonyFood<18?"优先扩建农场":mined>0?"当地开矿":"轮休与保养";
        p.Records.Add(new(Seconds,year,1,p.Colony,p.Births-before,p.Roster.Count(a=>a.Died==Seconds&&a.LastLocation==EmberPlace.Colony),p.ColonyFood,food,used,p.ColonyStock,mined,p.Signal,choice));
    }
    private void CloseEmberCommune(EmberProgram p)
    {
        if(p.Extinct>0)return;
        SendEmber(p,EmberPost.Farewell,0,1,"公社撤空。请按旧图纸寻找母港，先调查，再决定去留。");
        p.Extinct=Seconds;p.Review=p.NextWorks=long.MaxValue;p.Decision=4;
        p.Tenure.Add(new(Seconds,p.Dock.Id,p.Dock.Operator,-1,"公社撤空，转入蓄电值守"));p.Dock.Operator=-1;
        EmberNote(p,"Extinct","码头公社最后一名居民离开。末封信、撤离船和自动设备按各自时钟继续。",p.Dock.Id);
    }
    private void InspectEmberDock(EmberProgram p)
    {
        var d=p.Dock;
        p.NextRuin=long.MaxValue;
        if(d.Found==0||d.Approached==0||d.Scrapped>0||d.Relit>0||d.Protected>0)return;
        if(d.Surveyed==0)
        {
            d.Surveyed=Seconds;p.NextRuin=Seconds+60*DaySeconds;
            EmberNote(p,"Surveyed",$"确认重光码头 {d.Id}，核对出建造家庭 {d.Family}。六十天内议定保护、拆解或修复。",d.Id,person:p.Returnee);
            return;
        }
        if(p.Settled==0){EmberNote(p,"Unclaimed","勘察队已无人值守，旧址原样保留。",d.Id);return;}
        int decision=p.Legacy==0?p.ReturnedCargo>=6?3:1:p.Legacy;
        string reason;
        if(decision==3&&p.ReturnedCargo>=6&&d.Dark!=0)
        {
            p.ReturnedCargo-=6;p.DockCost+=6;d.Relit=Seconds;d.Charge=6;d.Pressure=100;
            reason="返乡者投入六份新料，密封舱重新加压，码头复明。";
        }
        else if(decision==2)
        {
            d.Scrapped=Seconds;p.Salvage=Math.Min(3,p.DockCost);
            p.ReturnedCargo+=p.Salvage;p.Waste+=p.DockCost-p.Salvage;p.DockCost=0;
            reason=$"拆下码头，回收 {p.Salvage} 份残料。原编号封存，不再取材。";
        }
        else
        {
            d.Protected=Seconds;
            reason=decision==3?"材料不足或仍在运行，改为保护。":"原样保留船坞，划定保护区。";
        }
        p.Tenure.Add(new(Seconds,d.Id,d.Operator,p.ColonyOffice,reason));d.Operator=p.ColonyOffice;
        EmberNote(p,d.Relit!=0?"Relit":d.Scrapped!=0?"Scrap":"Protect",reason,d.Id,person:p.Returnee);
    }
}
