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
var initial=World.ForgeStory();
long start=initial.Forge!.Start;
World Fork(ForgeScenario origin=ForgeScenario.Ore)
{
    var w=Timeline.Copy(initial);
    if(origin!=ForgeScenario.Ore)w.SetForge(ForgeControl.Scenario,(int)origin);
    return w;
}
var goods=new List<string>{"情景,经过日,世界秒,阶段,船籍,矿号,原矿,剩余,料仓,中转台,在途,入仓,在炉,金属,零件,装船,送地中,母城,尾料,初始覆盖层,余层,剥离,班次,坑级,已封矿,预约,泊位,执勤,候泊,建造,依据"};
var energy=new List<string>{"情景,经过日,发电,耗电,弃电,储电,初料,原料,制成,站罐,船存,已用,产热,余热,散热,爬升,缆上,供电,日食,建材,预留,升空,在途,设备,待装,原料包"};
var tracking=new List<string>{"情景,经过日,批号,货主,订单,获配,开采,船号,趟次,位置,持仓,中转,在途,仓储,在制,金属,零件,已装,尾料,送地中,母城,预约"};
var log=new List<string>{"情景,序号,前置,世界秒,经过日,阶段,批号,船号,事件"};
var ships=new List<string>{"情景,经过日,船号,船籍,航次,批号,任务,已装,泊位,排队秒,起始秒,下一秒,油量,累计耗油,维修次数"};
var summaries=new List<string>{"情景,结局,矿号,初始,已采,余矿,尾料,装船,母城,造船,建造号,试航秒,交付秒,矿坑,撤离,电梯,最高候泊,最多执勤,历史,完结,结果,摘要"};
var pieces=new List<string>{"情景,构件,名称,质量,装配秒,建造编号,来源货批,采矿点,承运船,签收秒,精炼秒"};
var fuel=new List<string>{"情景,时刻,船号,批号,船前,船后,站前,站后"};
var lots=new List<string>{"情景,矿号,批号,货主,申请,批复,实采,开单秒,采完秒,窗口,装船秒,转运秒,抵达秒,锁定秒,交付秒,精炼秒,返回秒,船号,趟次,余料,成船,送地,尾料,去向"};
var slots=new List<string>{"情景,经过日,阶段,建造,货批数,在途,在炉,待泊,已装,世界摘要,样档SHA256"};
var sections=new List<string>{"独立舱号,泊位,安装秒,投入,货批,签收"};
var store=new SaveStore(Path.Combine(folder,"样档"));
var clock=new System.Diagnostics.Stopwatch();
void Record(string name,World w,int day)
{
    var a=w.Forge!;
    string id=name+"/"+day;
    Require(a.Accounted==a.Deposit&&a.Ore>=0&&a.Bin<=a.BinCapacity&&a.Cover+a.Spoil==a.InitialCover,"mass "+id);
    Require(a.Stored+a.Reserved<=a.Capacity&&a.Reserved>=0&&a.Pit<=4,"capacity "+id);
    Require(a.LaunchCost+a.ConstructionReserve+a.ConstructionTransit+a.InstalledKits+a.AssemblyStore+a.FuelStock==a.Cost,"construction "+id);
    var transit=a.Ships.Where(s=>s.Batch>0&&s.Active).ToArray();
    Require(transit.Select(s=>s.Batch).Distinct().Count()==transit.Length,"double booked "+id);
    Require(a.Ships.Where(s=>s.Berth>=0).GroupBy(s=>s.Berth).All(g=>g.Count()==1),"occupied "+id);
    Require(a.Ships.Select(s=>s.Vessel).Distinct().Count()==a.Ships.Count&&a.Ships.All(s=>s.Fuel>=0),"ship register "+id);
    Require(a.Generated==a.Draw+a.Curtailed+a.Battery&&a.HeatOutput==a.Heat+a.Radiated,"electricity "+id);
    int onBoard=a.Ships.Sum(s=>s.Fuel);
    Require(a.Feed+a.Produced==a.InitialFeed&&a.Tank+onBoard+a.FuelUsed==a.Produced,"fuel "+id);
    goods.Add($"{name},{day},{w.Seconds},{a.Phase},{a.Hull.Code},{a.Mine},{a.Deposit},{a.Ore},{a.Bin},{a.Platform},{a.Transit},{a.Stored},{a.Work},{a.Metal},{a.Parts},{a.Product},{a.Descent},{a.Ground},{a.Tailings},{a.InitialCover},{a.Cover},{a.Spoil},{a.Shifts},{a.Pit},{a.Evacuated},{a.Reserved},{a.Berths},{a.Active},{a.Queue},{a.Build},{Cell(a.Reason)}");
    energy.Add($"{name},{day},{a.Generated},{a.Draw},{a.Curtailed},{a.Battery},{a.InitialFeed},{a.Feed},{a.Produced},{a.Tank},{onBoard},{a.FuelUsed},{a.HeatOutput},{a.Heat},{a.Radiated},{a.LiftSteps},{a.LiftCargo},{a.Powered},{a.Eclipse},{a.Cost},{a.ConstructionReserve},{a.LaunchCost},{a.ConstructionTransit},{a.InstalledKits},{a.AssemblyStore},{a.FuelStock}");
    foreach(var b in a.Batches)
    {
        Require(b.Extracted==b.Accounted&&b.Mass<=b.Requested&&b.Extracted<=b.Mass&&b.Mine==a.Mine,"lot "+id);
        tracking.Add($"{name},{day},{b.Id},{b.Owner},{b.Requested},{b.Mass},{b.Extracted},{b.Ship},{b.Trip},{b.Location},{b.Bin},{b.Platform},{b.Transit},{b.Stored},{b.Work},{b.Metal},{b.Parts},{b.Installed},{b.Tailings},{b.Descent},{b.Ground},{b.Reserved}");
    }
    foreach(var s in a.Ships)
        ships.Add($"{name},{day},{s.Id},{s.Vessel.Code},{s.Trips},{s.Batch},{s.Leg},{s.Cargo},{s.Berth+1},{s.Queued},{s.Since},{s.Due},{s.Fuel},{s.Used},{s.Repairs}");
}
void Run(string name,ForgeScenario mode=ForgeScenario.Ore,ForgeControl? change=null,Func<ForgeProgram,bool>? when=null,int duration=8)
{
    var w=Fork(mode);var m=w.Forge!;
    var points=new HashSet<string>();
    var reload=new List<SaveSlot>();
    var commands=new List<(long At,ForgeControl Key,int Value)>();
    void Set(ForgeControl k,int v){w.SetForge(k,v);commands.Add((w.Seconds,k,v));}
    long changed=-1;int maxQueue=0,maxActive=0;
    int last=0;
    for(int day=0;day<=300;day++)
    {
        clock.Start();w.RunTo(start+day*D);clock.Stop();
        if(change is {} key)
        {
            if(changed<0&&when!(m))
            {
                changed=day;
                Set(key,key is ForgeControl.Eclipse or ForgeControl.Maintenance or ForgeControl.Elevator?1:0);
            }
            else if(changed>=0&&day==changed+duration&&duration>0&&key!=ForgeControl.Elevator&&!m.Finished)
                Set(key,key is ForgeControl.Eclipse or ForgeControl.Maintenance?0:1);
        }
        Record(name,w,day);
        maxQueue=Math.Max(maxQueue,m.Queue);maxActive=Math.Max(maxActive,m.Active);
        var s=m.Ships.FirstOrDefault();
        string point=name switch {
            "造船"=>$"{m.Phase}-{m.Build}-{m.Installed}-{s?.Leg}-{m.Pit}",
            "枯竭"=>m.Evacuated?"封矿":"",
            "碎银"=>s?.Leg==ForgeLeg.Transfer?"近轨台":"",
            "电梯"=>m.LiftCargo>0?"在途":"",
            "电梯停电"=>m.LiftCargo>0&&!m.Power?"断电":"",
            "繁忙港"=>m.Queue>0&&m.Ships.Any(x=>x.Leg==ForgeLeg.Unload)?"共泊":"",
            "满仓"=>m.Transit>0&&!m.Warehouse?"满仓":"",
            "缺动力"=>m.Build==2&&!m.Engine?"等件":"",
            "停炉"=>m.Work>0&&!m.Power?"保留在制":"",
            _=>""};
        if(point!=""&&points.Add(point))
        {
            var slot=store.Save(w,"锻星 "+name+" "+day);reload.Add(slot);
            var read=store.Load(slot);
            Require(read.Digest()==w.Digest()&&read.NextForgeEvent==w.NextForgeEvent&&read.Forge!.History.SequenceEqual(m.History),"slot "+name+" "+day);
            slots.Add($"{name},{day},{m.Phase},{m.Build},{m.Batches.Count},{m.Transit},{m.Work},{m.Queue},{m.Product},{w.Digest()},{Sha(store.PathFor(slot.Id))}");
        }
        last=day;if(m.Finished)break;
    }
    string digest=w.Digest();
    Console.WriteLine($"ROUTE {name} days={last} phase={m.Phase} trigger={changed} shipment={m.Extracted} metal={m.Product} tail={m.Tailings} tools={m.Ground} ships={maxActive} queue={maxQueue} build={m.Build} logs={m.History.Count} slots={reload.Count} {m.Reason}");
    Require(change==null||changed>=0,"missing control "+name);
    Require(Timeline.Copy(w).Digest()==digest,"branch replay "+name);
    foreach(var slot in reload)
    {
        var a=store.Load(slot);
        foreach(var command in commands.Where(c=>c.At>a.Seconds))
        {
            a.RunTo(command.At);a.SetForge(command.Key,command.Value);
        }
        a.RunTo(w.Seconds);
        Require(a.Digest()==digest,"resume "+name+" "+slot.Name);
    }
    foreach(var entry in m.History)
        log.Add($"{name},{entry.Id},{entry.Previous},{entry.At},{(entry.At-start)/(double)D:F4},{entry.Phase},{entry.Batch},{entry.Ship},{Cell(entry.Text)}");
    foreach(var p in m.Pieces)
    {
        var b=m.Trace(p.Batch)!;
        Require(b!=null&&b.Refined>0&&b.Refined<=p.At&&b.Delivered>0&&p.Hull==m.Hull,"source "+name);
        pieces.Add($"{name},{p.Id},{p.Name},{p.Mass},{p.At},{p.Hull.Code},{p.Batch},{b!.Mine},{b.Ship},{b.Delivered},{b.Refined}");
    }
    foreach(var v in m.Fills)
    {
        Require(v.After-v.Before==v.TankBefore-v.TankAfter&&v.After>v.Before,"fill "+name);
        fuel.Add($"{name},{v.At},{v.Ship},{v.Batch},{v.Before},{v.After},{v.TankBefore},{v.TankAfter}");
    }
    foreach(var b in m.Batches)
        lots.Add($"{name},{b.Mine},{b.Id},{b.Owner},{b.Requested},{b.Mass},{b.Extracted},{b.Ordered},{b.Mined},{b.Window},{b.Loaded},{b.Transferred},{b.Arrived},{b.Locked},{b.Delivered},{b.Refined},{b.Returned},{b.Ship},{b.Trip},{b.Metal+b.Parts+b.Work+b.Stored},{b.Installed},{b.Ground},{b.Tailings},{b.Location}");
    if(m.Busy)
    {
        Require(maxQueue>0&&maxActive==32&&m.Berths==8&&m.Modules.Select(x=>x.Id).Distinct().Count()==128,"port scale");
        foreach(var x in m.Modules)sections.Add($"{x.Id},{x.Berth+1},{x.InstalledAt},{x.Active},{x.Batch},{x.Received}");
    }
    summaries.Add($"{name},{m.Phase},{m.Mine},{m.Deposit},{m.Extracted},{m.Ore},{m.Tailings},{m.Product},{m.Ground},{m.Build},{m.Hull.Code},{m.TrialAt},{m.CompletedAt},{m.Pit},{m.Evacuated},{m.Elevator},{maxQueue},{maxActive},{m.History.Count},{m.Finished},{Cell(m.Reason)},{digest}");
}
Run("造船");Run("枯竭",ForgeScenario.Depleted);Run("碎银",ForgeScenario.Silver);Run("电梯",ForgeScenario.Elevator);
Run("繁忙港",ForgeScenario.Busy);
Run("停炉",change:ForgeControl.Power,when:m=>m.Work>0);
Run("停采",change:ForgeControl.Power,when:m=>m.Mining);
Run("满仓",change:ForgeControl.Warehouse,when:m=>m.Ships.Any(s=>s.Leg==ForgeLeg.Cruise),duration:22);
Run("缺动力",change:ForgeControl.Engine,when:m=>m.Build==2,duration:30);
Run("日食",change:ForgeControl.Eclipse,when:m=>m.Mining,duration:12);
Run("送修",change:ForgeControl.Maintenance,when:m=>m.Bin>0,duration:13);
Run("停单",change:ForgeControl.Demand,when:m=>m.Active>0,duration:0);
Run("撤单",change:ForgeControl.Demand,when:m=>m.Reserved>0&&m.Active==0,duration:0);
Run("碎银停航",ForgeScenario.Silver,ForgeControl.Shipping,m=>m.Mining,16);
Run("电梯停电",ForgeScenario.Elevator,ForgeControl.Power,m=>m.LiftCargo>0&&m.LiftSteps==2,12);
Run("缺油",change:ForgeControl.Fuel,when:m=>m.Installed==4,duration:13);
Run("满仓返运",change:ForgeControl.Warehouse,when:m=>m.Ships.Any(s=>s.Leg==ForgeLeg.Cruise),duration:40);
Run("驳回电梯",change:ForgeControl.Elevator,when:m=>m.Phase==ForgePhase.Planned);
Csv("质量平衡",goods);Csv("电力燃料与热",energy);Csv("货批位置",tracking);Csv("收发事件",log);
Csv("船队班次",ships);Csv("构件溯源",pieces);Csv("加注凭证",fuel);Csv("矿权与交接",lots);Csv("情景对照",summaries);
Csv("锻星落盘",slots);Csv("港口舱段",sections);
Console.WriteLine($"SLOTS_OK count={slots.Count-1} records={goods.Count-1} segments={sections.Count-1} orders={lots.Count-1} ms={clock.Elapsed.TotalMilliseconds:F3}");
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
    var repeat=World.ForgeStory();repeat.RunTo(start+100*Y);
    Require(repeat.Digest()==full.Digest()&&repeat.AnnualDigests.SequenceEqual(full.AnnualDigests),"fresh century");
    Console.WriteLine($"CENTURY run={n} digest={repeat.Digest()}");
}
var starts=new List<string>{"种子,观察至社会年,首发分钟,探冰完成,立项秒,出发港,矿源,已采,结局,造船,返地工具,原因,摘要"};
for(int seed=20261212;seed<=20261223;seed++)
{
    var x=new World(seed,new CivSettings(Primordial:true).Extend());
    x.Step(30*World.MillionYears);
    for(int n=0;n<750&&!x.Geological&&x.WeatherSatellite==null;n++)x.FinishYear();
    if(x.WeatherSatellite is {} star)
    {
        x.RunTo(star.Order.Ordered+9*Y);
        for(int n=0;n<60&&!x.Geological&&x.Forge==null;n++)x.FinishYear();
        if(x.Forge!=null&&!x.Forge.Finished)x.Step(300*D);
    }
    var m=x.Forge;
    string first=x.WeatherSatellite is {Launch:>0} sat?((sat.Launch-x.SocietyStart)*.3/Y).ToString("F1"):"";
    Require(x.NextCommandId==1,"player order in natural opening");
    string reason=m?.Reason??(x.Outpost==null?x.StationReason:x.Ice==null?x.IceReason:x.ForgeReason);
    starts.Add($"{seed},{x.Year},{first},{x.Ice?.Phase},{m?.Start},{m?.Source.Code},{m?.BodyName},{m?.Extracted},{m?.Phase},{m?.Build},{m?.Ground},{Cell(reason)},{x.Digest()}");
    Console.WriteLine($"NATURAL {seed} year={x.Year} phase={m?.Phase} build={m?.Build} tools={m?.Ground} {reason}");
}
Csv("自然开局",starts);
Console.WriteLine("FORGE_PROOF_OK");
