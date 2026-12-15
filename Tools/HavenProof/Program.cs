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
var initial=World.HavenStory();
long start=initial.Haven!.Start;
var store=new SaveStore(Path.Combine(folder,"样档"));
var tables=new Dictionary<string,List<string>>();
List<string> Table(string key,string fields)=>tables[key]=[fields];
var accounts=Table("人口收支","情景,世界秒,年,期初,离开地表,出生,离世,返回地表,在外,在途,人数");
var totals=Table("货物与能流","情景,经过日,母港拨粮,收成,库存粮,船载粮,用粮,母港拨件,本地制件,库存件,船载件,用件,发电,耗电,弃电,储电,级别,容量,在城,当班,在途,候补,停建,缺修,自治,合作,方向,消息,依据");
var ports=Table("聚落","情景,经过日,编号,聚落,定位,仓棚,居民,在场,当班,粮,件,需求粮,需求件,配给,矿源,已采,农收,科研,理由");
var family=Table("家谱","情景,编号,姓名,代,父,母,伴侣,祖籍,出生地,出生秒,离世秒,居所,上一住处,实际位置,工作,累计班次,最近船票");
var residence=Table("住户追踪","情景,经过日,编号,姓名,居所,位置,岗位,候补,舱,船票,年龄,在岗");
var log=Table("家庭与事件","情景,序号,前置,世界秒,经过日,聚落,居民,船票,事件,说明");
var cargo=Table("航班交割","情景,航次,船号,船籍,来自,前往,类型,乘员,粮,件,运价,开单秒,离港秒,候泊秒,对接秒,交付秒,泊位,阶段");
var orders=Table("供需","情景,世界秒,目的地,需粮,需件,可用,运价,航次,理由");
var letters=Table("来信","情景,编号,议案,发信地,收信地,发信秒,预计秒,收信秒,执行秒,旧合同,说明,失败");
var supply=Table("构件去向","情景,原始运单,实际签收,入舱,余存,转运,消耗");
var modules=Table("舱史","情景,舱,式样,来货航次,材料,建造秒,安装秒,投用秒,阶段,床位,住户,维修,来源与用量");
var slots=Table("旋城落盘","情景,经过日,世界秒,级别,出生,离世,在场,在途,航次,摘要,文件,SHA256");
var routes=Table("方向对照","条件,初始,方向,首选分数,次选,次选分数,转向,理由");
var endings=Table("情景对照","情景,年份,级别,首代,二代,三代,离港,出生,离世,返乡,在外,在途,航次,通勤,拥堵,最高排队,议案,自治,结局摘要");
var starts=Table("自然开局","种子,社会年,首发分钟,工业,旋城,等级,出生,离世,方向,历史方向,结论,摘要");
var annual=Table("逐年重演","年,逐日,逐年,整段");
var sectors=Table("星系收支","场景,星系,星系数,地区,文明,年,秒,离港,出生,离世,返回,在外,在途,货物,历史,世界摘要,重演摘要");
void Balance(HavenProgram a,string name)
{
    int last=0;
    foreach(var r in a.Balances)
    {
        int now=r.Opening+r.Departures+r.Births-r.Deaths-r.Returns;
        Require(r.Opening==last&&now==r.Present+r.InTransit,$"{name} population at {r.At}");
        accounts.Add($"{name},{r.At},{(r.At-a.Start)/Y},{r.Opening},{r.Departures},{r.Births},{r.Deaths},{r.Returns},{r.Present},{r.InTransit},{now}");last=now;
    }
    Require(last==a.Present+a.InTransit&&last==a.Departures+a.Births-a.Deaths-a.Returns,name+" closing");
}
int samples=0;
void Audit(World w,string label,bool record)
{
    samples++;
    var a=w.Haven!;long d=(w.Seconds-a.Start)/D;
    string mark=label+" at "+d;
    Require(a.People.Count(p=>p.Alive&&p.Location!=0)==a.Present+a.InTransit&&
        a.Present+a.InTransit==a.Departures+a.Births-a.Deaths-a.Returns,"individual population "+mark);
    Require(a.People.Count(p=>p.Alive)==a.Sites.Sum(s=>s.Residents)&&
        a.People.Select(p=>p.Id).Distinct().Count()==a.People.Count,"resident count "+mark);
    int g=a.Sites.Sum(s=>s.Food),f=a.Traffic.Where(t=>t.Loaded).Sum(t=>t.Food);
    int b=a.Sites.Sum(s=>s.Parts),p=a.Traffic.Where(t=>t.Loaded).Sum(t=>t.Parts);
    Require(a.ImportedFood+a.Harvest==g+f+a.Consumed,"food "+mark);
    Require(a.ImportedParts+a.LocalParts==b+p+a.UsedParts,$"parts {mark} {a.ImportedParts}+{a.LocalParts} vs {b}+{p}+{a.UsedParts}");
    Require(a.Generated==a.Draw+a.Battery+a.Curtailed,"energy "+mark);
    Require(a.Modules.All(m=>m.Occupants<=m.Capacity),"cabins "+mark);
    var ships=new HashSet<int>();var docks=new HashSet<(int,int)>();var active=new HashSet<int>();
    foreach(var t in a.Traffic)
    {
        Require(ships.Add(t.Ship)&&t.Vessel==a.Ships[t.Ship-1].Vessel&&a.Ships[t.Ship-1].Flight==t.Id,"double booked "+mark);
        Require(t.Berth<0||docks.Add((t.To,t.Berth)),"berth "+mark);
        if(t.Person>0&&t.Departed>0)
            Require(active.Add(t.Person)&&a.Person(t.Person) is {Location:-1,Alive:true} rider&&rider.Ticket==t.Id,"passenger "+mark);
    }
    Require(active.Count==a.InTransit,"aboard "+mark);
    foreach(var s in a.Sites)
    {
        var holds=a.Traffic.Where(t=>t.From==s.Id&&t.Leg==HavenLeg.Reserved);
        Require(s.Food>=holds.Sum(t=>t.Food)&&s.Parts>=holds.Sum(t=>t.Parts),"overbook "+mark);
        Require(s.Population==a.People.Count(r=>r.Alive&&r.Location==s.Id)&&s.Workers==a.People.Count(r=>r.Location==s.Id&&r.OnDuty),"site "+mark);
        if(record)ports.Add($"{label},{d},{s.Id},{Cell(s.Name)},{s.Role},{s.Stores},{s.Residents},{s.Population},{s.Workers},{s.Food},{s.Parts},{s.NeedFood},{s.NeedParts},{s.Rations},{s.Ore},{s.Mined},{s.Harvest},{s.Research},{Cell(s.Reason)}");
    }
    if(!record)return;
    totals.Add($"{label},{d},{a.ImportedFood},{a.Harvest},{g},{f},{a.Consumed},{a.ImportedParts},{a.LocalParts},{b},{p},{a.UsedParts},{a.Generated},{a.Draw},{a.Curtailed},{a.Battery},{a.Level},{a.Capacity},{a.Population},{a.OnDuty},{a.InTransit},{a.Waiting},{a.ExpansionPaused},{a.MaintenanceDue},{a.Autonomous},{a.Cooperation},{a.Route},{a.Letters.Count},{Cell(a.Reason)}");
    foreach(var r in a.People)residence.Add($"{label},{d},{r.Id},{r.Name},{r.Home},{r.Location},{Cell(r.Job)},{r.Waiting},{r.Module},{r.Ticket},{r.Age(w.Seconds)},{r.OnDuty}");
}
void Save(World w,string name)
{
    var a=w.Haven!;var d=(w.Seconds-a.Start)/D;
    var slot=store.Save(w,"旋城 "+name+" "+d);string path=store.PathFor(slot.Id);
    var read=store.Load(slot);Require(read.Digest()==w.Digest()&&read.AnnualDigests.SequenceEqual(w.AnnualDigests),"disk "+name+" "+d);
    slots.Add($"{name},{d},{w.Seconds},{a.Level},{a.Births},{a.Deaths},{a.Present},{a.InTransit},{a.Flights.Count},{w.Digest()},{Path.GetFileName(path)},{Sha(path)}");
}
var cases=new (string Name,int Days,(int Day,HavenControl Key,int Value)[] Changes)[]
{
    ("三代",60*365,[]),("断件",3400,[(1095,HavenControl.Parts,0)]),
    ("复工",6100,[(1095,HavenControl.Parts,0),(3285,HavenControl.Parts,1)]),
    ("封港",2900,[(1095,HavenControl.Supply,0),(2200,HavenControl.Supply,1)]),
    ("有议席",2600,[(1095,HavenControl.Representation,1),(1095,HavenControl.Parts,0)]),
    ("失联",2400,[(1095,HavenControl.Parts,0),(1202,HavenControl.Signal,0),(1600,HavenControl.Signal,1)]),
    ("维生",1700,[(1095,HavenControl.Life,0),(1310,HavenControl.Life,1)]),
    ("缺水",1600,[(500,HavenControl.Water,0),(1100,HavenControl.Water,1)]),
    ("高运价",1600,[(500,HavenControl.Freight,9),(1100,HavenControl.Freight,0)]),
    ("改线",1700,[(125,HavenControl.Protection,1),(360,HavenControl.Protection,0),(550,HavenControl.Freight,9)]),
    ("留城",48*365,[(40*365,HavenControl.Protection,1)]),
    ("返乡",48*365,[(42*365-10,HavenControl.Life,0),(46*365,HavenControl.Life,1)])
};
foreach(var run in cases)
{
    var w=Timeline.Copy(initial);var a=w.Haven!;
    string name=run.Name;
    long end=start+run.Days*D;
    int pointer=0,peak=0;
    var saveDays=new HashSet<long>(name switch{
       "三代"=>[0,1,2,5,6,7,8,30,60,90,120,151,240,245,365,390,481,7665,8760,13870,15695,16428,16450],
       "断件"=>[1095,1201,1207,1208,1387,1470,1560,1654],
       "复工"=>[3285,3370],"失联"=>[1203],"改线"=>[370],_=>[]});
    // Capture common points in every history so the gallery never interpolates missing balances.
    long[] marks=[0,1,2,6,7,8,30,60,90,120,240,245,365,390,500,1095,1201,1207,1208,1380,1390,1470,1560,1654,1701,2190,2380,2530,2830,3285,3368,3370,3390,3630,4320,5000,5700,6000,8760,13870,14600,15320,15695,16425,16428,16450,17520];
    int mark=0;
    long previous=-99;int lastPeople=-1,lastLevel=-1;
    while(true)
    {
        var d=(w.Seconds-start)/D;
        while(pointer<run.Changes.Length&&d==run.Changes[pointer].Day)
        {
            var c=run.Changes[pointer++];w.SetHaven(c.Key,c.Value);
        }
        bool save=saveDays.Remove(d);
        bool common=mark<marks.Length&&marks[mark]==d;
        if(common)mark++;
        bool record=common||save||d==run.Days||d-previous>=(d<480?5:d<3800?30:180)||a.Level!=lastLevel||a.Balances.Count!=lastPeople;
        Audit(w,name,record);
        peak=Math.Max(peak,a.Traffic.Count(t=>t.Leg==HavenLeg.Queue));
        if(record){previous=d;lastPeople=a.Balances.Count;lastLevel=a.Level;}
        if(save)Save(w,name);
        if(w.Seconds>=end)break;
        long next=Math.Min(end,Math.Min(w.NextHavenEvent,w.Seconds+Y));
        if(saveDays.Count>0)next=Math.Min(next,start+saveDays.Min()*D);
        if(mark<marks.Length)next=Math.Min(next,start+marks[mark]*D);
        if(pointer<run.Changes.Length)next=Math.Min(next,start+run.Changes[pointer].Day*D);
        Require(next>w.Seconds,"progress "+name);w.RunTo(next);
    }
    Require(pointer==run.Changes.Length&&saveDays.Count==0,"bad command "+name);
    Balance(a,name);
    var check=Timeline.ReplayAt(w,w.Seconds);
    Require(check.Digest()==w.Digest()&&check.AnnualDigests.SequenceEqual(w.AnnualDigests),"replay "+name);
    foreach(var r in a.People)
        family.Add($"{name},{r.Id},{r.Name},{r.Generation},{r.Father},{r.Mother},{r.Partner},{r.Origin},{r.Birthplace},{r.Born},{r.Died},{r.Home},{r.PreviousHome},{r.Location},{Cell(r.Job)},{r.Shifts},{r.Ticket}");
    foreach(var e in a.History)
    {
        Require(e.Id==e.Previous+1&&e.At>=start,"event chain");
        log.Add($"{name},{e.Id},{e.Previous},{e.At},{(e.At-start)/D},{e.Site},{e.Person},{e.Flight},{e.Kind},{Cell(e.Text)}");
    }
    foreach(var t in a.Flights)
    {
        Require(t.Leg!=HavenLeg.Arrived||t.Ordered<t.Departed&&t.Departed<t.Locked&&t.Locked<t.Arrived,"flight order");
        cargo.Add($"{name},{t.Id},{t.Ship},{t.Vessel.Code},{t.From},{t.To},{t.Type},{t.Person},{t.Food},{t.Parts},{t.Freight},{t.Ordered},{t.Departed},{t.Queued},{t.Locked},{t.Arrived},{t.Berth},{t.Leg}");
    }
    foreach(var e in a.Requests)orders.Add($"{name},{e.At},{e.Site},{e.Food},{e.Parts},{e.Available},{e.Freight},{e.Flight},{Cell(e.Reason)}");
    foreach(var e in a.Letters)
    {
        Require((e.Received==0||e.Received>=e.Due)&&(e.Adopted==0||e.Received!=0&&e.Adopted>e.Received&&e.Failure==""),"early letter");
        letters.Add($"{name},{e.Id},{e.Pact},{e.From},{e.To},{e.Sent},{e.Due},{e.Received},{e.Adopted},{e.Contracts},{Cell(e.Text)},{Cell(e.Failure)}");
    }
    foreach(var m in a.Modules)
    {
        Require(m.Units==3&&m.Lots.All(l=>l.Units>0&&a.Flight(l.Flight) is {Arrived:>0,To:1} from&&from.Arrived<=m.StartedAt),name+" bill of materials");
        Require(m.StartedAt<m.InstalledAt&&m.InstalledAt<m.OnlineAt,"installation order");
        string sources=string.Join(" / ",m.Lots.Select(l=>l.Flight+" × "+l.Units));
        modules.Add($"{name},{m.Level},{m.Style},{m.Flight},{m.Units},{m.StartedAt},{m.InstalledAt},{m.OnlineAt},{m.Stage},{m.Capacity},{m.Occupants},{m.Repairs},{sources}");
    }
    var origin=a.Flights.Where(t=>t.To==1&&t.Arrived>0&&t.Parts>0).ToDictionary(t=>t.Id);
    var onboard=a.Flights.Where(t=>t.From==1).SelectMany(t=>t.Lots).ToArray();
    foreach(var e in origin.Values)
    {
        int Count(IEnumerable<HavenLot> lots)=>lots.Where(l=>l.Flight==e.Id).Sum(l=>l.Units);
        int installed=Count(a.Modules.SelectMany(m=>m.Lots)),left=Count(a.Stock),outbound=Count(onboard),used=Count(a.Maintenance);
        Require(e.Parts==installed+left+outbound+used,$"lot {name}:{e.Id} amount {e.Parts} installed {installed} left {left} departed {outbound} spent {used}");
        supply.Add($"{name},{e.Id},{e.Parts},{installed},{left},{outbound},{used}");
    }
    Require(a.Stock.Sum(l=>l.Units)==a.Parts&&a.Stock.Concat(onboard).Concat(a.Maintenance).All(l=>origin.ContainsKey(l.Flight)),name+" manifests");
    int trips=a.Flights.Count(t=>t.Type==HavenTrip.Commute),congestion=a.Requests.Count(r=>r.Flight<=0);
    var fate=a.Person(a.Grandchild);
    if(name=="三代")Require(a.Births>=2&&a.Person(a.Founder) is {Alive:false}&&fate!=null&&trips>0&&a.Modules.Count==3,"family");
    if(name=="断件")Require(a.Autonomous&&a.ExpansionPaused&&a.MaintenanceDue,"shortage");
    if(name=="复工")Require(a.Cooperation&&!a.Autonomous&&a.Letters.Any(l=>l.Pact==HavenPact.Reconnect&&l.Adopted>0),"reopen");
    if(name=="有议席")Require(!a.Autonomous&&a.Letters.Any(l=>l.Pact==HavenPact.Appeal),"appeal");
    if(name=="失联")Require(a.Letters.Any(l=>l.Failure!=""&&l.Adopted==0),"lost");
    endings.Add($"{name},{run.Days/365d:F2},{a.Level},{a.Founder},{a.Child},{a.Grandchild},{a.Departures},{a.Births},{a.Deaths},{a.Returns},{a.Present},{a.InTransit},{a.Flights.Count},{trips},{congestion},{peak},{a.Letters.Count},{a.Autonomous},{w.Digest()}");
    Console.WriteLine($"STORY {name} L={a.Level} births={a.Births} deaths={a.Deaths} transit={a.InTransit} flights={a.Flights.Count} commutes={trips} deferred={congestion} peak={peak} letters={a.Letters.Count} home={fate?.Home} style={string.Join('/',a.Modules.Select(m=>m.Style))}");
}
var prefs=new (HavenControl Key,int Value)[]{(HavenControl.Life,0),(HavenControl.Freight,0),(HavenControl.Freight,1),(HavenControl.Freight,9),(HavenControl.Power,0),(HavenControl.Prospect,1),(HavenControl.Protection,1)};
for(int i=0;i<prefs.Length;i++)
{
    var w=Timeline.Copy(initial);var a=w.Haven!;w.RunTo(start+500*D);
    var cfg=prefs[i];var before=a.Route;
    w.SetHaven(cfg.Key,cfg.Value);w.RunTo(start+600*D);
    var choice=a.Choices[^1];var current=choice.Route;
    var second=choice.Candidates.Where(c=>c.Route!=current).MaxBy(c=>c.Score)!;
    Require((int)current==i,$"preference {i} got {current}");
    w.SetHaven(cfg.Key,cfg.Key==HavenControl.Freight?2:1-cfg.Value);
    if(current!=HavenRoute.Ecology)w.SetHaven(HavenControl.Protection,1);else w.SetHaven(HavenControl.Prospect,1);
    w.RunTo(start+800*D);
    Require(a.Route!=current,"stuck route "+current);
    routes.Add($"{cfg.Key}={cfg.Value},{before},{current},{choice.Candidates[i].Score},{second.Route},{second.Score},{a.Route},{Cell(choice.Reason)}");
}
Console.WriteLine($"LEDGER_OK samples={samples} slots={slots.Count-1} cases={cases.Length} routes={routes.Count-1}");
var daily=Timeline.Copy(initial);var yearly=Timeline.Copy(initial);var full=Timeline.Copy(initial);
full.Step(100*Y);
for(int n=0;n<100;n++){
    for(int j=0;j<365;j++)daily.Step(D);
    yearly.Step(Y);
    string a=daily.AnnualDigests[^1],b=yearly.AnnualDigests[^1],c=full.AnnualDigests[daily.AnnualDigests.Count-1];
    Require(a==b&&b==c,"first divergence "+n);annual.Add($"{daily.Year-1},{a},{b},{c}");
}
Require(daily.Digest()==yearly.Digest()&&daily.Digest()==full.Digest(),"hundred years");
for(int n=1;n<=3;n++){
    var repeat=World.HavenStory();repeat.RunTo(start+100*Y);
    Require(repeat.Digest()==full.Digest()&&repeat.AnnualDigests.SequenceEqual(full.AnnualDigests),"fresh century");
    Console.WriteLine($"CENTURY run={n} digest={repeat.Digest()}");
}
foreach(var (count,preset) in new[]{(1,CivSettings.Partnership.Extend(15)),(2,CivSettings.Crossing.Extend(15,StoryMap.Crossing)),(3,CivSettings.Constellation.Extend(15,StoryMap.Constellation))})
{
    var w=new World(20261212,preset);var replay=new World(20261212,preset);
    int civs=w.Sectors.Sum(s=>s.Civilizations.Count(c=>c.Alive));
    Require(w.SystemCount==count&&civs==count*2,"sector preset");
    int tally=w.PopulationAcrossStars;
    int NetOrbit()=>w.Sectors.Sum(s=>(s.Haven?.Births??0)-(s.Haven?.Deaths??0));
    for(int i=0;i<188;i++){
        int last=NetOrbit();w.Step(Y);
        tally+=w.Sectors.Sum(s=>s.Reports[^1].Rows.Sum(r=>r.Births-r.Deaths))+NetOrbit()-last;
        Require(tally==w.PopulationAcrossStars,$"all births and deaths, stars {count} y{i+1}");
        foreach(var s in w.Sectors)if(s.Haven!=null)Audit(s,$"{count}系-{s.SystemNumber}",false);
    }
    replay.Step(188*Y);
    int people=0;
    foreach(var s in w.Sectors)
    {
        var other=replay.Sector(s.SystemNumber);var a=s.Haven;
        string id=$"{count}系-{s.SystemNumber}";
        Require(s.Seconds==w.Seconds&&s.AnnualDigests.SequenceEqual(other.AnnualDigests)&&s.Digest()==other.Digest(),"sector "+id);
        Require(a!=null,"missing society "+id+" "+s.HavenReason);
        Balance(a!,id);Audit(s,id,true);
        people+=s.Civilizations.Sum(c=>c.Population)+s.InFlightPopulation+s.LandingPopulation+a!.Present+a.InTransit;
        sectors.Add($"{id},{s.SystemNumber},{count},{w.TotalDistricts},{civs},188,{s.Seconds},{a.Departures},{a.Births},{a.Deaths},{a.Returns},{a.Present},{a.InTransit},{a.Flights.Count},{a.History.Count},{s.Digest()},{other.Digest()}");
    }
    Require(people==w.PopulationAcrossStars,"population across stars");
    Console.WriteLine($"SECTOR_OK stars={count} civilizations={civs} districts={w.TotalDistricts} headcount={people} replay=True");
}
for(int seed=20261212;seed<=20261223;seed++)
{
    var w=new World(seed,new CivSettings(Primordial:true).Extend(15));w.Step(30*World.MillionYears);
    for(int n=0;n<750&&!w.Geological&&w.WeatherSatellite==null;n++)w.FinishYear();
    if(w.WeatherSatellite is {} star){
        w.RunTo(star.Order.Ordered+9*Y);
        for(int n=0;n<72&&!w.Geological&&w.Haven==null;n++)w.FinishYear();
        if(w.Haven!=null)w.Step(50*Y);
    }
    Require(w.NextCommandId==1,"unprompted");
    var a=w.Haven;
    if(a!=null){Balance(a,seed.ToString());Audit(w,seed.ToString(),true);}
    string first=w.WeatherSatellite is {Launch:>0} sat?((sat.Launch-w.SocietyStart)*.3/Y).ToString("F1"):"";
    string reason=a?.Reason??(w.Outpost==null?w.StationReason:w.Ice==null?w.IceReason:w.Forge==null?w.ForgeReason:w.HavenReason);
    string path=a==null?"":string.Join('/',a.Choices.Select(c=>c.Route).Distinct());
    starts.Add($"{seed},{w.Year},{first},{w.Forge?.Phase},{a?.Start},{a?.Level},{a?.Births},{a?.Deaths},{a?.Route},{path},{Cell(reason)},{w.Digest()}");
    Console.WriteLine($"NATURAL {seed} year={w.Year} level={a?.Level} route={a?.Route} path={path} {reason}");
}
foreach(var (key,rows) in tables)Csv(key,rows);
Console.WriteLine("HAVEN_PROOF_OK");
