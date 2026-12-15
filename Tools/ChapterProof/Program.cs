using Cosmos.Core;
using System.Diagnostics;
using System.Globalization;
using System.Text;

internal static partial class Program
{
    private const long D=World.DaySeconds,Y=World.YearSeconds;
    private static string Target="";
    private static void Require(bool value,string detail)
    {
        if(!value)throw new InvalidDataException(detail);
    }
    private static string Row(params object?[] fields)=>string.Join(',',fields.Select(x=>x is string s?
        "\""+s.Replace("\"","\"\"").ReplaceLineEndings(" ")+"\"":x?.ToString()??""));
    private static void Write(string name,string header,IEnumerable<string> lines)=>
        File.WriteAllLines(Path.Combine(Target,name+".csv"),lines.Prepend(header),new UTF8Encoding(true));
    private static readonly List<string> Profiles=[],Annual=[],Breaks=[],Grain=[],Sites=[],Water=[],Relations=[],Letters=[],Terms=[];

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var dir=Target=Path.GetFullPath(args[0]);
        Directory.CreateDirectory(dir);
        Console.WriteLine($"PROOF edition={World.EditionName} version={World.BuildVersion} rules={Chapter.Rules(World.ReleaseChapter)}");
        foreach(var story in Observation.Library.Where(s=>s.Chapter==Math.Min(World.ReleaseChapter,7)))
        {
            var a=Century(story.Name+" A",()=>story.Create(false));
            var b=Century(story.Name+" B",()=>story.Create(true));
            Require(a.Scene==b.Scene && a.Seed==b.Seed && a.Settings==b.Settings,"对照须共享初始世界");
            Inspect(story,a,b);
            Checkpoints(story);
        }
        Century("白湾双城",()=>new(20261212,CivSettings.Partnership.Extend()));
        var tide=Century("远汐双文明",()=>new(20261212,CivSettings.FarTide.Extend()));
        tide.RunTo(120*Y);
        Require(tide.RadioHistory.Count==5 && tide.Messages.Count==2,"星际来信基准变动");
        Console.WriteLine($"ENDURANCE_RULES {tide.Digest()} radio={tide.RadioHistory.Count} messages={tide.Messages.Count}");
        Write("百年开销","世界,起始政区,百年政区,末年城址,累计史事,快进毫秒,逐日毫秒,查图核算毫秒,快进分配字节",Profiles);
        Write("百年摘要","世界,年份,年初人口,出生,死亡,在住,拓荒中,总人口,在住政区,聚落,粮仓,本年摘要,三路一致,飞船乘客,待登记营地,星系数,站外与轨道在住,接驳在途,非地表出生,非地表死亡,故港与旧址在住,跨星在途,远星定居",Annual);
        Write("跨年读档","世界,模拟秒,档案标识,下一指令,档案摘要,续跑到秒,最终摘要,重演相同",Breaks);
        Write("逐地核账","世界,年,星球,政区,地区,人口,出生,死亡,迁入,迁出,年末人口,期初粮,收成,援入,援出,年末粮,短缺",Sites);
        Write("多方外交","世界,年,事件,类型,来源,接收,申请,留存,可动用,实付,原承诺,信任前,信任后,详情",Grain);
        Write("河道分水","世界,年,季度,来水,河口,海岬,上游,合计",Water);
        Write("议会纪事","世界,年,时间,编号,事件,来源,接收,城址,人口,粮,材料,详情",Relations);
        Write("信使交割","世界,信使,发出秒,约定秒,接收秒,发件,原收件,最终收件,城址,事项",Letters);
        Write("旧约追溯","世界,编号,签订秒,原甲,原乙,现甲,现乙,城址,原借,未归还,最近还款年,状态",Terms);
        WriteFamily();WriteTrade();WriteRescue();WriteFlights();
        Console.WriteLine($"CHAPTER_PROOF_OK years={Annual.Count} checkpoints={Breaks.Count} audits={Sites.Count}");
    }
    private static World Century(string label,Func<World> make)
    {
        var fast=make();var map=make();var daily=make();
        int offices=fast.Sectors.Sum(s=>s.Civilizations.Count);
        var timer=Stopwatch.StartNew();
        long before=GC.GetAllocatedBytesForCurrentThread();
        fast.RunTo(Y*100);
        long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
        double batch=timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        for(int day=0;day<36500;day++)daily.Step(D);
        double individual=timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        for(int i=1;i<=100;i++)
        {
            var hash=map.Digest();
            int people=map.PopulationAcrossStars;
            int OffworldBirths()=>map.Sectors.Sum(s=>(s.Haven?.Births??0)+(s.Ember?.Births??0));
            int OffworldDeaths()=>map.Sectors.Sum(s=>(s.Haven?.Deaths??0)+(s.Ember?.Deaths??0));
            int oldBirths=OffworldBirths(),oldDeaths=OffworldDeaths();
            foreach(var remote in map.Sectors.Skip(1))
            {
                _=remote.Forecast();_=remote.Industry(0,0,1);_=remote.Resources(2,0);
                _=map.HeardAbout(0,remote.SystemNumber);
            }
            foreach(var place in map.Settlements)
            {
                _=map.Industry(place.CivId,place.RegionId,1);
                _=map.Resources(place.PlanetId,place.RegionId);
                _=map.Survey(place.CivId,place.RegionId);
                _=map.Mutual(0,place.CivId);
            }
            foreach(var budget in map.SharedRiver)
            {
                Require(budget.Used==budget.Available && budget.Delta+budget.Cape+budget.Valley==budget.Used,"四方河水重复");
                Water.Add(Row(label,i,budget.Season,budget.Available,budget.Delta,budget.Cape,budget.Valley,budget.Used));
            }
            _=map.Forecast();
            Require(hash==map.Digest(),"读取改变历史 "+label);
            var report=map.FinishYear();
            var series=map.Sectors.SelectMany(star=>star.Reports[i-1].Rows).ToArray();
            int newBirths=OffworldBirths()-oldBirths;
            int newDeaths=OffworldDeaths()-oldDeaths;
            int quay=0,ships=0,colony=0;
            foreach(var sector in map.Sectors)
                if(sector.Ember is {} port)
                {
                    Require(port.People.Count(a=>a.Alive)==port.Home+port.Settled+port.Travellers+port.Colony,
                        $"故港名册不平 {label} 年 {i} 系 {sector.SystemNumber}");
                    quay+=port.Home+port.Settled;
                    ships+=port.Travellers;
                    colony+=port.Colony;
                }
            int residents=map.Sectors.Sum(s=>s.Haven?.Present??0),riders=map.Sectors.Sum(s=>s.Haven?.InTransit??0);
            int births=series.Sum(x=>x.Births)+newBirths,deaths=series.Sum(x=>x.Deaths)+newDeaths;
            int close=map.PopulationAcrossStars;
            int pioneers=map.Sectors.Sum(s=>s.PioneerPopulation);
            int living=map.Sectors.Sum(s=>s.Settlements.Sum(t=>t.Population));
            Require(people+births-deaths==close && close==living+pioneers+map.InFlightPopulation+map.LandingPopulation+residents+riders+quay+ships+colony,
                $"人口不平 {label} 年 {i}");
            Require(report.Rows.All(t=>t.Remaining>=0 && t.FinalPopulation>=0) &&
                report.Rows.Sum(x=>x.FoodReceived)==report.Rows.Sum(x=>x.FoodSent),"粮食核对");
            foreach(var local in map.Sectors)
            {
                string cityLabel=local==map?label:label+" · "+local.SunName;
                var rows=local.Reports[i-1].Rows;
                Require(local.Seconds==map.Seconds && rows.All(t=>t.Remaining>=0 && t.FinalPopulation>=0) &&
                    rows.Sum(x=>x.FoodReceived)==rows.Sum(x=>x.FoodSent),"异地粮食核对");
                foreach(var p in rows)Sites.Add(Row(cityLabel,i,p.PlanetId,p.CivId,p.RegionId,p.Population,p.Births,p.Deaths,
                p.Incoming,p.Outgoing,p.FinalPopulation,p.Initial,p.Harvest,p.FoodReceived,p.FoodSent,p.Remaining,p.Shortage));
            }
            var digest=map.AnnualDigests[i-1];
            Require(fast.AnnualDigests[i-1]==digest && daily.AnnualDigests[i-1]==digest,
                $"逐年分歧 {label} 第 {i} 年，查询 {digest}，整跳 {fast.AnnualDigests[i-1]}，逐日 {daily.AnnualDigests[i-1]}");
            Annual.Add(Row(label,i,people,births,deaths,living,pioneers,close,map.Sectors.Sum(s=>s.Civilizations.Count(c=>c.Alive)),
                map.Sectors.Sum(s=>s.Settlements.Count),map.Sectors.Sum(s=>s.Settlements.Sum(p=>p.Stock)),digest,true,
                map.InFlightPopulation,map.LandingPopulation,map.SystemCount,residents,riders,newBirths,newDeaths,quay,ships,colony));
        }
        Require(fast.Digest()==map.Digest() && map.Digest()==daily.Digest(),"百年末差异");
        double read=timer.Elapsed.TotalMilliseconds;
        Profiles.Add(Row(label,offices,map.Sectors.Sum(s=>s.Civilizations.Count),map.Sectors.Sum(s=>s.Places.Count),
            map.Sectors.Sum(s=>s.CouncilLog.Count+s.DiplomacyHistory.Count+s.FrontierLog.Count+s.Reports.Sum(r=>r.Events.Count))+
            map.Logbook.Count+map.Transmissions.Count,batch,individual,read,bytes));
        foreach(var e in map.DiplomacyHistory)Grain.Add(Row(label,e.Year,e.Id,e.Kind,e.FromCivId,e.ToCivId,e.Requested,e.Reserve,
            e.Available,e.Amount,e.PledgeEventId,e.TrustBefore,e.TrustAfter,e.Text));
        foreach(var e in map.CouncilLog)Relations.Add(Row(label,e.Year,e.At,e.Id,e.Kind,e.From,e.To,e.PlaceId,e.People,e.Food,e.Materials,e.Text));
        foreach(var e in map.Dispatches)Letters.Add(Row(label,e.Id,e.Sent,e.Due,e.Delivered,e.Sender,e.Addressee,e.DeliveredTo,e.PlaceId,e.Purpose));
        foreach(var e in map.Compacts)Terms.Add(Row(label,e.Id,e.Signed,e.PartyA,e.PartyB,e.Host,e.Guest,e.PlaceId,e.Principal,
            e.Balance,e.LastService,e.State));
        foreach(var local in map.Sectors)
        {
            string star=local==map?label:label+" · "+local.SunName;
            AuditFamily(star,local);AuditTrade(star,local);AuditRescue(star,local);
        }
        AuditFlights(label,map);
        Console.WriteLine($"CENTURY_OK world={label} days=36500 offices={offices} places={map.Places.Count} batch_ms={batch:F1} digest={map.Digest()}");
        return fast;
    }
    private static void Inspect(Observation s,World a,World b)
    {
        if(s.Chapter==7)InspectFlights(s,a,b);
        if(s.Map==StoryMap.Junction)InspectTrade(s,a,b);
        if(s.Map is StoryMap.Floodplain or StoryMap.Forest)InspectRescue(s,a,b);
        if(s.Map==StoryMap.Household)InspectFamily(a,b);
        if(s.Map==StoryMap.River)
        {
            var claims=a.Reports[0].Diplomacy.Where(e=>e.Kind=="Food").ToArray();
            Require(claims.Sum(e=>e.Requested)==87 && claims.Sum(e=>e.Amount)==65 &&
                b.Reports[0].Rows.Sum(r=>r.FoodSent)==0,"首轮对照");
            Require(a.NationById(4)?.Successor==0 && a.Dispatches.Any(m=>m.Addressee==4 && m.DeliveredTo==0) &&
                a.Compacts.Any(c=>c.PartyB==4 && c.Balance==0),"旧约未归还或信使失踪");
            Console.WriteLine("RIVER_OK requests=87 offered=65 reserve=101 blocked=0 charter=18 union=25 successor=0");
        }
    }
    private static void Checkpoints(Observation s)
    {
        long[] times=s.Map switch
        {
            StoryMap.Passage=>[1,32*D,52*D-1,52*D,52*D+1500,53*D,142*D,318*D,319*D,Y-1,Y,575*D,1076*D,1078*D,3*Y,6*Y],
            StoryMap.Crossing or StoryMap.Constellation=>[1,Y,438*D-1,438*D,876*D-1,876*D,3*Y,5*Y,8*Y,9*Y,10*Y,12*Y,14*Y],
            StoryMap.Floodplain=>[36*D-1,36*D,288*D-1,288*D,294*D,300*D,312*D,324*D-1,324*D,348*D,Y-1,Y,389*D,435*D,461*D,4*Y],
            StoryMap.Forest=>[36*D-1,36*D,156*D-1,156*D,162*D,168*D,180*D,192*D-1,192*D,204*D,252*D,275*D,312*D,Y-1,Y,4*Y],
            StoryMap.Junction=>[10*D-1,10*D,14*D,20*D,42*D,68*D,104*D-1,104*D,113*D,247*D,256*D,Y-1,Y,384*D-1,384*D,2*Y],
            StoryMap.Household=>[Y,2*Y-1,2*Y,3*Y,6*Y-1,6*Y,6*Y+4*D,18*Y-1,18*Y,24*Y-1,24*Y,40*Y,41*Y,57*Y-1,57*Y,65*Y],
            StoryMap.River=>[Y-1,Y,17*Y-1,17*Y,17*Y+90*D-1,17*Y+90*D,18*Y-1,18*Y,19*Y+1,24*Y,25*Y-1,25*Y,25*Y+90*D-1,25*Y+90*D],
            _=>s.Checkpoints.Take(6).SelectMany(y=>new[]{y*Y-1,y*Y}).ToArray()
        };
        Require(times.Length>=10,"断点不足");
        var archive=new SaveStore(Path.Combine(Target,s.Name+"样档"));
        var old=archive.List().Where(x=>x.Valid && !x.IsBackup).ToDictionary(x=>x.Name);
        foreach(bool alternate in new[]{false,true})
        {
            var world=s.Create(alternate);var expected=s.Create(alternate);
            long end=times.Max()+Y;
            expected.RunTo(end);
            var label=s.Name+(alternate?" B":" A");
            int n=0;
            foreach(long t in times.Order())
            {
                world.RunTo(t);
                var name=$"{label} · {++n:00}";
                var previous=old.GetValueOrDefault(name);
                // A fresh run has a new branch identity. The canonical sample
                // remains read-only on rebuild and must still replay identically.
                var slot=previous??archive.Save(world,name);
                var v=new SaveStore(Path.GetDirectoryName(archive.PathFor(slot.Id))!).Load(slot);
                Require(v.Digest()==world.Digest() && v.NextCommandId==world.NextCommandId &&
                    v.Logbook.SequenceEqual(world.Logbook) && v.Transmissions.SequenceEqual(world.Transmissions) &&
                    v.NextFlightEvent==world.NextFlightEvent && v.Embassy.SequenceEqual(world.Embassy) &&
                    v.Dispatches.SequenceEqual(world.Dispatches) && v.Compacts.SequenceEqual(world.Compacts) &&
                    v.People.SequenceEqual(world.People) && v.Biographies.SequenceEqual(world.Biographies) &&
                    v.WorkHistory.SequenceEqual(world.WorkHistory) && v.FamilyBooks.SequenceEqual(world.FamilyBooks) &&
                    v.Impacts.SequenceEqual(world.Impacts) && v.Defences.SequenceEqual(world.Defences) &&
                    v.Orders.SequenceEqual(world.Orders) && v.Waybills.SequenceEqual(world.Waybills) &&
                    v.Manufacturing.SequenceEqual(world.Manufacturing) && v.GoodsBook.SequenceEqual(world.GoodsBook),"磁盘瞬态偏差");
                v.RunTo(end);
                Require(v.Digest()==expected.Digest() && v.AnnualDigests.SequenceEqual(expected.AnnualDigests) &&
                    v.CouncilLog.SequenceEqual(expected.CouncilLog),"磁盘续跑偏差");
                Breaks.Add(Row(label,t,slot.Id,world.NextCommandId,world.Digest(),end,v.Digest(),true));
            }
        }
    }
}
