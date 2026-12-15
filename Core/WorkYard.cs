using System.Text.Json.Serialization;

namespace Cosmos.Core;

public sealed record ShiftWorker(int Id,string Name,string Role,int WorkDays,int Contribution,bool Driver,bool Sick)
{
    public long CareerDays {get;init;}
    public int Skill {get;init;}
}
public sealed record SiteWork(int Kind,ShiftWorker[] Workers,int Required,int Stock,int Load,int Delivered,int Produced,
    string Unit,string Effect,string Reason,bool Closed,bool Moving,bool Returning,float Trip,int Trips,
    int Power,int Draw,int Patients,int Price)
{
    public int Runs {get;init;}
    public int IncomingSupport {get;init;}
    public bool Enabled {get;init;}
    public int OpeningStock {get;init;}
    public int OpeningLoad {get;init;}
    public int Capacity {get;init;}
    public int LastDelivered {get;init;}
    public int LastProduced {get;init;}
    public int Quota {get;init;}
    public int BatchNumber {get;init;}
    public int PeakStock {get;init;}
    public int LastPeakStock {get;init;}
    public double FullSeconds {get;init;}
    public double LastFullSeconds {get;init;}
    public int FullDays=>(int)(FullSeconds/World.DaySeconds);
    public int LastFullDays=>(int)(LastFullSeconds/World.DaySeconds);
}

public sealed partial class World
{
    // A load belongs to exactly one of the yard, the truck and the receiving
    // depot. A route retains its position across the annual cut even when closed.
    private readonly record struct Employee(int Id,long Service);
    // Format 4 has no full-yard counters. Ecology snapshots serialize them separately.
    private readonly record struct Carry(int Stock,int Load,double Leg,int Received,int Made,int Delay,Employee[]? Roster,
        [property:JsonIgnore] int PeakStock=0,[property:JsonIgnore] double FullSeconds=0);
    private sealed record District(long Founded,int Patients,int Price,int Support,Carry[] Yards);
    private readonly Dictionary<int,District> _industry=[];
    private static int DistrictKey(int civ,int region)=>civ*12+region;
    internal readonly record struct WorkStage(int Level,bool Building,float Progress);
    private readonly record struct Post(Employee Person,bool Sick,bool Wheel,bool Handler)
    {
        public int Id=>Person.Id;
        public int Skill=>(int)Math.Min(20,Person.Service/60);
    }
    private readonly record struct Cut(long At,Batch Completed);
    private readonly record struct Batch(int Stock,int Load,int Made,int Delivered,int Trips,double Leg,bool Closed,
        double ProductionSeconds=0,double DriverSeconds=0,
        [property:JsonIgnore] int PeakStock=0,[property:JsonIgnore] double FullSeconds=0,
        [property:JsonIgnore] int BatchNumber=0)
    {
        internal bool Returning=>Leg>=.65;
        internal float Position=>(float)Math.Clamp(Returning?(1-Leg)/.35:(Leg-.30)/.35,0,1);
    }

    private sealed class Yard
    {
        public int Kind,Need,Hands,Ill,Quota,Trips,Limit,Target,Delay,Duration,HeadStart;
        public double Upgrade;
        public long Open,Start,End,First;
        public bool Enabled,Powered=true;
        public Carry Initial;
        public string Reason="";
        public bool Shut,ExtraLoader;
        public Employee? Reassigned;
        public bool Track,Shared,Retired;
        public int ExtractionLimit=int.MaxValue;
        public Cut Prior;
        public Post[] Staff=[];
        public int Operators,Attending,FamilyPatients;
        public double Ratio=>Need==0?0:Math.Clamp(Attending/(100d*Need),0,1);

