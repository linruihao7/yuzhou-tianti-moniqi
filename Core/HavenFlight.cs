namespace Cosmos.Core;

public sealed partial class World
{
    // The home depot is separate from spendable surface stock. Reservations
    // stay in the depot until loading. Never import this year's relief grain.
    private void StockHaven(HavenProgram h,int food,int parts)
    {
        if(ResolvePort(h.Source) is not {Active:true} city||city.CivId!=h.Owner||
            Inventory(city.Id) is not {} store||PassageClosed(city.CivId,city.RegionId,4)||
            !GroundStationReady(city)||FrozenEra(city.CivId))return;
        int count=Math.Min(food,Math.Max(0,city.Stock-_received[city.CivId,city.RegionId]-Math.Max(1,city.Population/200)));
        int material=Math.Min(parts,store.Available);
        if(count>0)MoveGoods(city.Id,Goods.Grain,-count,"旋城专仓备粮");
        if(count<food&&store.Rations>2)
        {
            int extra=Math.Min(food-count,store.Rations-2);
            MoveGoods(city.Id,Goods.Rations,-extra,"旋城专仓替代口粮");count+=extra;
        }
        int remaining=material;
        foreach(var item in new[]{Goods.Carry,Goods.Boards,Goods.Tools})
        {
            int amount=Math.Min(store.Amount(item),remaining);
            if(amount>0)MoveGoods(city.Id,item,-amount,"旋城专仓备件");
            remaining-=amount;
        }
        if(material>0)PublishCapital(city.CivId);
        h.ImportedFood+=count;h.ImportedParts+=material;
        h.Sites[0].Food+=count;h.Sites[0].Parts+=material;
    }

