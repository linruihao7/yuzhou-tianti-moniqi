using Cosmos.Core;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
static string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
static void Need(bool ok,string key){if(!ok)throw new InvalidDataException(key);}
const long D=World.DaySeconds,Y=World.YearSeconds;
string folder=Path.GetFullPath(args.Single());
var utf=new UTF8Encoding(true);
void Csv(string name,List<string> lines)=>File.WriteAllLines(Path.Combine(folder,name+".csv"),lines,utf);
World Fresh(int seed,bool tribe=false)
{
    var w=new World(seed,tribe?new CivSettings(Primordial:true).Extend():CivSettings.Partnership.Extend());
    if(tribe)w.Step(30*World.MillionYears);
    for(int i=0;i<750&&!w.Geological&&w.WeatherSatellite==null;i++)w.FinishYear();
    return w;
}
Console.WriteLine($"CORE {World.BuildVersion} {Sha(typeof(World).Assembly.Location)}");
var initial=Fresh(20261212);
long start=initial.WeatherSatellite!.Order.Ordered;
long orbit=start+16*D;
var baseline=Timeline.Copy(initial);
baseline.RunTo(start+100*Y);
var hashes=new List<string>{"社会年,逐日推进,按年推进,整段推进"};
for(int n=0;n<3;n++)
{
    var test=Fresh(20261212);
    test.RunTo(start+100*Y);
    Need(baseline.Digest()==test.Digest()&&baseline.AnnualDigests.SequenceEqual(test.AnnualDigests),"fresh replay");
    Console.WriteLine($"PRESET pass={n+1} reports={test.Reports.Count} digest={test.Digest()}");
}
var daily=Timeline.Copy(initial);
var annual=Timeline.Copy(initial);
for(int n=1;n<=100;n++)
{
    for(int j=0;j<365;j++)daily.Step(D);
    annual.Step(Y);
    string a=daily.AnnualDigests[^1],b=annual.AnnualDigests[^1],c=baseline.AnnualDigests[daily.AnnualDigests.Count-1];
    hashes.Add($"{daily.Year-1},{a},{b},{c}");Need(a==b&&b==c,"first divergence "+n);
}
Need(daily.Digest()==baseline.Digest()&&annual.Digest()==baseline.Digest(),"century");
Csv("百年逐年对照",hashes);
Console.WriteLine($"REPLAY_OK days=36500 years=100 first_diff=none {daily.Digest()}");

var store=new SaveStore(Path.Combine(folder,"样档"));
var ledger=new List<string>{"边界,模拟秒,货批,支出,气象转入,已耗用,预留,在途,在役与货舱,回收入库,发报,收报,已勘图,摘要,样档SHA256"};
var slots=new (string label,long when)[]{
    ("立项",start),("点火",start+10*D),("级间分离",start+13*D),("首星入轨",orbit),
    ("通信星",orbit+120*D),("测绘星",orbit+150*D),("发报",orbit+153*D),
    ("验收图件",orbit+160*D),("探路船",orbit+180*D),("日暴前",orbit+210*D-1),
    ("停机",orbit+210*D),("失信",orbit+210*D+1),("维修",orbit+230*D),
    ("分离前",orbit+300*D-1),("探测器脱离",orbit+300*D),("独立绕飞",orbit+360*D),
    ("通信退役",orbit+850*D),("清理船",orbit+860*D),("入舱",orbit+880*D),("返港",orbit+890*D),
    ("第二次签收",orbit+1650*D),("气象退役",orbit+2920*D),("末次入库",orbit+2960*D)};
