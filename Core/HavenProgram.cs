using System.Security.Cryptography;
using System.Text.Json;

namespace Cosmos.Core;

public sealed partial class World
{
    public static World HavenStory()
    {
        var w=new World(20261212,CivSettings.Partnership.Extend(15));
        for(int i=0;i<750&&!w.Geological&&w.Haven==null;i++)w.FinishYear();
        if(w.Haven==null)throw new InvalidOperationException(w.HavenReason);
        w.Paused=true;
        return w;
    }

    private object HavenSnapshot()=>new {Haven,HavenReason,NextHavenEvent};

    // Archive everything for validation, but hash immutable older history
    // once. A partly flown sortie and the open council remain in the digest.
    private byte[] _havenHash=new byte[32];
    private int _sealedHavenLog,_sealedHavenTrips,_sealedHavenChoices,_sealedHavenOrders,_sealedHavenBooks,_sealedHavenParts;
    private object OpenHavenRecords(HavenProgram h)=>new
    {
        Maintenance=h.Spent.Skip(_sealedHavenParts),Events=h.Log.Skip(_sealedHavenLog),Flights=h.Trips.Skip(_sealedHavenTrips),
        Choices=h.Council.Skip(_sealedHavenChoices),Orders=h.Orders.Skip(_sealedHavenOrders),Books=h.Books.Skip(_sealedHavenBooks)
    };
    private void WriteHaven(BinaryWriter w)
    {
        w.Write(HavenReason);w.Write(NextHavenEvent);
        if(Haven is not {} h)return;
        w.Write(_havenHash);
        w.Write(JsonSerializer.Serialize(new
        {
            h.Id,h.Owner,h.Style,h.Start,h.Founder,h.Mate,h.Child,h.Grandchild,h.Technician,h.Farmer,
            h.Established,h.Level,h.Supply,h.Life,h.Water,h.Freight,h.Representation,h.Signal,h.SpareSupply,h.Power,
            h.Prospect,h.Protection,h.Autonomous,h.Cooperation,h.ExpansionPaused,h.MaintenanceDue,h.Interruptions,h.Unrepaired,
            h.Departures,h.Returns,h.Births,h.Deaths,h.ImportedFood,h.ImportedParts,h.Repairs,h.Installed,h.SuspendedFlight,
            h.ReserveFood,h.ReserveParts,h.Generated,h.Draw,h.Battery,h.Curtailed,h.Route,h.Reason,h.Review,h.Cycle,
            h.Sites,h.Ships,h.People,h.Modules,h.Letters,h.Stock,Open=OpenHavenRecords(h)
        }));
    }
    private void CloseHavenYear(YearReport r)
    {
        if(Outpost is {} outpost)SealStationHistory(outpost);
        if(Haven is not {} h)
        {
            if(Forge is {Phase:ForgePhase.Complete})NextHavenEvent=r.EndSeconds;
            return;
        }
        // Close only finished flights. A later, faster ship can overtake an
        // earlier one, so keep the entire suffix from the first active trip.
        int closed=h.Active==0?h.Trips.Count:h.Current.Min(t=>t.Id)-1;
        using var stream=new MemoryStream();
        stream.Write(_havenHash);
        JsonSerializer.Serialize(stream,new
        {
            Maintenance=h.Spent.Skip(_sealedHavenParts),Events=h.Log.Skip(_sealedHavenLog),Flights=h.Trips.Skip(_sealedHavenTrips).Take(closed-_sealedHavenTrips),
            Choices=h.Council.Skip(_sealedHavenChoices),Orders=h.Orders.Skip(_sealedHavenOrders),Books=h.Books.Skip(_sealedHavenBooks)
        });
        _havenHash=SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length));
        _sealedHavenLog=h.Log.Count;_sealedHavenTrips=closed;_sealedHavenChoices=h.Council.Count;
        _sealedHavenOrders=h.Orders.Count;_sealedHavenBooks=h.Books.Count;_sealedHavenParts=h.Spent.Count;
        NextHavenEvent=Math.Min(NextHavenEvent,r.EndSeconds);
    }

    private void HavenNote(HavenProgram h,string kind,string text,int person=0,int trip=0,int site=1)
    {
        int prev=h.Log.Count;
        h.Log.Add(new(prev+1,prev,Seconds,site,person,trip,kind,text));
        h.Reason=HavenReason=text;
    }

    private static int HavenSetting(HavenProgram h,HavenControl control)=>control switch
    {
        HavenControl.Supply=>h.Supply?1:0,HavenControl.Life=>h.Life?1:0,HavenControl.Water=>h.Water?1:0,
        HavenControl.Freight=>h.Freight,HavenControl.Representation=>h.Representation?1:0,HavenControl.Signal=>h.Signal?1:0,
        HavenControl.Parts=>h.SpareSupply?1:0,HavenControl.Power=>h.Power?1:0,HavenControl.Prospect=>h.Prospect?1:0,
        HavenControl.Protection=>h.Protection?1:0,_=>throw new ArgumentOutOfRangeException(nameof(control))
    };

    public bool CanSetHaven(HavenControl control,int value)=>HasHaven&&SystemNumber==0&&Haven is {} h&&
        Enum.IsDefined(control)&&value>=0&&value<=(control==HavenControl.Freight?9:1)&&value!=HavenSetting(h,control);

    public WorldEvent SetHaven(HavenControl control,int value)
    {
        RequireRootTimeline();
        if(!CanSetHaven(control,value))throw new InvalidOperationException("当前不能更改这项旋城指令。");
        var h=Haven!;
        int old=HavenSetting(h,control);
        bool on=value!=0;
        string text;
        switch(control)
        {
            case HavenControl.Supply:h.Supply=on;text=on?"货运复航，旧欠单重新核价":"暂停新补给，已装船的货物照常交付";break;
            case HavenControl.Life:h.Life=on;text=on?"恢复主维生阀，等候密封检查":"隔离主维生舱，转移住户";break;
            case HavenControl.Water:h.Water=on;text=on?"恢复冰原引水":"冻结冰原取水口，改用库存";break;
            case HavenControl.Freight:h.Freight=value;text=$"调整航线单位运价为 {value}";break;
            case HavenControl.Representation:h.Representation=on;text=on?"增设地方议席":"撤去地方议席";break;
            case HavenControl.Signal:h.Signal=on;text=on?"恢复通信，重发失效议案":"通信中断，暂停接收协定";break;
            case HavenControl.Parts:h.SpareSupply=on;text=on?"恢复零件发运，等候补发":"暂停零件发运，先用在库备件";break;
            case HavenControl.Power:h.Power=on;text=on?"接通旋城供电":"切断扩建母线，避险舱保留应急电源";break;
            case HavenControl.Prospect:h.Prospect=on;text=on?"开放新一轮深空观测窗口":"结束深空观测窗口";break;
            default:h.Protection=on;text=on?"划定采掘保护区":"解除采掘限额";break;
        }
        Record(2,"HavenControl",text,old,value,_nextCommand++,(int)control);
        HavenNote(h,"Control",text);
        if(!on&&control==HavenControl.Signal)InterruptHavenMail(h);
        if(!on&&control is HavenControl.Supply or HavenControl.Parts)
        {
            h.SuspendedFlight=0;
            foreach(var t in h.Current.Where(t=>t.Leg==HavenLeg.Reserved&&t.Type==HavenTrip.Freight&&
                (control==HavenControl.Supply||t.Parts>0)).ToArray())
            {
                CancelHaven(h,t,"停航，解除预留并保留原订单");
                if(t.To==1&&t.Parts>0)h.SuspendedFlight=t.Id;
            }
        }
        if(!on&&control is HavenControl.Life or HavenControl.Power)SealHaven(h);
        AssignHaven(h);
        foreach(var site in h.Sites.Skip(1))OperateHavenSite(h,site,false);
        SelectHavenRoute(h);AssignHaven(h);ScheduleHaven(h);
        if(HasLake&&Lake is {} lake)HavenChangedAtLake(lake,true);
        return _events[^1];
    }

    private void ProposeHaven()
    {
        if(Geological||Forge is not {Phase:ForgePhase.Complete,RegisteredAt:>0} forge||
            Ice is not {Phase:IcePhase.Complete} ice||!ice.Reports.Any(m=>m.Receiver==ice.Owner&&m.Adopted>0)||
            Outpost is not {Level:3,OnDuty:>0} s||!s.Part(StationPart.Greenhouse).Active||
            !s.Part(StationPart.Dock).Active||s.Supply==StationSupply.Stopped||
            ResolvePort(s.Source) is not {Active:true} port||port.CivId!=s.Owner)
        {HavenReason="等待合港站温室、转运港和已登记的新船";return;}
        string obstacle=StationObstacle(port,24,7);
        if(obstacle.Length!=0||FreeHands(port.Id)<8)
        {HavenReason=(obstacle.Length==0?"地勤不足":obstacle)+"，下一年复议";return;}
        var h=new HavenProgram(s,s.Style,PortName(s.Source),Bodies[4].Name+"矿湾",Bodies[3].Name+"冰原",Seconds);
        if(!HavenFamily(h,port)){HavenReason="等候有意同迁的家庭和两处新站的居民";return;}
        Haven=h;s.Extension=h;
        h.Sites[2].Ore=96+StyleOf(Seed,port.Id,41,96);
        h.Sites[3].Samples=ice.Reports.Count(m=>m.Receiver==ice.Owner&&m.Adopted>0);
        StockHaven(h,7,24);
        h.Fleet.Add(new(1,forge.Hull,1,0));
        // The registered Forge vessel remains in orbit. Three small tenders
        // are fitted from the home consignment, each with its own hull serial.
        for(int id=2;id<=4;id++)
        {
            h.Fleet.Add(new(id,new(s.Source,++_weatherBatch,OrbitalPart.HavenShuttle),0,2));
            InvestHaven(h,h.Sites[0],2);
        }
        HavenNote(h,"Charter",$"合港站接收锻星补给船，母港用 6 份材料制成 3 艘接驳船。沿用站号 {h.Id.Code}。");
        h.Review=Seconds+30*DaySeconds;
        AssignHaven(h);SelectHavenRoute(h);
        BookHaven(h,0,1,HavenTrip.Move,h.Founder,4,9);
    }

    private void ScheduleHaven(HavenProgram h)
    {
        long due=h.Review;
        foreach(var t in h.Current)due=Math.Min(due,t.Due);
        if(h.Mail.LastOrDefault() is {Adopted:0,Failure.Length:0} mail)
            due=Math.Min(due,mail.Received==0?mail.Due:mail.Received+DaySeconds);
        NextHavenEvent=due;
        if(due<=Seconds)throw new InvalidOperationException("旋城调度未越过当前模拟秒。");
    }

    private void AdvanceHaven()
    {
        NextHavenEvent=long.MaxValue;
        if(Haven==null)ProposeHaven();
        if(Haven is not {} h)return;
        bool annual=Seconds>h.Start&&(Seconds-SocialEpoch)%YearSeconds==0;
        int transit=h.InTransit,before=h.TotalRiders,departed=h.Departures,returned=h.Returns,born=h.Births,died=h.Deaths;
        if(annual)AgeHaven(h);
        foreach(var t in h.Current.Where(t=>t.Due<=Seconds).OrderBy(t=>t.Id).ToArray())MoveHaven(h,t);
        ReceiveHavenMail(h);
        AssignHaven(h);
        if(h.Review<=Seconds)
        {
            h.Cycle++;
            h.Review=Seconds+(h.Cycle<16?30:90)*DaySeconds;
            RunHaven(h);
        }
        if(annual){GrowHavenFamily(h);ReplaceHavenWorker(h);}
        AdmitHavenShips(h);
        AssignHaven(h);
        if(transit!=h.InTransit||before!=h.TotalRiders||departed!=h.Departures||born!=h.Births||died!=h.Deaths||returned!=h.Returns||annual)
            h.Books.Add(new(Seconds,before,h.Departures-departed,h.Births-born,h.Deaths-died,h.Returns-returned,h.Present,h.InTransit));
        ScheduleHaven(h);
        if(HasLake&&Lake is {} lake)HavenChangedAtLake(lake,false);
    }
}
