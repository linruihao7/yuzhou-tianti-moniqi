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
static string Cell(string s)=>s.Replace(',','，').Replace('\r',' ').Replace('\n',' ');
var initial=World.IceStory();
long start=initial.Ice!.Start;
long At(double day)=>start+(long)Math.Round(day*D);
World Fork(params (IceControl,int)[] orders)
{
    var w=Timeline.Copy(initial);
    foreach(var (key,value) in orders)w.SetIce(key,value);
    return w;
}
void Balance(IceMission m)
{
    Require(m.Generated==m.Draw+m.Curtailed+m.Battery&&m.Battery is >=0 and <=14,"power");
    Require(m.Deposit==m.Remaining+m.OnRover+m.InCapsule+m.Laboratory,"mass");
    Require(m.Cost==m.Reserved+m.Loaded+m.Expended+m.AboardMother+m.FreeProbe+m.LandingAssembly+m.CapsuleFree+m.Wreckage,"parts");
    Require(m.Reports.GroupBy(r=>(r.Receiver,r.Id)).All(g=>g.Count()==1),"duplicate");
    Require(m.FuelUsed<=m.Fuel&&m.LifeUsed<=m.Life&&m.Food>=m.ConsumedFood,"supply");
    Require(m.Researched==0||m.Returned>0&&m.Returned<m.Researched&&m.Laboratory>0,"lab");
    foreach(var r in m.Reports)
    {
        if(r.Received>0)Require(r.Sent>0&&r.Sent<r.Received,"instant delivery");
        if(r.Decoded>0)Require(r.Received>0&&r.Received<r.Decoded,"instant decode");
        if(r.Adopted>0)Require(r.Decoded>0&&r.Decoded<r.Adopted,"instant decision");
    }
}
string[] titles=["正常","断联","陡坡","灰帆","载人","共享","低电","失联","日照","等待","飞越","取消","维生不足","环绕","断电"];
var branches=new[]{Fork(),Fork((IceControl.Relay,0)),Fork((IceControl.Landing,1)),
    Fork((IceControl.Mission,(int)IceKind.Sample)),Fork((IceControl.Mission,(int)IceKind.Crew)),
    Fork((IceControl.Share,1)),Fork((IceControl.Rover,1)),Fork((IceControl.Rover,2)),Fork((IceControl.Rover,3)),
    Fork((IceControl.Window,10)),Fork((IceControl.Fuel,4)),Fork((IceControl.Risk,98)),
    Fork((IceControl.Mission,(int)IceKind.Crew),(IceControl.Life,10)),Fork((IceControl.Mission,(int)IceKind.Orbit)),Fork((IceControl.Power,0))};
