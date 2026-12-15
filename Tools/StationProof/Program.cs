using Cosmos.Core;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
string folder=Path.GetFullPath(args.Single());
string Sha(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
void Csv(string name,IEnumerable<string> rows)=>File.WriteAllLines(Path.Combine(folder,name+".csv"),rows,new UTF8Encoding(true));
static void Require(bool pass,string message){if(!pass)throw new InvalidDataException(message);}
const long D=World.DaySeconds,Y=World.YearSeconds;
Console.WriteLine($"CORE {World.BuildVersion} {Sha(typeof(World).Assembly.Location)}");
var original=World.StationStory();
long start=original.Outpost!.ProposedAt;
long Day(double d)=>start+(long)Math.Round(d*D);
var delay=Timeline.Copy(original);delay.SetStationSupply(StationSupply.Delayed);
string[] tags=["如期","延误","停供"];
var paths=new[]{Timeline.Copy(original),Timeline.Copy(delay),Timeline.Copy(delay)};
paths[2].RunTo(Day(49.5));paths[2].SetStationSupply(StationSupply.Stopped);
var finals=new List<string>{"历史,开工天数,温室启用秒,温室错过窗口,级别,成员在岗,成员在途,口粮,缩减服务,封存,研究,观测,发信,中转,摘要"};
for(int i=0;i<3;i++)
{
    var w=paths[i];
    var s=w.Outpost!;
    foreach(int day in new[]{55,70,124,184,260,370})
    {
        w.RunTo(Day(day));
        var late=s.Trips.First(t=>t.Part==StationPart.Greenhouse);
        finals.Add($"{tags[i]},{day},{s.OpenedAt},{late.Missed},{s.Level},{s.OnDuty},{s.InTransit},{s.Food},{s.Conserving},{s.Abandoned},{s.Research},{s.Observations},{s.Signals},{s.Throughput},{w.Digest()}");
    }
    Require(i==2?s.Abandoned && s.OnDuty+s.InTransit==0 && s.OpenedAt==0:s.OpenedAt>0 && s.Level==3,"scenario "+i);
    Require(w.Digest()==Timeline.Copy(w).Digest(),"branch replay "+i);
    Csv(tags[i]+"事件",new[]{"编号,前置,开工后日数,舱段,船次,内容"}.Concat(w.StationHistory.Select(e=>$"{e.Id},{e.Previous},{(e.At-start)/(double)D:F6},{s.Part(e.Part).Name},{e.TripId},{e.Text}")));
    Csv(tags[i]+"船次",new[]{"船次,船号,原城,出资文明,订单,货批,货类,部件,材料,口粮,错过窗口,泊位,发射,锁定,签收,返回,状态"}.Concat(
        s.Trips.Select(t=>$"{t.Id},{t.Vessel.Code},{t.Source.Code},{t.Manifest.BuilderCiv},{t.OrderId},{t.Manifest.Batch},{t.Kind},{s.Part(t.Part).Name},{t.Units},{t.Food},{t.Missed},{t.LastBerth},{t.Launched},{t.LockedAt},{t.Delivered},{t.Returned},{t.Phase}")));
    Csv(tags[i]+"轮班",new[]{"居民,姓名,工号,家乡,出发,到岗,返家,位置"}.Concat(s.Crew.Select(p=>$"{p.PersonId},{p.Name},{p.Worker},{p.Home},{p.Departed},{p.Started},{p.Returned},{p.Location}")));
    Csv(tags[i]+"收信",new[]{"序号,接收方,目标,测距,检验,采集,发报,预计送达,接收,解译,失效原因"}.Concat(s.Reports.Select(r=>$"{r.Number},{r.Receiver.Code},{r.Target},{r.Range},{r.Certified},{r.Measured},{r.Sent},{r.Due},{r.Received},{r.Decoded},{r.Failure}")));
    Console.WriteLine($"{tags[i]} opened={s.OpenedAt} closed={s.AbandonedAt} trips={s.Trips.Count} events={w.StationHistory.Count} rotations={s.Rotations} reports={s.Reports.Count}");
}
Require(paths[0].Outpost!.OpenedAt<paths[1].Outpost!.OpenedAt,"late greenhouse");
Csv("三条历史",finals);
var baseline=Timeline.Copy(delay);
baseline.Step(100*Y);
var daily=Timeline.Copy(delay);
var yearly=Timeline.Copy(delay);
var years=new List<string>{"年,逐日,逐年,整段"};
for(int n=0;n<100;n++)
{
    for(int j=0;j<365;j++)daily.Step(D);
    yearly.Step(Y);
    string a=daily.AnnualDigests[^1],b=yearly.AnnualDigests[^1],c=baseline.AnnualDigests[daily.AnnualDigests.Count-1];
    Require(a==b && b==c,"first diff "+n);
    years.Add($"{daily.Year-1},{a},{b},{c}");
}
Require(baseline.Digest()==daily.Digest() && daily.Digest()==yearly.Digest(),"century");
Csv("逐年重演",years);
for(int j=1;j<=3;j++){
    var replay=World.StationStory();replay.SetStationSupply(StationSupply.Delayed);replay.RunTo(start+100*Y);
    Require(replay.Digest()==baseline.Digest()&&replay.AnnualDigests.SequenceEqual(baseline.AnnualDigests),"fresh replay");
    Console.WriteLine($"CENTURY run={j} digest={replay.Digest()}");
}
var ledger=new List<string>{"开工后天数,起始城,合作城,实付,首城,合作者,候发在途,站内待装,已安装,备件,已耗,购粮,船粮,站粮,耗粮,累计发电,用电,储能,弃电,在岗,在途,级别,世界摘要,样档SHA256"};
var topology=new List<string>{"开工后天数,编号,舱段,订单,航次,朝向,压力区,状态,安装,通电,启用,容量,检修次数"};
var store=new SaveStore(Path.Combine(folder,"样档"));
var sample=Timeline.Copy(delay);
double[] moments=[0,3,6.25,7.2,7.8,12.5,20,28,35.25,49.5,52.3,52.6,59,61,63.25,63.75,64.2,64.8,65.1,65.8,66.8,67.8,68.8,69.6,108,124,180,183.5,318,365];
foreach(double day in moments)
{
    sample.RunTo(Day(day));var s=sample.Outpost!;
    var slot=store.Save(sample,"合港 "+day);
    var read=store.Load(slot);
    Require(read.Digest()==sample.Digest() && read.NextStationEvent==sample.NextStationEvent && read.StationHistory.SequenceEqual(sample.StationHistory),"reload "+day);
    var flying=s.Trips.Where(t=>t.Active && t.Delivered==0).ToArray();
    int mat=flying.Sum(t=>t.Units),food=flying.Sum(t=>t.Food);
    Require(s.Cost==s.Installed+s.Stored+s.UsedParts+s.Spares+mat && s.FoodCost==food+s.Food+s.Consumed &&
        s.Generated==s.UsedPower+s.Curtailed+s.Battery && s.InTransit==s.Trips.Sum(t=>t.Aboard) &&
        s.Trips.Where(t=>t.Berth>=0).GroupBy(t=>t.Berth).All(g=>g.Count()==1),"balance "+day);
    ledger.Add($"{day},{s.Source.Code},{s.Partner.Code},{s.Cost},{s.OwnerPaid},{s.PartnerPaid},{mat},{s.Stored},{s.Installed},{s.Spares},{s.UsedParts},{s.FoodCost},{food},{s.Food},{s.Consumed},{s.Generated},{s.UsedPower},{s.Battery},{s.Curtailed},{s.OnDuty},{s.InTransit},{s.Level},{sample.Digest()},{Sha(store.PathFor(slot.Id))}");
    topology.AddRange(s.Modules.Select(m=>$"{day},{m.Socket+1},{m.Name},{m.OrderId},{m.TripId},{m.Axis},{m.PressureZone},{m.Stage},{m.InstalledAt},{m.Powered},{m.OnlineAt},{m.Capacity},{m.RepairCount}"));
    read.RunTo(Day(370));Require(read.Digest()==paths[1].Digest(),"continuation "+day);
}
Csv("出资与落盘",ledger);Csv("舱段拓扑",topology);
Console.WriteLine($"SLOTS_OK count={moments.Length} until=370");
var natural=new List<string>{"种子,观察至社会年,首发分钟,立项秒,起始城,合作城,序号,样式,级别,温室启用,原因,摘要"};
for(int seed=20261212;seed<=20261223;seed++)
{
    var x=new World(seed,new CivSettings(Primordial:true).Extend());
    x.Step(30*World.MillionYears);
    for(int n=0;n<750 && !x.Geological && x.WeatherSatellite==null;n++)x.FinishYear();
    if(x.WeatherSatellite is {} star)
    {
        x.RunTo(star.Order.Ordered+9*Y);
        for(int n=0;n<50 && !x.Geological && x.Outpost==null;n++)x.FinishYear();
        if(x.Outpost!=null)x.Step(75*D);
    }
    var s=x.Outpost;
    string minutes=x.WeatherSatellite is {Launch:>0} m?((m.Launch-x.SocietyStart)*.3/Y).ToString("F1"):"";
    Require(x.NextCommandId==1,"unattended");
    natural.Add($"{seed},{x.Year},{minutes},{s?.ProposedAt},{s?.Source.Code},{s?.Partner.Code},{s?.Id.Serial},{s?.Style},{s?.Level},{s?.OpenedAt},{x.StationReason},{x.Digest()}");
    Console.WriteLine($"NATURAL {seed} year={x.Year} level={s?.Level} {x.StationReason}");
}
Csv("自然开局",natural);
Console.WriteLine("STATION_PROOF_OK");
