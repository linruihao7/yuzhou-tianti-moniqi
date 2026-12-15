using Cosmos.Core;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
static void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
static string Hash(string p)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)));
Console.WriteLine($"{World.BuildVersion} Core={Hash(typeof(World).Assembly.Location)}");
var a=new PortAddress(0,2,0,1);
var b=a with{Planet=3};
var c=a with{Town=9};
var first=Manifest.First(a,0,1,10);
var other=Manifest.First(b,0,1,10);
var again=first.Reuse(c,1,2,250);
var rebuilt=Manifest.First(c,1,1,300);
var enterprise=new[]{first,other,again,rebuilt};
if(enterprise.Select(t=>t.Trip).Distinct().Count()!=4||enterprise.Select(t=>t.Vessel).Distinct().Count()!=3||
   enterprise.Select(t=>t.Cargo).Distinct().Count()!=4||again.Vessel.Builder!=a||first.Source!=a)throw new Exception();
foreach(var item in enterprise)Console.WriteLine($"{item.Ordered}s  建造者 {item.Vessel.Builder.Code}  航次 {item.Trip}  货批 {item.Cargo}  签发政区 {item.BuilderCiv}");
const long D=World.DaySeconds,Y=World.YearSeconds;
World Start(bool tribe,int seed=20261212){
    var w=new World(seed,tribe?new CivSettings(Primordial:true).Extend():CivSettings.Partnership.Extend());
    if(tribe)w.Step(30*World.MillionYears);
    for(int i=0;i<750 && !w.Geological && w.WeatherSatellite==null;i++){
        w.FinishYear();
        if(i%30==0 && w.WeatherBids.Count!=0 && args.Length==0)Console.WriteLine($"year {w.Year} {w.WeatherReason} {string.Join("/",w.WeatherBids)}");
    }
    return w;
}
foreach(bool tribe in new[]{false,true}){
    var w=Start(tribe);
    Console.WriteLine($"tribe={tribe} year={w.Year} {w.WeatherReason} {string.Join("/",w.WeatherBids)}");
    if(w.WeatherSatellite is not {} m)continue;
    var bSide=Timeline.Copy(w);
    if(!bSide.Confirm(bSide.PreviewPort(PortControl.Weather,false)!))throw new Exception();
    for(int i=0;i<18 && w.NextWeatherEvent<long.MaxValue;i++){
        w.RunTo(w.NextWeatherEvent);
        bSide.RunTo(w.Seconds);
        Console.WriteLine($"{(w.Seconds-m.Order.Ordered)/(double)D:0.###}d {w.WeatherReason} B:{bSide.WeatherReason}");
        if(m.FirstDecision>0)break;
    }
    w.RunTo(m.Order.Ordered+111*D);bSide.RunTo(w.Seconds);
    foreach(var side in new[]{w,bSide}){
        var seen=side.WeatherSatellite!;
        Console.WriteLine($"day111 {side.WeatherLink} sailed={seen.LastSailed} risk={seen.LastRisk} damaged={seen.DamagedBoats} repair={seen.RepairCost} {side.WeatherReason}");
    }
    w.RunTo(m.Order.Ordered+Y);bSide.RunTo(w.Seconds);
    Console.WriteLine($"harvest={w.Reports[^1].Rows.Sum(r=>r.Harvest)} B={bSide.Reports[^1].Rows.Sum(r=>r.Harvest)} hash={w.Digest()}");
    if(Timeline.Copy(w).Digest()!=w.Digest()||Timeline.Copy(bSide).Digest()!=bSide.Digest())throw new Exception("replay");
}
if(args.Length==0)return;
var folder=Path.GetFullPath(args.Single());
Directory.CreateDirectory(folder);
var archive=Path.Combine(folder,"分歧前样档");
var disk=new SaveStore(archive);
var sample=Start(false);
WeatherFixtures.Run(sample);
var mission=sample.WeatherSatellite!;
long start=mission.Order.Ordered,end=start+100*Y;
var natural=new List<string>{"种子,首城,观察至社会年,首发模拟秒,首发距建村分钟,首次过境,首次收信,首次响应,首次实际留港,首年修船支出,发射结果,备注,世界摘要"};
for(int seed=20261212;seed<=20261223;seed++)
{
    var test=Start(true,seed);
    var site=test.Places.FirstOrDefault();
    string title=site==null?"无":test.Regions(site.PlanetId)[site.RegionId].Name;
    long kept=0;
    if(test.WeatherSatellite is {} sat)
    {
        long until=sat.Order.Ordered+Y;
        while(test.NextWeatherEvent<=until)
        {
            test.RunTo(test.NextWeatherEvent);
            if(sat.Sheltered && kept==0)kept=sat.Decision;
        }
        test.RunTo(until);
    }
    var s=test.WeatherSatellite;
    Require(test.NextCommandId==1,"unexpected input");
    string when=s is {Launch:>0}?((s.Launch-test.SocietyStart)/(double)Y*.3).ToString("0.0"):"";
    natural.Add($"{seed},{title},{test.Year},{s?.Launch},{when},{s?.FirstObserved},{s?.FirstReceived},{s?.FirstDecision},{kept},{s?.RepairCost},{(s is {Launch:>0}?"升空":"未发射")},{test.WeatherReason},{test.Digest()}");
    Console.WriteLine($"FREE seed={seed} launch={s?.Launch} minutes={when} received={s?.FirstReceived} held={kept}");
}
File.WriteAllLines(Path.Combine(folder,"自然开局.csv"),natural,new UTF8Encoding(true));
var original=Timeline.Copy(sample);original.RunTo(end);
var ramp=Timeline.Copy(sample);
for(int i=0;i<36500;i++)ramp.Step(D);
Require(ramp.Digest()==original.Digest() && ramp.AnnualDigests.SequenceEqual(original.AnnualDigests),"daily drift");
Console.WriteLine($"CENTURY 36500 days, 100 years digest={original.Digest()}");
var cut=Timeline.Copy(sample);
Require(cut.SetRoadClosed(mission.Order.BuilderCiv,mission.Order.Source.Region,4,true),"closure");
cut.Step(5*D);
Require(cut.WeatherSatellite is {Cancelled:true,Launch:0,Returned:8},"refused order");
Console.WriteLine("NO_LAUNCH "+cut.WeatherReason+" hash="+cut.Digest());
var ledger=new List<string>{"名称,模拟秒,货批,下个事件秒,预留,在途,已装,耗用,待检,残件,返还,总量,存档SHA256,重演摘要"};
var checks=new (string name,long offset)[]{
    ("仓内预留",0),("运输途中",3*D),("待发",10*D-1),("点火",10*D),("分离前",13*D-1),("分离",13*D),("入轨",16*D),
    ("返厂",18*D),("首过境",40*D),("传输",40*D+D/2),("收信",41*D),("决定",41*D+D/2),("实捕",111*D),("退役",8*Y+16*D)};
