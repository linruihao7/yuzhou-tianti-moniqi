namespace Cosmos.Core;

public sealed partial class World
{
    private const int WaterCapacity=96,FishCapacity=28;
    private readonly record struct Quarter(int Water,int Rain,int Draw,int LocalDraw,int LocalNeed,
        int Pasture,int Fish,int Recovery,int Catch,int LocalCatch,int Quota);
    private sealed class SeasonalPlan(long start,int offices)
    {
        public long Start=>start;
        public readonly Quarter[,] Terms=new Quarter[36,4];
        public readonly int[] Mature=new int[36],CropPercent=new int[36];
        public readonly RiverBudget[] Basin=new RiverBudget[4];
        public readonly int[] Seafood=new int[offices*12];
        public int[,]? BoatHauls;
    }
    public IReadOnlyList<RiverBudget> SharedRiver=>Scene==StoryMap.River && !Geological?Array.AsReadOnly(Seasons().Basin):[];
    private SeasonalPlan? _seasons;
    private static readonly int[] Rainfall=[32,11,27,14],Intake=[10,13,9,5],
        Grass=[10,-4,8,-6],Recruitment=[4,2,1,2];

    // Quarterly physical budgets are derived from the opening population,
    // previous winter's climate, and a seed addressed by year and basin.
    // Mid-year orders therefore cannot erase a withdrawal, fish or landing.
    private SeasonalPlan Seasons()
    {
        long start=SocialEpoch+(Year-1)*YearSeconds;
        if(_seasons?.Start==start)return _seasons;
        int offices=Civilizations.Count;
        var plan=new SeasonalPlan(start,offices);
        var open=Landscape();
        var people=new int[36];
        var irrigated=new bool[36];
        var symbiotic=new bool[36];
        // The bay has two working berths, one for each town. Within either
        // berth the same allocation rule also covers co-resident civilisations.
        var vessels=new int[offices*2];
        foreach(var town in Settlements)
        {
            // A second intelligent population can be admitted during a year.
            // It was absent at the allocation boundary. Do not let a caller
            // that first visits in autumn retroactively assign spring water.
            if(Primordial && _evolutionLog.Any(e=>e.Seconds>start && e.Kind=="Settle" &&
                e.PlanetId==town.PlanetId && e.CivId==town.CivId))continue;
            int p=Patch(town.PlanetId,town.RegionId);
            // Completion flags change only at annual close. Inspiration can
            // change a project's progress or city age, but neither flag.
            var technology=Development(town.CivId);
            people[p]+=town.Population;
            irrigated[p]|=technology.Irrigation;
            if(HasCorrections)symbiotic[p]|=HasService(town.CivId,town.RegionId,PathKind.Living,1);
            if(town.PlanetId==2 && town.RegionId<2 && town.Population>=100 &&
                (technology.Storage||technology.Irrigation) && open.Land[p].Vigor>=25)
                vessels[town.RegionId*offices+town.CivId]=Math.Min(2,(town.Population+499)/500);
        }

        // The four river towns share one catchment. Split each season's
        // runoff across the three connected channel mouths before filling
        // their local reservoirs. A channel at capacity spills to the ocean.
        if(Scene==StoryMap.River)
            for(int q=0;q<4;q++)
            {
                var head=new SeedStream(unchecked((ulong)Seed+((ulong)Year<<8)+(uint)q));
                int rain=Rainfall[q]*(Year%9 is 2 or 3?92:205)*head.Next(83,116)/10000;
                int[] split=Allocate(rain,Math.Max(1,people[12]+people[13]),
                    Math.Max(1,people[14]+people[15]),Math.Max(1,people[16]+people[17]));
                plan.Basin[q]=new(q,rain,split[0],split[1],split[2],split.Sum());
            }
        for(int pair=0;pair<18;pair++)
        {
            int p=2*pair;
            var balance=open.Waters[pair];
            int level=balance.Water,fish=balance.Fish;
            int rain=0,draw=0,catchSum=0,recovery=0;
            var stream=new SeedStream(unchecked((ulong)Seed ^ (0x9E3779B97F4A7C15UL*(ulong)(pair+1))));
            // Adjacent dry seasons and wet years, with independent phasing per basin.
            int phase=(int)(((long)Year-1+stream.Next(0,7))%9);
            int anomaly=phase switch { 0 or 1=>27,2 or 3=>154,_=>100 };
            int water=(int)Math.Round(50*(Regions(p/12+1)[p%12].Water+Regions(p/12+1)[p%12+1].Water));
            int warmth=(open.Land[p].Vigor+open.Land[p+1].Vigor)/2;
            int Want(int i,int season)=>people[i]==0?0:Math.Max(1,
                (Intake[season]*Math.Min(1000,people[i])*(irrigated[i]?8:10)+9999)/10000);
            for(int q=0;q<4;q++)
            {
                int runoff=Rainfall[q]*water*anomaly*(100+warmth)/2_000_000;
                if(Scene==StoryMap.River && pair is >=6 and <=8)
                    runoff=pair switch {6=>plan.Basin[q].Delta,7=>plan.Basin[q].Cape,_=>plan.Basin[q].Valley};
                long at=start+q*91*DaySeconds;
                bool edited=HasPaths && _landEdits.Count!=0;
                if(edited)runoff=RoutedRain(pair,q,at);
                int fill=Math.Min(WaterCapacity-level,runoff);
                rain+=fill;level+=fill;
                int a=Want(p,q),b=Want(p+1,q);
                bool Planted(int i)=>edited && InSeason(i,Influence.Crop,at) ||
                    (HasCorrections?symbiotic[i]:HasPaths && _schools.Values.Any(x=>x.Region==i%12 && x.Operating &&
                        x.Focus==PathKind.Living && (x.Line==1||x.Level==4) && TradePlace(x.Place)?.PlanetId==i/12+1));
                bool cropA=Planted(p),cropB=Planted(p+1);
                if(a>0 && cropA)a+=3;
                if(b>0 && cropB)b+=3;
                int[] use=Allocate(level,a,b);
                int taken=use[0]+use[1];
                level-=taken;draw+=taken;

                int recruits=Math.Min(FishCapacity-fish,Recruitment[q]*warmth/100);
                if(edited && _landEdits.Any(x=>x.Kind==Influence.Fish && x.Patch/2==pair && x.Start<=at &&
                    x.Start>at-(q==0?92:91)*DaySeconds))recruits=Math.Min(FishCapacity-fish,recruits+10);
                recovery+=recruits;fish+=recruits;
                int port0=0,port1=0;
                // Winter closure. Leave a breeding stock, then divide the
                // permitted catch across both berths before dispatching boats.
                if(p==12 && q<3 && fish>6)
                {
                    int[] boats=vessels;
                    if(HasOrbital&&_weatherBookings.Count>0)
                        foreach(var booking in _weatherBookings)
                        {
                            if(booking.Start!=at||booking.Boats==0||
                                Place(booking.Office,booking.Region)?.Id!=booking.Town)continue;
                            if(ReferenceEquals(boats,vessels))boats=(int[])vessels.Clone();
                            int berth=booking.Region*offices+booking.Office;
                            boats[berth]=Math.Max(0,boats[berth]-booking.Boats);
                        }
                    int[] haul=Allocate(fish-4,boats);
                    if(HasOrbital&&_weatherBookings.Count>0)
                    {
                        plan.BoatHauls??=new int[offices*2,3];
                        for(int i=0;i<haul.Length;i++)plan.BoatHauls[i,q]=haul[i];
                    }
                    for(int i=0;i<haul.Length;i++)
                    {
                        plan.Seafood[DistrictKey(i%offices,i/offices)]+=haul[i];
                        if(i<offices)port0+=haul[i];else port1+=haul[i];
                    }
                    catchSum+=port0+port1;fish-=port0+port1;
                }
                for(int i=p;i<=p+1;i++)
                {
                    var previous=q==0?default:plan.Terms[i,q-1];
                    int need=i==p?a:b,got=use[i-p],haul=i==p?port0:port1;
                    int pasture=q==0?open.Land[i].Pasture:previous.Pasture;
                    int growth=Grass[q];
                    if(growth>0)growth=growth*open.Land[i].Vigor/100;
                    if(need>0)growth-=(need-got)*12/need+Math.Min(2,people[i]/750);
                    else if(level>24)growth+=4;
                    if(level<10)growth-=3;
                    pasture=Math.Clamp(pasture+growth,0,100);
                    plan.Terms[i,q]=new(level,rain,draw,previous.LocalDraw+got,previous.LocalNeed+need,
                        pasture,fish,recovery,catchSum,previous.LocalCatch+haul,haul);
                    if(q==0)
                    {
                        int mature=level<10?0:Math.Min(4,1+level/18)*open.Land[i].Vigor/100;
                        plan.Mature[i]=Math.Min(open.Land[i].Young,mature);
                    }
                    // Irrigation efficiency reduces withdrawal requests. A
                    // water shortage and grazing losses affect the shared
                    // crop only once, before splitting it by population.
                    int harvest=(need==0?80:80*got/need)+Math.Min(20,pasture/4);
                    if(edited && InSeason(i,Influence.Crop,at) && need>0 && got>=need)harvest+=16;
                    if(edited && InSeason(i,Influence.Marsh,at))harvest-=9;
                    plan.CropPercent[i]+=Math.Max(0,harvest);
                }
            }
            plan.CropPercent[p]=(plan.CropPercent[p]+2)/4;
            plan.CropPercent[p+1]=(plan.CropPercent[p+1]+2)/4;
        }
        return _seasons=plan;
    }
}
