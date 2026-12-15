namespace Cosmos.Core;

public sealed partial class World
{
    // Same star coordinates and signal velocity as Passage. Ordinary worlds
    // survey a single district at each remote end. The multi-star worlds
    // instead supply those districts and clocks from their existing sectors.
    private long EmberLightTime(int from,int to)
    {
        if(from<SystemCount&&to<SystemCount)return SignalTime(from,to);
        static (double x,double y) Place(int i)=>i switch{0=>(0,0),1=>(.96,.72),_=>(-.84,1.44)};
        var a=Place(from);var b=Place(to);
        return TravelSeconds(Math.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y))*YearSeconds/SecondsPerUnit);
    }

    private void SendEmber(EmberProgram p,EmberPost kind,int from,int to,string text)
    {
        long arrive=Seconds+EmberLightTime(from,to);
        long expires=kind switch
        {
            EmberPost.Order=>Seconds+3*YearSeconds,
            EmberPost.Contract or EmberPost.News=>Seconds+6*YearSeconds,
            _=>long.MaxValue
        };
        var m=new EmberMessage(p.Mail.Count+1,kind,from,to,Seconds,arrive,expires,
            from==0?p.CharterOffice:from==1?p.ColonyOffice:p.Id+23,text);
        p.Mail.Add(m);p.NextMail=Math.Min(p.NextMail,arrive);
        EmberNote(p,"Sent",$"第 {m.Id} 封信离开第 {from+1} 星系，按发信时距离锁定航时。");
    }
    private void ProcessEmberMessages(EmberProgram p)
    {
        p.NextMail=long.MaxValue;
        int count=p.Mail.Count;
        for(int i=0;i<count;i++)
        {
            var m=p.Mail[i];
            if(m.Adopted!=0||m.Failure.Length>0)continue;
            if(m.Due>Seconds){p.NextMail=Math.Min(p.NextMail,m.Due);continue;}
            if(m.Arrived==0)m=m with{Arrived=Seconds};
            bool open=p.Signal&&(m.To==0?p.Dock.Online:p.Relays[m.To-1].Online);
            if(!open){p.Mail[i]=m;continue;}
            if(m.Received==0)
            {
                m=m with{Received=Seconds};
                EmberNote(p,"Received",$"第 {m.Id} 封信交给接收端，等待解码。");
            }
            if(m.Decoded==0&&Seconds>=m.Received+DaySeconds)m=m with{Decoded=Seconds};
            if(m.Decoded==0)p.NextMail=Math.Min(p.NextMail,m.Received+DaySeconds);
            else if(Seconds<m.Decoded+DaySeconds)p.NextMail=Math.Min(p.NextMail,m.Decoded+DaySeconds);
            else
            {
                string failure=Seconds>m.Expires?"超过发信方有效期":
                    m.Kind==EmberPost.Order&&(m.Sender!=p.CharterOffice||m.To!=1||p.Founded!=0)?"殖地已自治，原令无本地权限":
                    m.Kind==EmberPost.Contract&&(m.Sender!=p.CharterOffice||m.To!=1||p.Founded==0||p.Colony==0)?"收货权或签约方无效":"";
                if(failure.Length!=0)
                {
                    m=m with{Failure=failure};
                    EmberNote(p,"Rejected",$"第 {m.Id} 封信留档，{failure}，不改写当地决议。");
                }
                else
                {
                    m=m with{Adopted=Seconds};
                    EmberNote(p,"Adopt",$"第 {m.Id} 封信通过核验。{m.Text}");
                    switch(m.Kind)
                    {
                        case EmberPost.Survey:
                            if(m.From==1&&p.Known==0)
                            {
                                p.Known=Seconds;p.RouteDays=(int)(EmberLightTime(0,1)*35/DaySeconds);
                                SendEmber(p,EmberPost.Charter,0,1,"申请保留一个着陆位，接收世代移民船。");
                            }
                            else if(m.From==2)p.ThirdContact=Seconds;
                            break;
                        case EmberPost.Charter:p.Chartered=Seconds;break;
                        case EmberPost.News:
                            p.LastReport=Seconds;
                            if(!p.Ordered&&p.Extinct==0)
                            {
                                p.Ordered=true;
                                SendEmber(p,EmberPost.Contract,0,1,"愿用四份精炼材料换取远星矿样，约定两地各交四份。");
                            }
                            break;
                        case EmberPost.Contract:
                            p.Contract=m.Id;
                            SendEmber(p,EmberPost.Receipt,1,0,"殖地同意交换，已按当地余料排产。");break;
                        case EmberPost.Receipt:p.Commissioned=Seconds;break;
                        case EmberPost.Farewell:p.ReceivedFarewell=Seconds;break;
                    }
                }
            }
            p.Mail[i]=m;
        }
    }
    private EmberFlight BookEmber(EmberProgram p,EmberTrip kind,int from,int to,int units,long duration)
    {
        int hull=kind==EmberTrip.Ark?8:2;
        if(from==0){p.Stock-=hull;p.Reserved+=units;}
        else{p.ColonyStock-=hull;p.ColonyReserved+=units;}
        p.Hulls+=hull-1;
        var t=new EmberFlight(p.Trips.Count+1,p.Id+40000+p.Trips.Count,kind,from,to,++_weatherBatch,units,Seconds,duration){Fuel=1};
        p.Trips.Add(t);p.Traffic.Add(t);
        var source=from==0?p.Source:p.Destination;
        p.Depot.Add(new(++_weatherBatch,Seconds,from==0?p.Owner:p.ColonyOffice,source,hull,"远航船体",t.Id,t.Ship));
        p.Depot.Add(new(t.Batch,Seconds,from==0?p.Owner:p.ColonyOffice,source,units,"远航载荷",to,t.Ship));
        EmberNote(p,"Order",$"第 {t.Id} 航次预留 {units} 份材料，船号 {t.Ship}，目的地第 {to+1} 星系。",t.Ship,t.Id);
        return t;
    }
    private void DispatchEmberShips(EmberProgram p)
    {
        if(p.Dock.Built==0||p.Stress||!p.Shipping)return;
        int local=p.Stock-p.Reserved;
        int far=p.ColonyStock-p.ColonyReserved;
        bool launch=p.Dock.Online&&p.Extinct==0&&p.Home>0;
        if(p.Evacuation>0&&launch&&p.Evacuees==null&&p.LastReport>0&&local>=6&&!p.Traffic.Any(t=>t.From==0))
        {
            p.Evacuees=BookEmber(p,EmberTrip.Evacuate,0,1,4,12*YearSeconds);return;
        }
        if(launch&&p.Decision is 2 or 3)
        {
            if(p.Scout==null&&local>=6)
            {
                p.Scout=BookEmber(p,EmberTrip.Scout,0,1,4,3*EmberLightTime(0,1));return;
            }
            if(p.Known>0&&p.ThirdScout==null&&local>=6&&SystemCount!=2)
            {
                p.ThirdScout=BookEmber(p,EmberTrip.Relay,0,2,4,3*EmberLightTime(0,2));return;
            }
            if(p.Known>0&&p.Ark==null&&p.Home>=10&&local>=28&&p.Food>=14)
            {
                p.Ark=BookEmber(p,EmberTrip.Ark,0,1,20,p.RouteDays*DaySeconds);return;
            }
        }
        if(p.Contract>0&&far>=6&&p.Colony>=2&&p.Freighter==null)
        {
            p.Freighter=BookEmber(p,EmberTrip.Freight,1,0,4,6*YearSeconds);
            p.Freighter.Contract=p.Contract;
        }
        if(launch&&p.Commissioned>0&&local>=6&&!p.Trips.Any(t=>t.Kind==EmberTrip.Supply))
        {
            var t=BookEmber(p,EmberTrip.Supply,0,1,4,6*YearSeconds);t.Contract=p.Contract;
        }
        if(p.ReceivedFarewell>0&&p.Return==null&&p.Colony>=5&&far>=12&&
            p.Roster.Any(a=>a.Alive&&a.Location==EmberPlace.Colony&&a.Generation>1&&a.Age(Seconds) is >=18 and <45))
            p.Return=BookEmber(p,EmberTrip.Return,1,0,10,15*YearSeconds);
    }

    private void MoveEmberFlight(EmberProgram p,EmberFlight t)
    {
        void Leg(EmberLeg next,long length){t.Leg=next;t.Since=Seconds;t.Due=Seconds+length;}
        if(t.Departed==0&&!p.Shipping){t.Due=Seconds+30*DaySeconds;return;}
        switch(t.Leg)
        {
            case EmberLeg.Reserved:
                if(t.From==0){p.Stock-=t.Units;p.Reserved-=t.Units;}
                else{p.ColonyStock-=t.Units;p.ColonyReserved-=t.Units;}
                t.Cargo=t.Units;t.Loaded=Seconds;Leg(EmberLeg.Loading,4*DaySeconds);
                EmberNote(p,"Load",$"航次 {t.Id} 封舱，批次 {t.Batch} 共 {t.Cargo} 份。",t.Ship,t.Id);break;
            case EmberLeg.Loading:
                if(t.Kind is EmberTrip.Ark or EmberTrip.Return or EmberTrip.Evacuate)
                {
                    BoardEmber(p,t);
                    if(t.Passengers==0){FailEmberFlight(p,t,"未有适航乘员");return;}
                }
                t.Departed=Seconds;p.Propellant+=t.Fuel;t.Fuel=0;Leg(EmberLeg.Launch,10*DaySeconds);
                if(t.Kind==EmberTrip.Evacuate&&p.Home==0)CloseEmberCommune(p);
                EmberNote(p,"Launch",FormattableString.Invariant($"航次 {t.Id} 离港，登船 {t.Passengers} 人，单程约 {t.Duration/(double)YearSeconds:0.0} 年。"),t.Ship,t.Id);
                break;
            case EmberLeg.Launch:Leg(EmberLeg.Cruise,t.Duration-20*DaySeconds);break;
            case EmberLeg.Cruise:Leg(EmberLeg.Approach,10*DaySeconds);break;
            case EmberLeg.Approach:
                if(t.Kind==EmberTrip.Ark&&(p.Chartered==0||p.Founded>0))
                {t.Due=Seconds+30*DaySeconds;return;}
                if(t.Kind==EmberTrip.Return&&p.Dock.Found==0)
                {
                    p.Dock.Found=Seconds;
                    EmberNote(p,"Found","返乡者接近母星轨道，只知道前方有未知结构。",p.Dock.Id,t.Id,p.Returnee);
                }
                t.Locked=Seconds;Leg(EmberLeg.Lock,3*DaySeconds);break;
            case EmberLeg.Lock:
                if(t.Kind==EmberTrip.Return)p.Dock.Approached=Seconds;
                Leg(EmberLeg.Unload,4*DaySeconds);break;
            case EmberLeg.Unload:
                t.Arrived=Seconds;t.Since=Seconds;t.Leg=EmberLeg.Complete;t.Due=long.MaxValue;
                t.Delivered=t.Cargo;t.Cargo=0;p.Traffic.Remove(t);
                switch(t.Kind)
                {
                    case EmberTrip.Scout or EmberTrip.Relay:DeployEmberRelay(p,t);break;
                    case EmberTrip.Ark or EmberTrip.Evacuate:LandEmber(p,t);break;
                    case EmberTrip.Return:
                        p.ReturnedCargo+=t.Delivered;MoveEmberPassengers(p,t,EmberPlace.Home,"返乡，留在勘察船上");
                        p.NextRuin=Seconds+45*DaySeconds;
                        EmberNote(p,"Approach","勘察队已靠近未知结构，正在比对铭牌与祖代图纸。",p.Dock.Id,t.Id,p.Returnee);break;
                    case EmberTrip.Freight or EmberTrip.Supply:
                        if(t.To==1)p.ColonyStock+=t.Delivered;else p.Stock+=t.Delivered;
                        int i=p.Sales.FindIndex(a=>a.Flight==t.Id);
                        p.Sales[i]=p.Sales[i] with{Received=Seconds};
                        EmberNote(p,"Trade",$"合同 {t.Contract} 的航次 {t.Id} 已交付 {t.Delivered} 份。",t.Ship,t.Id);break;
                }
                break;
            default:throw new InvalidOperationException("远航已结束，不能重新交付。");
        }
        if(t.Leg==EmberLeg.Launch&&t.Kind is EmberTrip.Freight or EmberTrip.Supply)
            p.Sales.Add(new(p.Sales.Count+1,t.Contract,t.Id,Seconds,0,t.From,t.To,t.Cargo));
    }
    private void DeployEmberRelay(EmberProgram p,EmberFlight t)
    {
        var relay=p.Relays[t.To-1];
        relay.Id=p.Id+50+t.To;relay.Built=Seconds;relay.Charge=155;
        p.CargoUsed+=t.Delivered;
        var site=t.To==1?p.Destination:p.Third;
        Region region;int present;
        if(t.To<SystemCount)
        {
            var star=Sector(t.To);
            if(star.Seconds!=Seconds)throw new InvalidOperationException("远星勘测时地表时钟未对齐。");
            region=star.Regions(site.Planet)[site.Region];
            present=star.Settlements.Where(s=>s.PlanetId==site.Planet&&s.RegionId==site.Region).Sum(s=>s.Population);
        }
        else
        {
            var map=new SeedStream(unchecked((ulong)(Seed+t.To*73811)));
            _=WhiteBay.Bodies(ref map);
            for(int i=1;i<site.Planet;i++)_=WhiteBay.Regions(i,ref map);
            region=WhiteBay.Regions(site.Planet,ref map)[site.Region];present=0;
        }
        if(t.To==1)
        {
            p.SurveyPopulation=present;p.Surveyed=Seconds;p.DestinationName=region.Name;
            p.LocalCapacity=Math.Clamp(region.Capacity/4+(int)(region.Water*12),22,38);
        }
        else p.ThirdPopulation=present;
        EmberNote(p,"Relay",$"探路船在第 {t.To+1} 星系部署中继，测绘结果尚未送回。",relay.Id,t.Id);
        SendEmber(p,EmberPost.Survey,t.To,0,FormattableString.Invariant($"{region.Name}水源 {region.Water:0.00}，原有居民 {present} 人，勘定独立着陆区。"));
    }
}