var compare=Timeline.Copy(initial);compare.RunTo(start+9*Y);
var w=Timeline.Copy(initial);
foreach(var (name,time) in slots)
{
    w.RunTo(time);
    var slot=store.Save(w,name);
    var read=store.Load(slot);
    Need(w.Digest()==read.Digest()&&read.NextSurveyEvent==w.NextSurveyEvent&&read.SurveyHistory.SequenceEqual(w.SurveyHistory),"reload "+name);
    int inherited=w.WeatherCollectedAt==0?0:2;
    int cargo=w.SurveyFleet.Sum(c=>c.Parts+c.InHold);
    Need(w.SurveyCost+inherited==cargo+w.SurveySpent+w.SurveyReserved+w.SurveyLoaded+w.Salvaged,"ledger "+name);
    ledger.Add($"{name},{time},{w.WeatherSatellite!.Order.Cargo},{w.SurveyCost},{inherited},{w.SurveySpent},{w.SurveyReserved},{w.SurveyLoaded},{cargo},{w.Salvaged},{w.SurveySent},{w.SurveyReceived},{w.ChartedRegions},{w.Digest()},{Sha(store.PathFor(slot.Id))}");
    read.RunTo(start+9*Y);
    Need(read.Digest()==compare.Digest()&&read.AnnualDigests.SequenceEqual(compare.AnnualDigests),"continued "+name);
}
Csv("落盘和物料",ledger);
var history=new List<string>{"事件号,前一事件,入轨后天数,实体编号,航次,记录"};
history.AddRange(w.SurveyHistory.Select(e=>$"{e.Number},{e.Previous},{(e.At-orbit)/(double)D:0.000000},{e.Id.Code},{e.Sortie},{e.Text}"));
Csv("事件",history);
var index=new List<string>{"编号,名称,货批,所属母船,目标星,出发秒,分离秒,抵达秒,退役秒,收集秒,签收秒,状态"};
index.AddRange(w.SurveyFleet.Select(c=>$"{c.Id.Code},{c.Name},{c.Order.Cargo},{c.Parent?.Code},{c.Target},{c.Launch},{c.Release},{c.Arrival},{c.RetiredAt},{c.CollectedAt},{c.DeliveredAt},{c.Status}"));
Csv("航天器",index);
var mail=new List<string>{"信号,发送者,地区,采集秒,发送秒,预计抵达,收到秒,解译秒,中断原因"};
mail.AddRange(w.SurveyMail.Select(m=>$"{m.Number},{m.Sender.Code},{m.Region},{m.Measured},{m.Sent},{m.Due},{m.Received},{m.Decoded},{m.Failure}"));
Csv("收报",mail);
Console.WriteLine($"SLOTS_OK count={slots.Length} sent={w.SurveySent} received={w.SurveyReceived} regions={w.ChartedRegions} spent={w.SurveyCost} salvage={w.Salvaged} hash={compare.Digest()}");
var natural=new List<string>{"种子,观察至社会年,建村至首发分钟,首发秒,预警决策秒,通信星秒,测绘星秒,探路船秒,释放秒,探测器抵达秒,已勘图,已送达,支出,已回收,进展或原因,摘要"};
for(int seed=20261212;seed<=20261223;seed++)
{
    var x=Fresh(seed,true);
    if(x.WeatherSatellite is {} m)x.RunTo(m.Order.Ordered+9*Y);
    var weather=x.WeatherSatellite;
    var probe=x.Survey(OrbitalPart.Probe);
    var scout=x.Survey(OrbitalPart.Scout);
    string minutes=weather is {Launch:>0}?((weather.Launch-x.SocietyStart)*.3/Y).ToString("0.0"):"";
    Need(x.NextCommandId==1,"manual input");
    natural.Add($"{seed},{x.Year},{minutes},{weather?.Launch},{weather?.FirstDecision},{x.Survey(OrbitalPart.Radio)?.Launch},{x.Survey(OrbitalPart.Mapper)?.Launch},{scout?.Launch},{probe?.Release},{probe?.Arrival},{x.ChartedRegions},{x.SurveyReceived},{x.SurveyCost},{x.Salvaged},{(weather is {Launch:>0}?x.SurveyReason:x.WeatherReason)},{x.Digest()}");
    Console.WriteLine($"NATURAL {seed} minutes={minutes} target={probe?.Target} regions={x.ChartedRegions} salvage={x.Salvaged}");
}
Csv("自然开局",natural);
Console.WriteLine("SURVEY_PROOF_OK");