    private static HavenCarrier? FreeHavenShip(HavenProgram h,int port)=>h.Fleet.FirstOrDefault(c=>c.Port==port&&c.Flight==0);
    private static int FreeFood(HavenProgram h,HavenSite s)=>s.Food-h.Current.Where(t=>t.From==s.Id&&t.Leg==HavenLeg.Reserved).Sum(t=>t.Food);
    private static int FreeParts(HavenProgram h,HavenSite s)=>s.Parts-h.Current.Where(t=>t.From==s.Id&&t.Leg==HavenLeg.Reserved).Sum(t=>t.Parts);
    private static IReadOnlyList<HavenLot> IssueHavenParts(HavenProgram h,int amount)
    {
        if(amount==0)return [];
        var used=new List<HavenLot>(2);
        while(amount>0)
        {
            var lot=h.Bin[0];
            int take=Math.Min(amount,lot.Units);
            used.Add(new(lot.Flight,take));
            if(take==lot.Units)h.Bin.RemoveAt(0);
            else h.Bin[0]=lot with{Units=lot.Units-take};
            amount-=take;
        }
        return used.AsReadOnly();
    }
    private static void InvestHaven(HavenProgram h,HavenSite site,int amount)
    {
        if(amount<0||amount>FreeParts(h,site))throw new InvalidOperationException("挪用了已预约的安装材料。");
        site.Parts-=amount;site.UsedParts+=amount;h.Installed+=amount;
    }
    private HavenFlight? BookHaven(HavenProgram h,int from,int to,HavenTrip type,int person=0,int food=0,int parts=0,HavenCarrier? carrier=null)
    {
        var site=h.Sites[from];
        var ship=carrier??FreeHavenShip(h,from);
        var traveler=h.Person(person);
        if(ship==null||ship.Port!=from||ship.Flight!=0||food<0||parts<0||FreeFood(h,site)<food||FreeParts(h,site)<parts||
            person!=0&&(traveler==null||traveler.Location!=from||h.Flight(traveler.Ticket) is {Active:true}))return null;
        int serial=++_weatherBatch;
        var order=new Manifest(ship.Vessel,h.Source,h.Owner,++ship.Sorties,serial,Seconds);
        int freight=(1+h.Freight)*(to==3||from==3?4:to==2||from==2?2:1);
        var ticket=new HavenFlight(h.Trips.Count+1,ship.Id,order,from,to,type,person,food,parts,freight);
        h.Trips.Add(ticket);h.Current.Add(ticket);ship.Flight=ticket.Id;
        if(traveler!=null)
        {
            traveler.Ticket=ticket.Id;
            HavenNote(h,"Ticket",$"{traveler.Name}领取 {ticket.Id} 号船票。{site.Name}到{h.Sites[to].Name}，接驳船 {ship.Id} 号。",person,ticket.Id,from);
        }
        return ticket;
    }
    // Link the first unfilled parts request to a real available vessel. The
    // embargo rejects the dispatch before reservation or loading. Its stated
    // quantity is the request, never received stock or a cargo in transit.
    private void DeclineHavenShipment(HavenProgram h,int need)
    {
        if(h.SuspendedFlight>0||need<=0||FreeHavenShip(h,0) is not {} ship)return;
        int serial=++_weatherBatch;
        var order=new Manifest(ship.Vessel,h.Source,h.Owner,++ship.Sorties,serial,Seconds);
        int parts=Math.Min(6,need);
        var t=new HavenFlight(h.Trips.Count+1,ship.Id,order,0,1,HavenTrip.Freight,0,0,parts,1+h.Freight);
        HavenLegAt(t,HavenLeg.Cancelled,0);h.Trips.Add(t);
        h.SuspendedFlight=t.Id;
        h.Orders.Add(new(Seconds,1,0,need,FreeFood(h,h.Sites[0]),t.Freight,t.Id,"零件停发，未占用库存"));
        HavenNote(h,"Cancel",$"航次 {t.Id} 未获放行。{t.Ship} 号船停在母港，所需 {parts} 份零件未装船。",trip:t.Id,site:0);
    }
    private void CancelHaven(HavenProgram h,HavenFlight t,string reason)
    {
        if(t.Departed!=0||!t.Active)throw new InvalidOperationException("不能撤回已离港的航次。");
        var s=h.Sites[t.From];
        if(t.Loaded)
        {
            s.Food+=t.Food;s.Parts+=t.Parts;
            if(t.From==1){h.Bin.InsertRange(0,t.Lots);t.Lots=[];}
        }
        t.Leg=HavenLeg.Cancelled;t.Since=Seconds;t.Due=long.MaxValue;
        h.Fleet[t.Ship-1].Flight=0;h.Current.Remove(t);
        HavenNote(h,"Cancel",$"航次 {t.Id} · "+reason,t.Person,t.Id,t.From);
    }
    private void HavenLegAt(HavenFlight t,HavenLeg next,int days)
    {
        t.Since=Seconds;t.Leg=next;t.Due=days<=0?long.MaxValue:Seconds+days*DaySeconds;
    }
    private void MoveHaven(HavenProgram h,HavenFlight t)
    {
        var source=h.Sites[t.From];var dest=h.Sites[t.To];var ship=h.Fleet[t.Ship-1];
        if(t.Leg is HavenLeg.Reserved or HavenLeg.Loading)
        {
            if(t.From==0&&(ResolvePort(h.Source) is not {Active:true} city||city.CivId!=h.Owner||
                t.Person>0&&(Person(t.Person) is not {Alive:true,Journey:0} p||p.Home!=city.Id)))
            {CancelHaven(h,t,"原港或乘员已迁出");return;}
            if(t.From==0&&(SolarStorm||PassageClosed(h.Owner,h.Source.Region,4)||!GroundStationReady(ResolvePort(h.Source)!)))
            {t.Due=Seconds+7*DaySeconds;return;}
        }
        switch(t.Leg)
        {
            case HavenLeg.Reserved:
                if(t.From==1)t.Lots=IssueHavenParts(h,t.Parts);
                source.Food-=t.Food;source.Parts-=t.Parts;
                if(source.Food<0||source.Parts<0)throw new InvalidOperationException("装货超过库存。");
                HavenLegAt(t,HavenLeg.Loading,1);break;
            case HavenLeg.Loading:
                t.Departed=Seconds;ship.Port=-1;LeaveHavenPort(h,t);
                HavenLegAt(t,HavenLeg.Cruise,t.To==3||t.From==3?42:t.To==2||t.From==2?8:3);break;
            case HavenLeg.Cruise:
                t.Queued=Seconds;HavenLegAt(t,HavenLeg.Queue,0);break;
            case HavenLeg.Approach:
                t.Locked=Seconds;HavenLegAt(t,HavenLeg.Locked,1);break;
            case HavenLeg.Locked:
                if(t.To==0&&ResolvePort(h.Source) is not {Active:true}){t.Due=Seconds+30*DaySeconds;return;}
                HavenLegAt(t,HavenLeg.Unload,1);break;
            case HavenLeg.Unload:
                if(t.Arrived!=0||t.Locked==0||t.Berth<0)throw new InvalidOperationException("航次重复交割或缺少泊位。");
                if(t.To==3&&HasLake&&Lake is {Region:{OldPort:false,NewPort:false}} lake)
                {
                    t.Due=Math.Max(Seconds+1,lake.RoadDue);return;
                }
                if(t.To==0&&ResolvePort(h.Source) is not {Active:true}){t.Due=Seconds+30*DaySeconds;return;}
                t.Arrived=Seconds;ship.Port=t.To;ship.Flight=0;
                HavenLegAt(t,HavenLeg.Arrived,0);h.Current.Remove(t);
                dest.Food+=t.Food;dest.Parts+=t.Parts;dest.Waiting=0;
                if(t.To==1&&t.Parts>0)h.Bin.Add(new(t.Id,t.Parts));
                ArriveHavenPort(h,t);
                if(!dest.Active&&dest.Parts>=2&&t.Person!=0)
                {
                    InvestHaven(h,dest,2);dest.Stores=1;
                    HavenNote(h,"Open",$"{dest.Name}签收 2 份设备，装好仓棚、气闸和作业台。",t.Person,t.Id,t.To);
                }
                if(t.Type==HavenTrip.Freight||t.Type==HavenTrip.Return&&t.Parts+t.Food>0)
                    HavenNote(h,"Delivery",$"航次 {t.Id} 在{dest.Name}交割粮 {t.Food}、备件 {t.Parts}，旧欠单未抹去。",0,t.Id,t.To);
                if(t.Type==HavenTrip.Commute)
                {
                    var commuter=h.Person(t.Person)!;
                    if(commuter.Home!=t.To)break;
                }
                if(t.Type!=HavenTrip.Return&&t.Type!=HavenTrip.Commute)
                {
                    // Tenders return to their origin. A return consignment
                    // takes only local surplus and is a distinct manifest.
                    int surplus=t.From==1&&t.To==3&&h.Supply?Math.Clamp(FreeFood(h,dest)-5,0,3):0;
                    int spare=t.From==1&&t.To==2&&h.SpareSupply&&h.Supply?Math.Clamp(FreeParts(h,dest)-3,0,3):0;
                    BookHaven(h,t.To,t.From,HavenTrip.Return,0,surplus,spare,ship);
                }
                break;
        }
    }

    private void AdmitHavenShips(HavenProgram h)
    {
        foreach(var t in h.Current.Where(t=>t.Leg==HavenLeg.Queue).OrderBy(t=>t.Queued).ThenBy(t=>t.Id))
        {
            int count=t.To==1?h.Berths:1;
            int berth=0;
            while(berth<count&&h.Current.Any(other=>other.To==t.To&&other.Berth==berth))berth++;
            if(berth>=count)continue;
            t.Berth=berth;HavenLegAt(t,HavenLeg.Approach,1);
        }
    }
}