var summary=new List<string>{"航次,任务,目标,结果,启航秒,抵达秒,返航窗口,到家秒,入库秒,地面剩余克,原始克,入库克,在车克,在舱克,调查方,合作方,覆盖,报告,姓名,居民,家族,工号,交班,返乡,摘要"};
var access=new List<string>{"航次,经过日,查看方,地区,已采集,已签收,已解译,采用,有效报告,水冰下限,水冰上限,矿物,坡度,近区分,远区分,推荐地,理由"};
var offers=new List<string>{"航次,秒,方案,目标,燃料,材料,分数,入选,原因"};
var evidence=new List<string>{"航次,原编号,接收方,地区,来源,水冰,矿物,坡度,误差,测量秒,发报秒,预计秒,收到秒,解译秒,采用秒,过期秒,投递次数,失效原因"};
var audit=new List<string>{"航次,经过日,累计材料,预留,已装载,消耗,母船,探测器,着陆器,独立采样舱,残骸,总电,用电,余电,弃电,燃料,已用燃料,口粮,已耗口粮,维生,已用维生,原始克,现场克,车上克,舱内克,入库克"};
for(int i=0;i<branches.Length;i++)
{
    var w=branches[i];var m=w.Ice!;string name=titles[i];
    foreach(double day in new double[]{0,1,4,5,80,82.5,85,87.5,88.5,91.5,94.5,98,102.5,103,105.6,109,111.5,123,196,198,220})
    {
        w.RunTo(At(day));Balance(m);
        audit.Add($"{name},{day},{m.Cost},{m.Reserved},{m.Loaded},{m.Expended},{m.AboardMother},{m.FreeProbe},{m.LandingAssembly},{m.CapsuleFree},{m.Wreckage},{m.Generated},{m.Draw},{m.Battery},{m.Curtailed},{m.Fuel},{m.FuelUsed},{m.Food},{m.ConsumedFood},{m.Life},{m.LifeUsed},{m.Deposit},{m.Remaining},{m.OnRover},{m.InCapsule},{m.Laboratory}");
        foreach(int civ in new[]{m.Owner,m.Ally})foreach(int site in new[]{0,1}){
            var r=m.Known(civ,site,w.Seconds);var d=m.Decision(civ);
            var relevant=m.Reports.Where(s=>s.Receiver==civ&&s.Site==site).ToArray();
            Require(r==null||r.Receiver==civ&&r.Decoded>0&&r.Decoded<=w.Seconds,"inspector leakage");
            access.Add($"{name},{day},{w.Civilizations[civ].Name},{m.Sites[site].Name},{relevant.Length},{relevant.Count(a=>a.Received>0)},{relevant.Count(a=>a.Decoded>0)},{relevant.Count(a=>a.Adopted>0)},{r?.Id},{r?.Low},{r?.High},{r?.Ore},{r?.Slope},{d.Near},{d.Far},{m.Sites[d.Site].Name},{Cell(d.Reason)}");
        }
    }
    Require(w.Digest()==Timeline.Copy(w).Digest(),"replay "+name);
    var p=m.Crew;
    summary.Add($"{name},{m.Kind},{m.TargetName},{m.Phase},{m.Launched},{m.Arrived},{m.ReturnWindow},{m.Returned},{m.Researched},{m.Remaining},{m.Deposit},{m.Laboratory},{m.OnRover},{m.InCapsule},{m.Sites[m.Decision(m.Owner).Site].Name},{m.Sites[m.Decision(m.Ally).Site].Name},{m.Coverage},{m.Reports.Count},{p?.Name},{p?.PersonId},{p?.Family},{p?.Worker},{p?.Duty},{p?.Returned},{w.Digest()}");
    offers.AddRange(m.Bids.Select(b=>$"{name},{b.At},{b.Kind},{b.Target},{b.Fuel},{b.Cost},{b.Score},{b.Chosen},{Cell(b.Reason)}"));
    evidence.AddRange(m.Reports.Select(r=>$"{name},{r.Id},{w.Civilizations[r.Receiver].Name},{r.Region},{r.Source},{r.Water},{r.Ore},{r.Slope},{r.Error},{r.Measured},{r.Sent},{r.Due},{r.Received},{r.Decoded},{r.Adopted},{r.Expires},{r.Attempts},{Cell(r.Failure)}"));
    if(i<=5){
        Csv(name+"事件",new[]{"序号,前项,经过日,秒,阶段,实体,事件"}.Concat(m.History.Select(h=>$"{h.Id},{h.Previous},{(h.At-start)/(double)D:F6},{h.At},{h.Phase},{h.Object.Code},{Cell(h.Text)}")));
        Csv(name+"足迹",new[]{"圈次,秒,观测源,地区,单元,完成,原因"}.Concat(m.Scans.Select(s=>$"{s.Pass},{s.At},{s.Source},{s.Region},{s.Cell},{s.Success},{Cell(s.Reason)}")));
        Csv(name+"车辙",new[]{"时刻,X,Z,电量,活动"}.Concat(m.Route.Select(t=>$"{t.At},{t.Point.X},{t.Point.Z},{t.Battery},{Cell(t.Reason)}")));
    }
    Console.WriteLine($"FLIGHT {name} phase={m.Phase} site={m.Decision(m.Owner).Site} sample={m.Laboratory} arrived={m.Arrived} events={m.History.Count}");
}
Csv("考察结果",summary);Csv("已知地图与选址",access);Csv("任务评分",offers);Csv("通信时序",evidence);Csv("物料电力与样品",audit);
var normal=branches[0].Ice!;var off=branches[1].Ice!;
Require(normal.Decision(normal.Owner).Site==1&&off.Decision(off.Owner).Site==0&&normal.Returned==off.Returned&&normal.Laboratory==off.Laboratory&&normal.Scans.SequenceEqual(off.Scans),"relay-only control");
Require(branches[2].Ice is {Phase:IcePhase.Wreck,Deployed:false}&&branches[3].Ice is {Target:5,Laboratory:4}&&branches[4].Ice is {Laboratory:2,Crew.Returned:>0},"flights");
Require(branches[5].Ice!.Decision(normal.Ally).Site==1&&branches[6].Ice!.Sampled==0&&branches[7].Ice!.Phase==IcePhase.Stranded&&branches[8].Ice!.Laboratory>0,"special");
Require(branches[9].Ice!.Launched>normal.Launched&&branches[10].Ice!.Kind==IceKind.Flyby&&branches[11].Ice!.Phase==IcePhase.Cancelled&&branches[12].Ice!.Phase==IcePhase.Cancelled&&branches[13].Ice!.Released==0&&branches[14].Ice!.Coverage==0,"planning");
var store=new SaveStore(Path.Combine(folder,"样档"));
var sample=Fork();
var slots=new List<string>{"经过日,世界秒,阶段,探测器,扫描,覆盖,发出,在途,签收,解译,采用,车上克,舱内克,入库克,推荐,世界摘要,样档SHA256"};
double[] times=[0,1,4,33,80.5,81.025,82.5,84.5,87.5,88.5,90,91.5,93.4,94.5,95.5,98.5,102,103,105.6,108.5,110,111.5,115,125,180,196,198];
foreach(double day in times)
{
    sample.RunTo(At(day));var m=sample.Ice!;
    var slot=store.Save(sample,"探冰 "+day);
    var read=store.Load(slot);
    Require(read.Digest()==sample.Digest()&&read.NextIceEvent==sample.NextIceEvent&&read.Ice!.Reports.SequenceEqual(m.Reports)&&read.Ice.Route.SequenceEqual(m.Route),"reload "+day);
    var reports=m.Reports;
    slots.Add($"{day},{sample.Seconds},{m.Phase},{m.Probe.Code},{m.ScanCount},{m.Coverage},{reports.Count(r=>r.Sent>0)},{reports.Count(r=>r.InTransit)},{reports.Count(r=>r.Received>0)},{reports.Count(r=>r.Decoded>0)},{reports.Count(r=>r.Adopted>0)},{m.OnRover},{m.InCapsule},{m.Laboratory},{m.Sites[m.Decision(m.Owner).Site].Name},{sample.Digest()},{Sha(store.PathFor(slot.Id))}");
    read.RunTo(At(220));Require(read.Digest()==branches[0].Digest(),"continuation "+day);
}
Csv("探冰落盘",slots);
Console.WriteLine($"SLOTS_OK count={times.Length} until=220");
var daily=Fork();var yearly=Fork();var full=Fork();full.Step(100*Y);
var years=new List<string>{"年,逐日,逐年,整段"};
for(int n=0;n<100;n++){
    for(int j=0;j<365;j++)daily.Step(D);
    yearly.Step(Y);
    string a=daily.AnnualDigests[^1],b=yearly.AnnualDigests[^1],c=full.AnnualDigests[daily.AnnualDigests.Count-1];
    Require(a==b&&b==c,"first divergence "+n);years.Add($"{daily.Year-1},{a},{b},{c}");
}
Require(full.Digest()==daily.Digest()&&daily.Digest()==yearly.Digest(),"hundred years");Csv("逐年重演",years);
for(int n=1;n<=3;n++){
    var repeat=World.IceStory();repeat.RunTo(start+100*Y);
    Require(repeat.Digest()==full.Digest()&&repeat.AnnualDigests.SequenceEqual(full.AnnualDigests),"fresh century");
    Console.WriteLine($"CENTURY run={n} digest={repeat.Digest()}");
}
var starts=new List<string>{"种子,观察至社会年,首发分钟,立项秒,出发港,目标,任务,阶段,入库克,原因,摘要"};
for(int seed=20261212;seed<=20261223;seed++)
{
    var x=new World(seed,new CivSettings(Primordial:true).Extend());
    x.Step(30*World.MillionYears);
    for(int n=0;n<750&&!x.Geological&&x.WeatherSatellite==null;n++)x.FinishYear();
    if(x.WeatherSatellite is {} star)
    {
        x.RunTo(star.Order.Ordered+9*Y);
        for(int n=0;n<50&&!x.Geological&&x.Ice==null;n++)x.FinishYear();
        if(x.Ice!=null&&!x.Ice.Finished)x.Step(220*D);
    }
    var m=x.Ice;
    string first=x.WeatherSatellite is {Launch:>0} sat?((sat.Launch-x.SocietyStart)*.3/Y).ToString("F1"):"";
    Require(x.NextCommandId==1,"player order in natural opening");
    string reason=m?.Reason??(x.Outpost==null?x.StationReason:x.IceReason);
    starts.Add($"{seed},{x.Year},{first},{m?.Start},{m?.Source.Code},{m?.TargetName},{m?.Kind},{m?.Phase},{m?.Laboratory},{Cell(reason)},{x.Digest()}");
    Console.WriteLine($"NATURAL {seed} year={x.Year} phase={m?.Phase} lab={m?.Laboratory} {reason}");
}
Csv("自然开局",starts);
Console.WriteLine("ICE_PROOF_OK");