        public void Assign(World world,int site,int year,bool council,ref int next)
        {
            Staff=new Post[Hands];
            for(int i=0;i<Hands;i++)
            {
                // Keep returning staff (including sick leave). A vacancy filled
                // in another year brings a new recruit without inherited skill.
                var incumbent=i==Need-1 && Reassigned is {} transfer?transfer:
                    Initial.Roster is {} team && i<team.Length?team[i]:default;
                Employee employee;
                if(world.HasFamilies && world._assignments.TryGetValue((site,i),out var member))
                    employee=new Employee(member.Worker,member.Service);
                else if(incumbent.Id!=0 && (!world.HasFamilies || !world._workerIndex.ContainsKey(incumbent.Id)))
                    employee=incumbent;
                else employee=new Employee(council?checked(next++):100000+site*32+i+8192*((year-1)%200000),0);
                bool off=i>0 && i<=Ill;
                if(!off && i>0 && world.HasFamilies && world.PersonAtWork(employee.Id) is {} person &&
                    (person.Age(world.ElapsedYears)+StyleOf(world.Seed,person.Id,7,17))%17==0)
                {off=true;Ill++;FamilyPatients++;}
                var post=new Post(employee,off,i==0,ExtraLoader && i==Need-1);
                Staff[i]=post;
                if(post.Sick)continue;
                Attending+=100+post.Skill;
                if(!post.Wheel && !post.Handler)Operators+=100+post.Skill;
            }
        }
        public int Days(Post person,Batch b,long at)
        {
            if(person.Sick)return 0;
            long construction=Math.Max(0,Math.Min(First,at)-Math.Max(Open,Start));
            return (int)Math.Clamp((construction+(person.Wheel?b.DriverSeconds:b.ProductionSeconds))/DaySeconds,0,365);
        }
        public Employee[] CloseShift(Batch b)
        {
            var team=new Employee[Staff.Length];
            for(int i=0;i<Staff.Length;i++)
            {
                var post=Staff[i];
                team[i]=new(post.Id,post.Person.Service+Days(post,b,End));
            }
            return team;
        }
        public WorkStage Stage(long seconds)
        {
            if(seconds<Open)return default;
            if(Retired)return new(1,false,1);
            double age=HeadStart+(seconds-Open)/(double)DaySeconds-Initial.Delay;
            if(Delay>0)age-=Math.Max(0,seconds-Math.Max(Start,Open))/(double)DaySeconds*Delay/365;
            age=Math.Max(0,age);
            int grade=age<Duration?0:age<410+Duration?1:age<Upgrade+Duration?2:3;
            double gate=grade==0?0:grade==1?410:Upgrade;
            bool building=grade<3 && age>=gate;
            float progress=building?(float)Math.Clamp((age-gate)/Duration,0,1):1;
            return new(grade,building,progress);
        }
        // A confirmed change cuts the current shift at the exact simulation
        // second. Completed work, cargo, receipts and route position survive it.
        internal Batch Move(long until)
        {
            var old=Prior.At>0?Prior.Completed:new Batch(Initial.Stock,Initial.Load,0,0,0,Initial.Leg,Shut);
            long cursor=Math.Max(First,Prior.At);
            int peak=Track?Math.Max(old.PeakStock,old.Stock):0;
            int finished=old.BatchNumber;
            double full=old.FullSeconds;
            if(until<=cursor || First>=End || Trips==0)
            {
                if(Track && old.Stock>=Limit)full+=Math.Max(0,until-cursor);
                return old with { Closed=Shut, PeakStock=peak, FullSeconds=full };
            }
            int stock=old.Stock,load=old.Load,received=old.Delivered,made=old.Made,trips=old.Trips;
            double tick=(End-First)/(double)Trips;
            double position=old.Leg,elapsed=cursor,work=old.ProductionSeconds,drive=old.DriverSeconds;
            int batch=0;
            double NextBatch()=>First+(batch+.12)*tick;
            while(batch<Trips && NextBatch()<=cursor)batch++;
            void Accrue(double at)
            {
                if(Enabled && stock<Limit && made<ExtractionLimit)work+=Math.Max(0,at-elapsed);
                if(Track && stock>=Limit)full+=Math.Max(0,at-elapsed);
                elapsed=at;
            }
            void Produce(double time)
            {
                while(batch<Trips && NextBatch()<=time)
                {
                    Accrue(NextBatch());
                    int output=Math.Min(Quota*(batch+1)/Trips-Quota*batch/Trips,Math.Max(0,Limit-stock));
                    output=Math.Min(output,ExtractionLimit-made);
                    stock+=output;made+=output;batch++;
                    if(Track && output>0){peak=Math.Max(peak,stock);finished++;}
                }
                Accrue(time);
            }
            if(!Shut)
            {
                double remaining=(until-cursor)/tick,now=cursor;
                while(remaining>1e-10)
                {
                    if(position==0 && made>=ExtractionLimit && stock+load==0)break;
                    double next=position<.30?.30:position<.65?.65:1;
                    double delta=next-position;
                    if(position>=.30)drive+=Math.Min(delta,remaining)*tick;
                    if(delta>remaining+1e-10){position+=remaining;break;}
                    now+=delta*tick;Produce(now);
                    remaining-=delta;
                    position=next==1?0:next;
                    if(next==.30)
                    {
                        int take=Math.Min(stock,Target);
                        stock-=take;load+=take;
                    }
                    else if(next==.65)
                    {
                        if(load>0)trips++;
                        received+=load;load=0;
                    }
                }
            }
            Produce(until);
            if(stock+load+received!=Initial.Stock+Initial.Load+made)
                throw new InvalidOperationException("城外货物不守恒。");
            return new(stock,load,made,received,trips,position,Shut,work,drive,peak,full,finished);
        }
    }

    private static readonly string[] Trades=["伐木工","农场主","矿工","救援队员","装卸工","电工","医护人员","研究员","地勤"];
    private static readonly string[] Units=["木材","粮食","矿料","救援物资","货物","电力","诊次","样本","旅客"];
    private static readonly int[] Crews=[5,4,5,18,4,4,5,5,5];
    private static readonly string[] Family=["顾","齐","林","罗","苏","纪","季","何","梅","张","夏","安","沈","朱","卫","吴","金","谢","陆","易","李","阳","周","陈","黎","杨","蓝","黄","柳","江","蔡","许"];
    private const string Given="川远渔云山玉知秋月清宁浩辰海柏舟泉飞青灯桥风云松江禾星溪言林秋南";
    private static string WorkerName(int id,int seed)
    {
        uint h=unchecked((uint)(id*73856093+seed*19349663));h^=h>>15;
        char first=Given[(int)(h/32%Given.Length)],last=Given[(int)(h/1024%Given.Length)];
        return Family[h%32]+first+(last==first?(first=='宁'?'溪':'宁'):last);
    }
}
