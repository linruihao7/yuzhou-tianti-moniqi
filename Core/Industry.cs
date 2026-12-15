namespace Cosmos.Core;

public sealed partial class World
{
    private sealed class Works(Settlement place,long founded,long start,long end)
    {
        public readonly long Founded=founded,Start=start,End=end;
        public readonly Settlement Place=place;
        public readonly Yard?[] Sites=new Yard?[9];
        public int Power,Draw,Patients,Price,HomeFood,IncomingSupport,ResidentHands;
        public bool Emergency;
        public int Received(int kind)=>Sites[kind]?.Move(End).Delivered??0;
        public bool Online(int k)=>Sites[k] is {Enabled:true};
        // The year-end climate still determines how much of this season's
        // crop is edible. A late frost cannot rewind a trip or spoil old stores.
        public int Crop;
        public int Food=>Sites[1] is {} farm?
            HomeFood+Math.Min(Received(1),Crop+farm.Initial.Stock+farm.Initial.Load):HomeFood;
        public int Material=>Received(0)+Received(2);
        public int Scientists=>Online(7)?Math.Min(Place.Population/PeoplePerPoint,Received(7)):
            Sites[7] is {} lab && lab.First<End?0:Place.Population/PeoplePerPoint;

        public District Close()
        {
            var stores=new Carry[9];
            for(int k=0;k<9;k++)
            {
                if(Sites[k] is not {} y)continue;
                var b=y.Move(End);
                stores[k]=new(b.Stock,b.Load,b.Leg,b.Delivered,b.Made,y.Initial.Delay+
                    (int)(Math.Max(0,End-Math.Max(Start,y.Open))/(double)YearSeconds*y.Delay),y.CloseShift(b),
                    b.PeakStock,b.FullSeconds);
            }
            int cases=Sites[6] is {First:var first} && first<End?Math.Max(1,Place.Population/100):0;
            int pending=Math.Max(0,Patients+cases-stores[6].Received-(Emergency?stores[3].Received:0));
            int help=Math.Min(4,stores[8].Received/2);
            return new(Founded,Math.Min(Place.Population,pending),Price,help,stores);
        }
    }
    private readonly Dictionary<int,Works> _currentWork=[];
    private readonly Dictionary<int,SiteWork> _visibleWork=[];
    private long _workAt=-1,_workCommand=-1,_visibleAt=-1;
    internal void InvalidateIndustry()
    {
        _workAt=_visibleAt=-1;_currentWork.Clear();_visibleWork.Clear();
    }
    private static readonly int[] Priority=[1,6,0,5,4,2,3,7,8];
    private readonly Dictionary<int,Cut> _cuts=[];
    private void FreezeWork(long? through=null)
    {
        long at=through??Seconds;
        if(Geological || LegacyReplay || at<=SocialEpoch+(Year-1)*YearSeconds)return;
        if(_workAt!=SocialEpoch+(Year-1)*YearSeconds || _workCommand!=NextCommandId)Forecast();
        foreach(var (key,plan) in _currentWork)
            foreach(var y in plan.Sites)
                if(y!=null && y.Open<=at)_cuts[key*9+y.Kind]=new(at,y.Move(at));
    }

