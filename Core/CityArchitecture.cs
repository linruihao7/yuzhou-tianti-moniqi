namespace Cosmos.Core;

/// <summary>A façade is tied to an address, not to the render clock or the order in which
/// towns were visited. Renovations use the local food ledger without spending it twice.</summary>
public readonly record struct BuildingState(int Age, int Family, int Variant, int Level,
    int Target, float Progress, bool Working, bool Waiting, bool Protected, float Rate)
{
    public string Pattern => CityArchitecture.Pattern(Age,Family);
    public string Tradition => CityArchitecture.Tradition(Age,Family);
    public string Phase => Working ? Progress < .3f ? "打基础" : Progress < .73f ? "搭主体" : "封顶修饰"
        : Protected ? "历史保留" : Waiting ? "等待开工" : Level switch { 1=>"初建", 2=>"扩建", _=>"鼎盛" };
}

public sealed class CityArchitecture
{
    private static readonly string[,] Patterns =
    {
        { "兽皮尖帐","草编圆屋","木骨长屋" }, { "金穗茅舍","临水吊楼","瓦顶农庄" },
        { "白石柱廊","穹顶庭院","阶梯神庙" }, { "尖塔城堡","山地石堡","木构楼阁" },
        { "红砖厂房","钢架高炉","钟楼工场" }, { "玻璃高塔","阶梯大厦","连廊双塔" },
        { "帆形花园","螺旋绿塔","晶穹花园" }, { "金环天梯","星帆天梯","双塔天梯" }
    };
    public static string Pattern(int age,int family) => Patterns[age,family];
    private static readonly string[,] Traditions =
    {
        { "赭土猎营","芦苇泽国","松林木寨" }, { "金穗田庄","青碧水寨","白墙黛瓦" },
        { "白石海邦","碧顶沙城","黑曜神城" }, { "红瓦城堡","深岩山城","朱阁青瓦" },
        { "红砖蒸汽","黑钢熔炉","铜绿工场" }, { "蓝玻璃城","陶土花园","霓虹都会" },
        { "白帆绿洲","铜藤森林","冰晶穹城" }, { "黑金日环","绯红星帆","极光双塔" }
    };
    public static string Tradition(int age,int family) => Traditions[age,family];

    // Productive days per age. The shorter intermediate workshop phases still have
    // enough time for three distinct generations of building work on an unaided run.
    private static readonly int[] Span = [1825,635,905,635,2090,920,2030,2555];
    private readonly record struct Clock(long Reference,double Days,float Rate,bool Initial)
    {
        public double Elapsed(long seconds) => Days + (seconds-Reference)/(double)World.DaySeconds*Rate;
    }
    private readonly Clock[] _clocks = new Clock[8];
    private readonly int _seed,_address;
    public int Age {get;}
    public int First {get;}
    public long Founded {get;}
    public long Started {get;}
    public int Theme => Family(Age,-1);

    public CityArchitecture(World world,Settlement place):this(world,place,false) {}
    internal CityArchitecture(World world,Settlement place,bool sitesOnly)
    {
        int civ=place.CivId;
        Age=world.TownAge(civ,place.RegionId);
        if (Age<0 || place.Population<=0) throw new ArgumentException("建筑需要在住聚落",nameof(place));
        First=Math.Min(Age,CityAges.FoundingStyle(world,place));
        _seed=world.Seed;
        // Cultural origin is a property of the streets, not the current register.
        int builder=world.HasCouncil && world.Place(place.CivId,place.RegionId) is {} town
            ? world.CouncilLog.FirstOrDefault(e=>e.Kind=="Charter" && e.PlaceId==town.Id)?.From??place.CivId
            : place.CivId;
        _address=Address(place.PlanetId,place.RegionId,builder);
        Founded=world.SocialPeriods.Count>0 ? world.SocialPeriods[^1].StartSeconds : 0;
        for(int i=world.EvolutionLog.Count-1;i>=0;i--)
        {
            var e=world.EvolutionLog[i];
            if (e.Seconds<Founded) break;
            if (e.CivId==civ && e.PlanetId==place.PlanetId && e.After==LifeStage.Settled &&
                e.Before!=LifeStage.Settled) { Founded=e.Seconds; break; }
        }
        Founded=Math.Max(Founded,world.LastFoundation(place,null,Founded));
        if(sitesOnly)return;
        long until=world.Seconds;
        for(int a=Age;a>=First;a--)
        {
            long from=a==First ? Founded : CityAges.ChangedAt(world,civ,a,Founded) ?? until;
            if(a==Age && world.HasPaths && a>First && world.Place(civ,place.RegionId) is {} local &&
                world.SchoolAt(local.Id) is {} school)
                from=Math.Min(until,Math.Max(from,world.SocialEpoch+school.Transition*World.YearSeconds));
            if(a==Age) Started=from;
            if(a>=Age-1 || a==Math.Max(First,1) || a==Math.Max(First,3))
                _clocks[a]=Schedule(world,place,from,until,a==First);
            until=from;
        }
    }