foreach(var (name,offset) in checks)
{
    sample.RunTo(start+offset);
    var slot=disk.Save(sample,name);
    var revived=disk.Load(slot);
    var m=revived.WeatherSatellite!;
    Require(m.Order==mission.Order && m.Next==mission.Next && revived.Digest()==sample.Digest(),name);
    int total=m.Reserved+m.Transit+m.Installed+m.Spent+m.Inspection+m.Wreckage+m.Returned;
    Require(total==m.Cost,"mass "+name);
    if(name=="首过境")
    {
        var quiet=disk.Load(slot);
        Require(quiet.Confirm(quiet.PreviewPort(PortControl.Weather,false)!),"quiet");
        var online=disk.Load(slot);
        foreach(var s in new[]{online,quiet}){
            s.RunTo(start+111*D);
            var q=s.WeatherSatellite!;
            Console.WriteLine($"SPLIT id={slot.Id} link={s.WeatherLink} sample={q.Observed} sent={q.Sent} received={q.Received} decoded={q.Decoded} decision={q.Decision} sea={q.SeaState} held={q.HeldBoats} sailed={q.LastSailed} damaged={q.DamagedBoats} repair={q.RepairCost} hash={s.Digest()}");
        }
        Require(quiet.WeatherSatellite!.DamagedBoats==1 && online.WeatherSatellite!.DamagedBoats==0,"ground");
    }
    revived.RunTo(start+9*Y);
    var compare=Timeline.ReplayAt(original,start+9*Y);
    Require(revived.Digest()==compare.Digest() && revived.AnnualDigests.SequenceEqual(compare.AnnualDigests),"continued "+name);
    ledger.Add($"{name},{slot.Seconds},{m.Order.Batch},{mission.Next},{mission.Reserved},{mission.Transit},{mission.Installed},{mission.Spent},{mission.Inspection},{mission.Wreckage},{mission.Returned},{total},{Hash(disk.PathFor(slot.Id))},{revived.Digest()}");
}
File.WriteAllLines(Path.Combine(folder,"货批与读档.csv"),ledger,new UTF8Encoding(true));
Console.WriteLine($"ARCHIVE_OK count={checks.Length} mass=8");
var star=new World(20261212,CivSettings.Constellation);
foreach(var sector in star.Sectors)
{
    double max=0;
    foreach(long at in new[]{0L,Y-1,Y,Y+1,40000000L*Y+12*D}){
        var r=OrbitalMotion.Position(at,0);
        var anchor=OrbitalFrame.At(sector,2,r);
        var port=anchor with{Anchor=new(0,1,0)};
        var local=anchor.Relative(default,port,default)*(1/anchor.Radius);
        max=Math.Max(max,(local-(r-port.Anchor)).Length);
        Require(OrbitalMotion.Position(at+OrbitalMotion.Period,0)==r,"phase");
    }
    Require(max<1e-12,"frame");
    Console.WriteLine($"FRAME {sector.SystemNumber} error={max} epochs=5");
}
Console.WriteLine("ORBIT_TRACE_OK");