    // Build the year's shift and shipment plan without mutating a warehouse.
    // The crop estimate uses the same end-of-year climate convention as PlanYear.
    private Works Dispatch(Account a,Preview? preview,ref int next)
    {
        var place=a.Start;
        int key=DistrictKey(a.CivId,a.RegionId);
        var city=new CityArchitecture(this,place,true);
        var clock=new FieldNetwork(this,place,city);
        long start=SocialEpoch+(Year-1)*YearSeconds,end=start+YearSeconds;
        var works=new Works(place,city.Founded,start,end){Crop=a.Grown};
        if(!_industry.TryGetValue(key,out var prev)||prev.Founded!=city.Founded)prev=null;
        int demand=(a.Population+9)/10;
        works.Emergency=a.Grown+a.Aid+place.Stock<demand;
        works.Patients=prev?.Patients??0;
        works.IncomingSupport=prev?.Support??0;
        // A visiting technician frees a resident for a shift. Travellers are
        // never counted in the settlement population. Food takes priority.
        int hands=Math.Min(a.Population,Math.Max(2,a.Population/3)+works.IncomingSupport);
        works.ResidentHands=hands;
        int ill=Math.Min(works.Patients,Math.Max(0,hands/3));
        if(HasService(a.CivId,a.RegionId,PathKind.Machine,1))ill/=2;
        var specialty=Frontier?Place(a.CivId,a.RegionId)?.Trade??TownTrade.Mixed:TownTrade.Mixed;
        // A specialised district may employ one extra real loader. Depleted
        // mines keep only a driver for outstanding deliveries; one released
        // operator can take the farm post with the same ID and skill.
        bool empty=Frontier && Landscape().Land[Patch(a.PlanetId,a.RegionId)].Ore==0;
        Employee? retrain=empty && prev?.Yards[2].Roster is {Length:>1} miners?miners[1]:null;
        foreach(int k in Priority)
        {
            if(clock.Opening(k)>=end)continue;
            var initial=prev?.Yards[k]??default;
            bool retired=Ecological && k==2 && Landscape().Land[Patch(a.PlanetId,a.RegionId)].Ore==0;
            bool specialist=k switch
            {
                1=>specialty==TownTrade.Farm || retrain!=null,
                2=>specialty==TownTrade.Mine && !retired,
                4=>specialty==TownTrade.Port,
                _=>false
            };
            bool reinforce=(specialist || k==1 && prev is {Price:>100}) && hands>Crews[k];
            int slots=Crews[k]+(reinforce?1:0);
            // An exhausted seam keeps its address and any unfinished route,
            // but releases its operators to the rest of the yearly roster.
            if(retired)
            {
                // The first 30% of a service slot is loading at the apron.
                // An empty vehicle still at that apron has no trip to finish.
                slots=initial.Stock+initial.Load>0 || initial.Leg>=.30?1:0;
                if(slots==0)initial=initial with {Leg=0};
            }
            int crew=Math.Min(slots,hands);
            hands-=crew;
            var y=works.Sites[k]=new Yard
            {
                Kind=k,Start=start,End=end,Open=clock.Opening(k),HeadStart=clock.HeadStart(k),
                Duration=clock.Duration(k),Upgrade=clock.LastGate(k),Need=slots,Hands=crew,
                ExtraLoader=reinforce,Initial=initial,Retired=retired,
                Reassigned=k==1 && reinforce?retrain:null,
                Prior=_cuts.GetValueOrDefault(key*9+k),
                Shut=PassageClosed(a.CivId,a.RegionId,k),Track=Ecological
            };
            if(preview!=null)
            {
                if(Seconds>start && _currentWork.TryGetValue(key,out var before) && before.Sites[k] is {} old && old.Open<=Seconds)
                    y.Prior=new(Seconds,old.Move(Seconds));
                if(preview.IsRoad && preview.CivId==a.CivId && preview.RegionId==a.RegionId && preview.Facility==k)
                    y.Shut=preview.Value==1 || StormClosed(a.CivId,a.RegionId,k);
            }
        }
        // Keep clinic staff on duty if at all possible. Ill residents keep their
        // identity and job slot until the next annual staffing reconciliation.
        foreach(int k in new int[]{2,0,4,7,5,8,3,1,6})
        {
            if(works.Sites[k] is not {} y)continue;
            y.Ill=Math.Min(ill,Math.Max(0,y.Hands-1));ill-=y.Ill;
            y.Assign(this,key*9+k,Year,HasCouncil,ref next);
            works.Patients+=y.FamilyPatients;
            if(y.Retired)
            {
                y.First=Math.Max(y.Start,y.Open);
                y.Reason="矿脉已采尽";
                continue;
            }
            y.Delay=(int)Math.Round(365*(1-y.Ratio));
            long anchor=Math.Max(y.Start,y.Open);
            double required=Math.Max(0,y.Duration-y.HeadStart+y.Initial.Delay-(anchor-y.Open)/(double)DaySeconds);
            y.First=required==0?anchor:y.Delay==365?end:
                Math.Min(end,anchor+(long)Math.Ceiling(required*DaySeconds*365/(365-y.Delay)));
            y.Enabled=y.First<end && y.Operators>0;
            if(y.Operators==0)y.Reason=y.Ill>0?"班组病休，等待医疗支援":"人手不足，等待居民上岗";
            else if(y.Ratio<1)y.Reason=y.Ill>0?"有人病休，减产运行":"班组缺人，减产运行";
        }
        bool Available(int k)=>works.Sites[k] is {Enabled:true} y &&
            (y.Initial.Received>0 || (y.Initial.Made==0 && y.Initial.Stock==0 && y.Initial.Load==0));
        bool Expanded(int k)=>Available(k)&&works.Sites[k]!.Stage(start).Level>=2;
        int powerNeed=0;
        foreach(int k in new int[]{0,2,4,7,8})
            if(works.Sites[k] is {Enabled:true})powerNeed+=k==8?3:2;
        works.Draw=clock.Age<4?0:powerNeed;
        works.Power=works.Sites[5] is {} plant && Available(5)?
            (int)Math.Floor((9+3*plant.Stage(end).Level)*plant.Ratio):0;
        int supply=works.Power;
        // Hand tools remain usable until a power station has been commissioned.
        bool grid=works.Sites[5] is {} station && station.HeadStart+(start-station.Open)/(double)DaySeconds>=station.Duration;
        foreach(int k in new int[]{0,4,2,7,8})
        {
            if(works.Sites[k] is not {Enabled:true} y || !grid)continue;
            int cost=k==8?3:2;
            if(supply>=cost)supply-=cost;
            else{y.Powered=y.Enabled=false;y.Reason="供电不足，设备停机";}
        }
        void Plan(int k,int potential,bool allow=true,string stop="")
        {
            if(works.Sites[k] is not {} y)return;
            int service=1+(y.Stage(start).Level>=2?1:0)+(Expanded(4)?1:0)+(Expanded(5)?1:0);
            if(k is 3 or 6 && works.Emergency)service+=2;
            if(HasPaths)
            {
                if(k is 0 or 2 or 4 && HasService(a.CivId,a.RegionId,PathKind.Machine,0))service++;
                if(k is 1 or 4 && (HasService(a.CivId,a.RegionId,PathKind.Common,1) ||
                    HasService(a.CivId,a.RegionId,PathKind.Habitat,1) || OpenPass(a.PlanetId,a.RegionId)))service++;
                if(k is 1 or 6 && works.Emergency && HasService(a.CivId,a.RegionId,PathKind.Common,0))service++;
                if(k==7 && HasService(a.CivId,a.RegionId,PathKind.Digital,0))service++;
            }
            if(!allow){y.Enabled=false;y.Reason=stop;}
            // One indivisible job can require several workers. Sum their
            // individual work points before rounding down to whole units.
            if(y.Staff.Any(worker=>worker.Handler && !worker.Sick))service++;
            // Repair backlogs are frozen at the last annual close. A new
            // shipment cannot alter journeys already made earlier this year.
            if(HasTrade && k is 0 or 2 or 4 && Place(a.CivId,a.RegionId) is {} depot &&
                _depots.GetValueOrDefault(depot.Id) is {RepairsDue:true})
            {
                service=Math.Max(1,service-1);
                if(y.Enabled && !y.Shut)y.Reason="工具短缺，检修未完，减少一班运输";
            }
            if(HasHazards && k is 0 or 1 or 2 or 4 or 7 && Place(a.CivId,a.RegionId) is {} relief &&
                (CrisisAt(relief.Id) is {Active:true} || k is 4 or 7 && Protection(relief.Id) is {Ready:false}))
            {
                service=Math.Max(1,service-1);
                if(y.Enabled && !y.Shut)y.Reason="救援与施工占用运力，减少班次";
            }
            int required=100*(Crews[k]-1);
            y.Quota=y.Enabled?(int)((long)potential*Math.Min(required,y.Operators)/required):0;
            int capacity=Math.Max(1,(potential+service-1)/service);
            y.Target=Math.Max(2,capacity+Math.Max(1,capacity/2));
            if(y.Staff.Length>0)y.Target+=y.Target*y.Staff[0].Skill/100;
            y.Limit=Math.Max(12,Math.Max(potential*2,y.Initial.Stock));
            bool staffed=y.Staff.Length>0 && y.Staff[0] is {Wheel:true,Sick:false};
            bool backlog=y.Initial.Load>0 || y.Initial.Stock>0 || y.Initial.Leg>0 ||
                y.Prior.Completed is {Load:>0} or {Stock:>0} or {Leg:>0};
            y.Trips=staffed && y.First<end && (y.Enabled||backlog)?service:0;
        }
        // Before a farm opens, households still gather their own food.
        if(works.Sites[1] is not {} farm || farm.First>=end && farm.Stage(start).Level==0)
            works.HomeFood=a.Grown;
        Plan(1,works.HomeFood>0?0:a.Grown,a.Grown>0,"田地绝收，暂停农作");
        int harvest=works.Food;
        int gap=Math.Max(0,demand-harvest-place.Stock-a.Aid-a.Seafood);
        works.Emergency=gap>0;
        works.Price=Math.Clamp(100+100*gap/Math.Max(1,demand)-Math.Max(0,harvest-demand)*20/Math.Max(1,demand),65,240);
        var local=LocalSupply.From(harvest,demand,Development(a.CivId).Workshop,
            works.Sites[2] is {} mine && mine.First<end);
        Plan(0,local.Timber,local.Timber>0,"收成没有盈余，暂停采木");
        bool import=Scene==StoryMap.Junction && a.RegionId==0;
        Plan(2,import?0:local.Ore,!import&&local.Ore>0,import?"港区无矿，等待外运":"收成没有盈余，暂停采矿");
        int patients=works.Patients+Math.Max(1,place.Population/100);
        Plan(3,Math.Max(4,patients),true);
        Plan(4,Math.Max(4,(demand+4)/5));
        Plan(5,Math.Max(1,works.Power));
        Plan(6,Math.Max(4,patients));
        Plan(7,Math.Max(1,Math.Min(10,place.Population/PeoplePerPoint)),gap==0,"居民缺粮，暂停研究");
        Plan(8,8,clock.PortOnline,"等待中继站上线");
        return works;
    }
}