    private static Clock Schedule(World world,Settlement place,long start,long end,bool initial)
    {
        // Each completed annual account sets the pace of the FOLLOWING year. No change
        // of weather or newly issued command can rewrite a completed building.
        double days=0;
        long cursor=start;
        float rate=1;
        // Reports can span several social epochs. Find the last completed year at
        // foundation even after a restart, and never inherit a prior society's rate.
        int lo=0, hi=world.Reports.Count;
        while(lo<hi)
        {
            int mid=lo+(hi-lo)/2;
            if(world.Reports[mid].EndSeconds<=start) lo=mid+1; else hi=mid;
        }
        for(int i=Math.Max(0,lo-1);i<world.Reports.Count;i++)
        {
            var year=world.Reports[i];
            if(year.EndSeconds>end) break;
            if(year.EndSeconds<=world.SocialEpoch) continue;
            if(year.EndSeconds>cursor)
            {
                days+=(year.EndSeconds-cursor)/(double)World.DaySeconds*rate;
                cursor=year.EndSeconds;
            }
            foreach(var row in year.Rows)
            {
                if(row.PlanetId!=place.PlanetId || row.CivId!=place.CivId || row.RegionId!=place.RegionId) continue;
                rate=row.Shortage>0 ? .25f : row.Population==0 || row.Harvest>row.Demand ? 1f : .7f;
                break;
            }
        }
        // Past eras are frozen. For the current age the caller can advance within
        // the year without rescanning the report list on every frame.
        return new Clock(end,days+(end-cursor)/(double)World.DaySeconds*rate,rate,initial);
    }

    private static int Mix(int key)
    {
        uint h=unchecked((uint)key);
        h=unchecked((h^(h>>16))*0x7feb352du);
        h=unchecked((h^(h>>15))*0x846ca68bu);
        return (int)((h^(h>>16)) & 0x7fff_ffffu);
    }
    public int Variant(int age,int lot) =>
        Mix(unchecked(_seed*486187739+_address*103057+age*7981+(lot+17)*1327));

    private static int Address(int planet,int region,int civ)=>planet*1000+region*17+civ*397;
    private static int LocaleKey(int seed,int age,int address)=>Mix(unchecked((seed/3)*1723+age*12071+address*397));
    private static int ThemeFor(int seed,int key)=>(key%3+(seed%3+3)%3)%3;
    public static int LocalTheme(int seed,int age,int planet,int region,int civ) =>
        ThemeFor(seed,LocaleKey(seed,age,Address(planet,region,civ)));
    public static string OpeningStyle(int seed)=>Tradition(0,LocalTheme(seed,0,2,0,0));

    public int Family(int age,int lot)
    {
        int key=LocaleKey(_seed,age,_address);
        int main=ThemeFor(_seed,key);
        // Public buildings share a local craft tradition. Each five-door block
        // keeps a single visiting style, alternating origins for every pair of blocks.
        if(lot<0) return main;
        int block=lot/5;
        int guest=Mix(unchecked(key+block*602923))%5;
        return lot%5==guest ? (main+1+((key^block)&1))%3 : main;
    }

    private BuildingState Evaluate(int age,int lot,double days)
    {
        int v=Variant(age,lot);
        int family=Family(age,lot);
        float rate=_clocks[age].Rate;
        int duration=lot==-1 ? 55 : 28+v%23;
        int span=Span[age];
        int second=(int)(span*(lot==-1 ? .34 : .30+((v>>6)%15)*.01));
        int third=(int)(span*(lot==-1 ? .78 : .66+((v>>12)%26)*.01));
        int first=_clocks[age].Initial ? -duration : lot==-1 ? 4 : 9+(v>>9)%111;
        var (level,begin,finish)=days<first+duration ? (0,first,first+duration)
            : days<second+duration ? (1,second,second+duration)
            : days<third+duration ? (2,third,third+duration) : (3,0,0);
        bool work=level<3 && days>=begin;
        int previous=level==1 ? first+duration : second+duration;
        float progress=level==3 ? 1 : work ? (float)((days-begin)/duration)
            : level==0 ? 0 : Math.Clamp((float)((days-previous)/(begin-previous)),0,1);
        return new(age,family,v,level,Math.Min(3,level+1),progress,work,level==0&&!work,false,rate);
    }

    public BuildingState At(int lot,long seconds,bool added=false)
    {
        int cap=lot==0 ? 1 : lot==1 ? 3 : 7;
        int style=Math.Min(Age,Math.Max(First,cap));
        var clock=_clocks[style];
        if (style<Age)
        {
            var saved=Evaluate(style,lot,clock.Days);
            int level=Math.Max(1,saved.Level);
            return saved with { Level=level,Target=level,Working=false,Waiting=false,Protected=true,Progress=1 };
        }
        var current=Evaluate(Age,lot,clock.Elapsed(seconds));
        if(!current.Waiting || added || Age<=First) return current;
        var old=Evaluate(Age-1,lot,_clocks[Age-1].Days);
        return old with {Level=Math.Max(1,old.Level),Working=false,Waiting=true,Target=1,Progress=0};
    }
}
