using Cosmos.Core;
using System.Globalization;
using System.Text;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static class EmberLogicTests
    {
        private const long Day=World.DaySeconds,Year=World.YearSeconds;
        private static void Require(bool test,string why)
        {
            if(!test)throw new InvalidOperationException("重光 · "+why);
        }
        public static string Run()=>Verify(null);
        public static string Run(string output)
        {
            string root=Path.GetFullPath(output);
            if(Directory.Exists(root)&&Directory.EnumerateFileSystemEntries(root).Any())
                throw new IOException("请为重光核账指定空目录。");
            Directory.CreateDirectory(root);
            using var proof=new Evidence(root);
            string result=Verify(proof);
            File.WriteAllText(Path.Combine(root,"重光核账.txt"),result+Environment.NewLine,new UTF8Encoding(false));
            return result;
        }
        private static World Fork(World origin,int policy)
        {
            var w=Timeline.Copy(origin);
            if(policy!=0)w.SetEmber(EmberControl.Policy,policy);
            return w;
        }
        private static void Wait(World w,Func<EmberProgram,bool> done,int years)
        {
            var p=w.Ember!;long end=p.Start+years*Year;
            while(!done(p)&&w.Seconds<end)
            {
                Require(w.NextEmberEvent>w.Seconds,"下一事件回到当前秒");
                w.RunTo(Math.Min(end,w.NextEmberEvent));Account(w);
            }
            Require(done(p),$"第 {years} 年仍未触发目标，末条记录 {p.Reason}");
        }
        private static void Account(World w)
        {
            var p=w.Ember!;
            Require(w.NextEmberEvent>w.Seconds&&p.Last<=w.Seconds&&p.Reserved>=0&&p.Stock>=p.Reserved&&
                p.ColonyStock>=p.ColonyReserved&&p.ColonyReserved>=0&&p.Ore>=0&&p.Stock>=0&&
                p.MaterialInput==p.MaterialAccounted,$"{w.Seconds} 秒原矿、拨款、在途或装配不平 {p.MaterialInput}/{p.MaterialAccounted}");
            Require(p.Population==p.Home+p.Travellers+p.Colony+p.Settled&&p.Travellers==p.Flights.Sum(t=>t.Crew)&&
                p.TotalFood==p.Food+p.ArkFood+p.ColonyFood+p.Consumed&&p.ColonyFirstOre==p.ColonyOre+p.ColonyMined,
                $"{w.Seconds} 秒人口、食物或殖地矿料不平");
            Require(p.Builders.Where(b=>b.Active).DistinctBy(b=>b.Target).Count()==p.Builders.Count(b=>b.Active)&&
                p.Builders.All(b=>b.Cargo is 0 or 2)&&p.Online==p.Collectors.Count(c=>c.Online),
                "施工船争用同一轨位或失效构件仍在供电");
        }
        private static void Audit(World w)
        {
            Account(w);
            var p=w.Ember!;
            Require(p.Imported==-w.GoodsBook.Where(e=>e.Reason=="重光码头出资").Sum(e=>e.Delta)&&
                p.Extracted==p.Lots.Where(b=>b.Kind=="开采").Sum(b=>b.Units)&&p.InitialOre==p.Extracted+p.Ore&&
                p.Lots.DistinctBy(b=>b.Id).Count()==p.Lots.Count,"原仓出资、复勘矿层或批号不符");
            Require(p.History.Select((e,i)=>e.Id==i+1&&e.Previous==i&&(i==0||p.History[i-1].At<=e.At)).All(ok=>ok)&&
                p.Choices.All(c=>c.Candidates.Any(a=>a.Eligible&&a.Policy==4)&&c.Candidates.Any(a=>a.Eligible&&a.Policy==c.Decision)),
                "决策漏掉维持现状、未过资格检查或缺少前置事件");
            Require(p.Collectors.Select((c,i)=>c.Index==i&&c.Sector==i/12&&c.Plane==i/p.Slots&&
                    c.Owner>=0&&c.Builder==p.Owner&&(!c.Online||c.Built>0&&c.Built<c.Connected&&c.Failed+c.Retired+c.Scrapped==0))
                .All(ok=>ok)&&p.Collectors.Select(c=>c.Id).Concat(p.Repairs.Select(r=>r.OldId)).Distinct().Count()==p.Collectors.Count+p.Repairs.Count,
                "原构件被覆盖、槽位漂移或退役后复用编号");
            Require(p.Assembly.DistinctBy(a=>a.Batch).Count()==p.Assembly.Count&&p.Assembly.All(a=>
                a.Ordered<a.Loaded&&a.Loaded<a.Departed&&a.Departed<a.Locked&&a.Locked<a.Delivered&&a.Delivered<a.Connected&&
                a.Connected<a.Returned&&p.Lots.Any(l=>l.Id==a.Batch&&l.Owner==a.Owner&&l.Ship==a.Ship&&l.Target==a.Slot))&&
                p.Repairs.All(r=>r.Built<r.Failed&&r.Failed<r.At&&r.OldId!=r.NewId&&r.Recovered+r.Waste==2)&&
                p.Repairs.Sum(r=>r.Recovered)==p.Recovered,"装船、交付、并网与替换的批次不连续");
            int battery=0,beam=0;
            foreach(var q in p.Power)
            {
                Require(q.Opening==battery&&q.Incoming==beam&&q.Input+q.Opening==q.Conversion+q.Sent+q.Dumped+q.Stored&&
                    q.Incoming==q.Loss+q.Used+q.Rejected&&q.Heat==q.Conversion+q.Dumped+q.Loss+q.Rejected&&
                    q.Used>=0&&q.Online<=q.Panels&&q.Shade is >=0 and <=28&&q.Stored is >=0 and <=960,
                    $"第 {q.At} 秒重复分光或传输、热量账不平");
                battery=q.Stored;beam=q.Sent;
            }
            Require(p.Received==p.Power.Sum(q=>q.Used)&&p.Battery==battery&&p.InTransit==beam,"已收、在途与期末电池不平");
            Require(p.Messages.All(m=>m.Due>m.Sent&&(m.Arrived==0||m.Arrived==m.Due)&&
                (m.Received==0?m.Decoded+m.Adopted==0:m.Arrived>0&&m.Received>=m.Arrived)&&
                (m.Decoded==0||m.Decoded>m.Received)&&(m.Adopted==0||m.Adopted>m.Decoded&&m.Adopted<=m.Expires&&m.Failure.Length==0)),
                "预知消息、提前采用或过期后仍生效");
            Require(p.Flights.All(t=>t.Passengers+t.Births==t.Crew+t.Deaths+t.DeliveredPeople&&
                (t.Loaded==0||t.Units==t.Cargo+t.Delivered+t.Used)&&
                (t.Arrived==0||t.Ordered<t.Loaded&&t.Loaded<t.Departed&&t.Departed<t.Locked&&t.Locked<t.Arrived&&t.Cargo==0)),
                "远航重复接管、人口或货舱不平");
            Require(p.People.Count(a=>a.Alive)==p.Population&&p.People.Count==p.Departures+p.Births&&
                p.People.DistinctBy(a=>a.Id).Count()==p.People.Count&&p.People.All(a=>w.Person(a.Id) is {} r&&r.Alive==a.Alive&&
                    r.Family==a.Family&&r.FirstHome==p.Source.Town&&r.Generation==a.Generation&&r.Home==0&&
                    (a.Generation==1||r.Father>0&&r.Mother>0&&r.Father!=r.Mother)),"祖籍、父母或本人在地表和船上重复登记");
            foreach(var t in p.Trades)
            {
                var f=p.Flights[t.Flight-1];var contract=p.Messages[t.Contract-1];
                Require(contract.Kind==EmberPost.Contract&&contract.Adopted>0&&contract.Adopted<t.Sent&&
                    t.Sent==f.Departed&&t.Received==f.Arrived&&t.Units==f.Cargo+f.Delivered,"贸易没有收到合同或重复签收");
            }
        }
        private static void Controls(World initial,Evidence? proof)
        {
            var w=Fork(initial,1);var p=w.Ember!;
            w.SetEmber(EmberControl.Shipping,0);w.RunTo(p.Review);
            Require(p.Choices[0] is {Decision:4,Ships:0,Gap:>0}&&p.Imported==0&&p.Dock.Built==0,"缺船时先建巨构");
            w.SetEmber(EmberControl.Shipping,1);
            Wait(w,s=>s.Builders[0] is {Leg:EmberLeg.Cruise,Cargo:2},1);
            var b=p.Builders[0];int batch=b.Batch;long due=b.Due;int owner=p.Collectors[0].Owner;
            w.Step(200);double progress=b.Progress(w.Seconds);
            w.SetEmber(EmberControl.Shipping,0);w.SetEmber(EmberControl.Partner,0);
            w.Step(30*Day);
            Require(b.Batch==batch&&b.Cargo==2&&b.Remaining>0&&Math.Abs(progress-b.Progress(w.Seconds))<1e-10&&
                p.Collectors[0].Built==0&&p.Collectors[0].Owner==owner&&!p.Joint,"断运后仍施工、撤资改写已付批次或进度漂移");
            w.SetEmber(EmberControl.Shipping,1);
            Require(b.Due==due+30*Day,"复工丢失原工期");
            Wait(w,s=>s.Power.LastOrDefault() is {Sent:>0},1);
            var sent=p.Power[^1];
            w.SetEmber(EmberControl.Receiver,0);w.RunTo(p.NextPower);
            var off=p.Power[^1];
            Require(off.Incoming==sent.Sent&&off.Used==0&&off.Rejected>0&&off.Sent==0&&p.Output==0&&off.Input>0,
                "关站后仍可用能或在途电力消失");
            w.SetEmber(EmberControl.Receiver,1);w.RunTo(p.NextPower);w.RunTo(p.NextPower);
            Require(p.Output>0&&p.Collectors[0].Owner==owner&&p.Collectors.Skip(1).All(c=>c.Owner==p.Owner),
                "复工后未收到电力或撤资后仍有新共建件");
            Audit(w);proof?.Record("停运与停收",w);

            var lost=Fork(initial,2);lost.SetEmber(EmberControl.Recycling,0);
            Wait(lost,s=>s.Ark is {Failed:>0},25);
            lost.RunTo(lost.Ember!.Start+55*Year);
            Require(lost.Ember is {Founded:0,Travellers:0,Ark:{Arrived:0,Cargo:>0,Deaths:>0}},"再生舱关闭后仍凭空建立殖地");
            Audit(lost);proof?.Record("方舟断粮",lost);

            var blind=Fork(initial,2);
            Wait(blind,s=>s.Surveyed>0&&s.Known==0,6);
            var near=blind.Ember!;long arrive=near.Messages[0].Due;
            blind.SetEmber(EmberControl.Signal,0);blind.RunTo(arrive+Year);
            Require(near.Known==0&&near.Ark==null&&near.Messages[0] is {Received:0,Adopted:0}&&near.Messages[0].Arrived==arrive,
                "接收端关机时提前获得勘测");
            blind.SetEmber(EmberControl.Signal,1);blind.Step(2*Day);
            Require(near.Known==blind.Seconds&&near.Messages[0].Received>arrive,"缓存未按重新上线的时刻补收");
            Audit(blind);proof?.Record("迟收测绘",blind);
        }
        private static void Inherit(World joined,Evidence? proof)
        {
            var p=joined.Ember!;
            Wait(joined,s=>s.Founded>0,65);
            Require(p.Ark is {Births:>0,Deaths:>0} f&&f.Arrived-f.Departed>30*Year&&p.Founded==f.Arrived&&p.Colony==f.DeliveredPeople&&
                p.Heir>0&&p.People.Any(a=>a.Id==p.Heir&&a.Birthplace==EmberPlace.Ark)&&p.Offline==p.Founded,
                "没有跨代乘客、原船交割或断联起点");
            joined.RunTo(p.Offline+49*Year-1);
            Require(!p.Signal&&p.Trades.Count==0&&p.Messages.Any(m=>m.Arrived!=0&&m.Received==0)&&
                p.Local.Where(a=>a.At>p.Offline).GroupBy(r=>r.System).Count(g=>g.Count()==49)==2,
                "断联未满四十九年即预知远方交易，或一端停止生活");
            joined.Step(1);Require(p.Reconnected-p.Offline==49*Year,"自动重联偏离边界");
            Wait(joined,s=>s.Extinct>0,123);
            Require(p.Home==0&&p.Evacuees is {Active:true,Crew:>0}&&p.Dock.Online&&p.Messages.Last().Kind==EmberPost.Farewell&&
                p.Messages.Last().Received==0&&p.Messages.Any(m=>m.Kind==EmberPost.Order&&m.Failure.Length>0)&&
                p.Trades.Count==2&&p.Trades.All(t=>t.Received>0),"原港撤空时消息、迁徙、余能或双向合同不符");
            Wait(joined,s=>s.Dock.Dark>0,125);
            var after=p.Power.Where(q=>q.At>p.Extinct).ToArray();
            Require(after.Length>12&&after.All(q=>q.Input==0&&q.Sent==0&&q.Used==0)&&
                after.Select(q=>q.Shade).Distinct().Count()>1&&joined.Seconds-after[^1].At<30*Day,
                "无人期的停机板架应继续转动和遮光，不能冻结最后的行星阴影");
            Require(!p.Dock.Online&&p.Dock.Pressure==0&&p.ReceivedFarewell>p.Extinct&&p.Return!=null&&
                p.Returnee>0&&!joined.CanSetEmber(EmberControl.Legacy,1),"源公社消亡后无法补收或尚未调查就能处置");
            Wait(joined,s=>s.Dock.Found>0,145);
            Require(p.Dock.Surveyed==0&&!joined.CanSetEmber(EmberControl.Legacy,2),"未知结构可提前拆解");
            Wait(joined,s=>s.Dock.Surveyed>0,145);
            long at=p.NextRuin;int original=p.Dock.Builder,id=p.Dock.Id;
            Require(at-joined.Seconds==60*Day&&p.Dock.Dark<p.Dock.Found&&p.Dock.Found<p.Dock.Approached&&p.Dock.Approached<p.Dock.Surveyed,
                "没有经过接近、辨认和等候议事");
            foreach(int decision in new[]{1,2})
            {
                var branch=Timeline.Copy(joined);
                branch.SetEmber(EmberControl.Legacy,decision);branch.RunTo(at+2*Year);var other=branch.Ember!;
                int expected=decision==1?0:3;
                Require(other.Dock.Id==id&&other.Dock.Builder==original&&other.Salvage==expected&&!other.Dock.Online&&
                    (decision==1?other.Dock.Protected==at&&other.Dock.Scrapped==0:other.Dock.Scrapped==at&&other.Dock.Protected==0)&&
                    !branch.CanSetEmber(EmberControl.Legacy,3)&&!branch.CanSetEmber(EmberControl.Legacy,2),
                    "拆解后重复取材、改回修复或覆盖建造者");
                Audit(branch);proof?.Record(decision==1?"保护":"拆解",branch,true);
            }
            joined.SetEmber(EmberControl.Legacy,3);joined.RunTo(at-1);
            Require(!p.Dock.Online&&p.Dock.Relit==0,"未到修复边界即亮灯");
            joined.Step(1);
            Require(p.Dock.Id==id&&p.Dock.Builder==original&&p.Dock.Operator==p.ColonyOffice&&p.Dock.Online&&p.Dock.Relit==at&&
                p.Operators.Count==3&&p.ReturnedCargo==4&&p.DockCost==10&&p.Salvage==0&&p.Operators[0].After==p.Operators[1].Before,
                "新运营者抹去原码头建造史或修复未支付材料");
            Audit(joined);proof?.Record("合流",joined);
        }
        private static string Verify(Evidence? proof)
        {
            var initial=World.EmberStory();var first=initial.Ember!;
            Require(first.Choices.Count==0&&initial.Paused&&initial.Seconds==first.Start&&first.Source==initial.Haven!.Source&&
                first.Mine==initial.Forge!.Mine&&first.Review==initial.Seconds+10*Day,"共同起点、矿场或原城错误");
            string zero=initial.Digest();
            var sun=Fork(initial,1);var solar=sun.Ember!;
            Wait(sun,s=>s.Online==1,1);
            Require(solar.Collectors.Count<=3&&solar.Collectors[0].Connected==sun.Seconds,"首件没有独立并网");
            sun.RunTo(solar.Start+24*Year);
            Require(solar.Collectors.Count==4*solar.Slots&&solar.Online>200&&solar.Ark==null&&solar.Flights.Count==0&&
                solar.FirstPower>0&&solar.Repairs.Count>0&&solar.FirstFailure<solar.FirstRepair&&
                solar.Power.Any(a=>a.Shade>0)&&solar.Power.Select(a=>a.Shade).Distinct().Count()>1,
                "采光线未成群、无方向遮蔽或自动带出移民");
            Audit(sun);proof?.Record("采光",sun);
            var ark=Fork(initial,2);ark.RunTo(first.Start+60*Year);
            Require(ark.Ember is {Collectors.Count:0,Founded:>0,FirstPower:0,Colony:>0,ThirdContact:>0}&&
                ark.Ember.History.Count(e=>e.Kind=="Founded")==1,"独立远航依赖戴森群或重复建城");
            Audit(ark);proof?.Record("远航",ark);
            var refuse=Fork(initial,4);refuse.RunTo(first.Start+20*Year);
            Require(refuse.Ember is {Collectors.Count:0,Flights.Count:0,Imported:0,Extracted:0,Dock.Built:0},"拒绝分支凭空生成设施");
            Audit(refuse);proof?.Record("不扩张",refuse);
            var joined=Fork(initial,3);joined.RunTo(first.Start+105*Day);
            Require(joined.Ember!.Power.Any(a=>a is {Input:100,Conversion:40,Opening:0,Sent:50,Stored:10})&&
                joined.Ember.Power.Any(a=>a is {Incoming:50,Loss:5,Used:45}),"百份光能样例未按两次边界转送");
            Inherit(joined,proof);Controls(initial,proof);
            ObserverRegression(proof);
            Require(initial.Digest()==zero,"历史互相污染");
            if(proof!=null)
            {
                var natural=Fork(initial,0);natural.RunTo(first.Start+100*Year);Audit(natural);proof.Record("自主",natural);
                foreach(int systems in new[]{2,3})Multi(systems,proof);
                foreach(int size in new[]{1,100,1000,10000})Stress(size,proof);
            }
            var p=joined.Ember!;
            return $"S071–081 · 同源年份 {initial.Year}，采光 {solar.Collectors.Count} 轨位、{solar.Repairs.Count} 次换件，独立远航零采集器。"+
                $"合流登船 {p.Ark!.Passengers} 人，船上出生 {p.Ark.Births}，离世 {p.Ark.Deaths}，到港 {p.Ark.DeliveredPeople}。"+
                $"断联 {(p.Reconnected-p.Offline)/Year} 年，签收 {p.Trades.Count} 航次，材料 {p.MaterialInput}/{p.MaterialAccounted}，"+
                $"旧港 {p.Dock.Id} 从 {p.Dock.Dark} 秒失压至 {p.Dock.Relit} 秒修复。"+
                (proof==null?"":" 双星四文明、三星六文明的重演和四档采集器账目通过。")+
                $"\nEMBER_LOGIC_OK seed={initial.Seed} routes=5 pressure={(proof==null?0:10000)} digest={joined.Digest()}";
        }
        // A forecast on the first day used to survive a later change in
        // planetary shade. This cost 雾岬 one delivered grain in year 71.
        // Use the published openings without the combined-route command.
        private static void ObserverRegression(Evidence? proof)
        {
            foreach(var story in Observation.Library.Where(s=>s.Map is StoryMap.Constellation or StoryMap.Crossing))
            foreach(bool alternate in new[]{false,true})
            {
                if(proof==null&&(alternate||story.Map!=StoryMap.Constellation))continue;
                int first=proof==null?71:1,last=proof==null?71:100;
                var fast=story.Create(alternate);
                var observed=story.Create(alternate);
                var daily=proof==null?null:story.Create(alternate);
                fast.RunTo(last*Year);
                observed.RunTo((first-1)*Year);
                string label=story.Name+(alternate?" B":" A");
                for(int y=first;y<=last;y++)
                {
                    string before=observed.Digest();
                    foreach(var remote in observed.Sectors.Skip(1))
                    {
                        _=remote.Forecast();_=remote.Industry(0,0,1);_=remote.Resources(2,0);
                        _=observed.HeardAbout(0,remote.SystemNumber);
                    }
                    foreach(var place in observed.Settlements)
                    {
                        _=observed.Industry(place.CivId,place.RegionId,1);
                        _=observed.Resources(place.PlanetId,place.RegionId);
                        _=observed.Survey(place.CivId,place.RegionId);
                        _=observed.Mutual(0,place.CivId);
                    }
                    _=observed.Forecast();
                    Require(before==observed.Digest(),$"{label} 第 {y} 年观察即改写状态");
                    observed.FinishYear();
                    if(daily!=null)for(int day=0;day<365;day++)daily.Step(Day);
                    string expected=fast.AnnualDigests[y-1];
                    Require(expected==observed.AnnualDigests[y-1]&&(daily==null||expected==daily.AnnualDigests[y-1]),
                        $"{label} 第 {y} 年查图或逐日推进改变派工与年报");
                    proof?.Observe(label,y,fast,observed,daily!);
                }
                Require(fast.Digest()==observed.Digest()&&(daily==null||daily.Digest()==fast.Digest()),
                    $"{label} 末年农业与传输状态不一致");
            }
        }
        private static void Multi(int systems,Evidence proof)
        {
            bool two=systems==2;
            var world=new World(20261212,two?CivSettings.Crossing.Extend(17,StoryMap.Crossing):
                CivSettings.Constellation.Extend(17,StoryMap.Constellation));
            Require(world.SystemCount==systems&&world.TotalDistricts==systems*36&&
                world.Sectors.Sum(s=>s.Civilizations.Count)==2*systems,"星系、地区与文明数目不符");
            for(int i=0;i<240&&world.Ember==null;i++)world.FinishYear();
            var p=world.Ember??throw new InvalidOperationException(world.EmberReason);
            world.SetEmber(EmberControl.Policy,3);
            foreach(int year in new[]{1,5,10,50,75,102,125})
            {
                world.RunTo(p.Start+year*Year);Account(world);
                foreach(var s in world.Sectors)
                    proof.Star(systems,year,s,p);
            }
            Require(p.Relays.Count(r=>r.Built>0)==systems-1&&p.ThirdContact>0==!two&&p.Trades.Count==2&&
                p.Messages.All(m=>m.Due==m.Sent+world.SignalTime(m.From,m.To))&&p.Dock.Relit>0&&p.Founded>0,
                "跨星系时钟、勘测或信号飞行时间有偏差");
            Audit(world);
            var copy=Timeline.Copy(world);
            foreach(var s in world.Sectors)
            {
                var read=copy.Sector(s.SystemNumber);
                Require(s.Seconds==world.Seconds&&read.Digest()==s.Digest()&&read.AnnualDigests.SequenceEqual(s.AnnualDigests),
                    $"星系 {s.SystemNumber} 与母钟或独立重演不符");
            }
            proof.Record(two?"双星":"三星",world);
        }
        private static void Stress(int size,Evidence proof)
        {
            var w=World.EmberStress(size);var p=w.Ember!;
            string before=w.Digest();var slots=p.Collectors.GroupBy(c=>c.Sector).ToArray();
            int online=slots.Sum(s=>s.Count(c=>c.Online));int material=slots.Sum(s=>s.Count(c=>c.Retired==0)*2);
            var samples=p.Collectors.Where(c=>c.Index%17==0).Select(c=>(c.Id,c.Index,c.Plane,c.Angle(w.Seconds))).ToArray();
            Require(p.Stress&&p.Collectors.Count==size&&p.Collectors.DistinctBy(c=>c.Id).Count()==size&&online==p.Online&&
                material==p.Installed&&p.Power[^1].Used==p.Output&&p.Output>0&&p.MaterialInput==p.MaterialAccounted&&
                samples.All(x=>p.Collectors[x.Index].Id==x.Id)&&w.Digest()==before,"压力预设分区导致身份、功率或质量漂移");
            proof.Swarm(size,slots.Length,p,before);
        }

        private sealed class Evidence(string folder):IDisposable
        {
            private readonly Dictionary<string,StreamWriter> _writers=[];
            private void Row(string name,string head,params object?[] values)
            {
                if(!_writers.TryGetValue(name,out var file))
                {
                    _writers[name]=file=new StreamWriter(Path.Combine(folder,name+".csv"),false,new UTF8Encoding(true));
                    file.WriteLine(head);
                }
                static string Cell(object? v)
                {
                    string text=Convert.ToString(v,CultureInfo.InvariantCulture)??"";
                    return text.IndexOfAny([',','\r','\n','"'])<0?text:"\""+text.Replace("\"","\"\"")+"\"";
                }
                file.WriteLine(string.Join(',',values.Select(Cell)));
            }
            public void Dispose(){foreach(var file in _writers.Values)file.Dispose();}
            public void Observe(string name,int year,World fast,World observed,World daily)=>
                Row("观测与逐日","开局,世界年,千分光度,千分遮光,快进,查图年结,逐日",name,year,
                    observed.Ember?.Light,observed.Ember?.Shade,fast.AnnualDigests[year-1],observed.AnnualDigests[year-1],daily.AnnualDigests[year-1]);
            public void Star(int systems,int year,World s,EmberProgram p)=>
                Row("跨恒星对照","总系数,工程年,星系,恒星,地区,文明,世界秒,在途船,在途消息,离线待收,殖地,签收,摘要",
                    systems,year,s.SystemNumber,s.SunName,36,s.Civilizations.Count,s.Seconds,
                    p.Flights.Count(t=>t.Active),p.Messages.Count(m=>m.Arrived==0),
                    p.Messages.Count(m=>m.Arrived>0&&m.Received==0),p.Colony,p.Trades.Count(t=>t.Received>0),s.Digest());
            public void Swarm(int size,int sectors,EmberProgram p,string digest)=>
                Row("压力预设","独立单元,扇区,正常,已失效未移除,空段,已安装,废料,已接收功率,事件,摘要",size,sectors,p.Online,
                    p.Collectors.Count(c=>c.Failed>0&&c.Retired==0),p.Collectors.Count(c=>c.Retired>0),p.Installed,p.Waste,p.Output,p.History.Count,digest);
            public void Record(string key,World w,bool inheritanceOnly=false)
            {
                var p=w.Ember!;var d=p.Dock;
                Row("总账","分支,起点秒,世界秒,政策,温室收成,母港人口,在途人口,殖地人口,返乡人口,拨入人口,出生,死亡,材料输入,材料去向,在地,预留,方舟,建城,复明,收到电能,食物输入,食物去向,摘要",
                    key,p.Start,w.Seconds,p.Policy,p.Harvest,p.Home,p.Travellers,p.Colony,p.Settled,p.Departures,p.Births,p.Deaths,
                    p.MaterialInput,p.MaterialAccounted,p.Stock,p.Reserved,p.Ark?.Departed,p.Founded,d.Relit,p.Received,
                    p.TotalFood,p.Food+p.ArkFood+p.ColonyFood+p.Consumed,w.Digest());
                foreach(var a in p.Operators)
                    Row("遗迹继承","分支,时刻,码头,建造者,家庭,建成,原运营者,新运营者,撤空,失压,发现,接近,辨认,保护,拆解,回收,复明,说明",
                        key,a.At,d.Id,d.Builder,d.Family,d.Built,a.Before,a.After,p.Extinct,d.Dark,d.Found,d.Approached,d.Surveyed,
                        d.Protected,d.Scrapped,p.Salvage,d.Relit,a.Reason);
                if(inheritanceOnly)return;
                foreach(var r in p.History)Row("事件","分支,序号,前置,时刻,类别,对象,航次,成员,说明",
                    key,r.Id,r.Previous,r.At,r.Kind,r.Asset,r.Flight,r.Person,r.Text);
                foreach(var c in p.Choices)foreach(var x in c.Candidates)
                    Row("议会方案","分支,时刻,政策,表决,能源缺口,材料,运输船,风险,合作意愿,备选,分数,可执行,原因,裁决",
                        key,c.At,c.Policy,c.Decision,c.Gap,c.Capacity,c.Ships,c.Risk,c.Cooperation,x.Policy,x.Score,x.Eligible,x.Reason,c.Reason);
                foreach(var x in p.Lots)Row("建设批次","分支,批次,时刻,所有者,源地址,数量,类别,目标,船体",
                    key,x.Id,x.At,x.Owner,x.Source.Code,x.Units,x.Kind,x.Target,x.Ship);
                foreach(var x in p.Assembly)Row("逐件装配","分支,批次,构件,轨位,施工船,出资方,航次,预留,装载,出港,锁定,卸货,并网,返回",
                    key,x.Batch,x.Unit,x.Slot,x.Ship,x.Owner,x.Trip,x.Ordered,x.Loaded,x.Departed,x.Locked,x.Delivered,x.Connected,x.Returned);
                foreach(var c in p.Collectors)Row("采集器","分支,轨位,编号,轨道族,扇区,半径,倾角弧度,周期秒,批次,原建造者,出资者,开工,安装,并网,失效,退役,拆解,在役",
                    key,c.Index,c.Id,c.Plane,c.Sector,c.Radius,c.Inclination,c.Period,c.Batch,c.Builder,c.Owner,c.Started,c.Built,c.Connected,c.Failed,c.Retired,c.Scrapped,c.Online);
                foreach(var x in p.Repairs)Row("维修与替换","分支,时刻,轨位,原编号,新编号,旧批次,新批次,原建造者,原出资者,原建成,原失效,施工船,回收,损耗",
                    key,x.At,x.Index,x.OldId,x.NewId,x.OriginalBatch,x.Batch,x.Builder,x.Owner,x.Built,x.Failed,x.Ship,x.Recovered,x.Waste);
                foreach(var q in p.Power)Row("恒星收支","分支,时刻,千分光度,方位毫弧度,千分遮光,轨位,在役,截获,转换损耗,期初,外送,期末,弃电,在途到达,线路损耗,终端,拒收,总废热",
                    key,q.At,q.Light,q.Direction,q.Shade,q.Panels,q.Online,q.Input,q.Conversion,q.Opening,q.Sent,q.Stored,q.Dumped,q.Incoming,q.Loss,q.Used,q.Rejected,q.Heat);
                foreach(var t in p.Flights)Row("航次","分支,航次,船体,类别,来源,去向,泊位,批次,预约,装载,启航,航时,锁定,接管,失效,阶段,货量,在途,耗用,签收,登船,出生,死亡,乘客,移交人口,船上生产,船上消耗",
                    key,t.Id,t.Ship,t.Kind,t.From,t.To,t.Berth,t.Batch,t.Ordered,t.Loaded,t.Departed,t.Duration,t.Locked,t.Arrived,t.Failed,t.Leg,t.Units,t.Cargo,t.Used,t.Delivered,
                    t.Passengers,t.Births,t.Deaths,t.Crew,t.DeliveredPeople,t.Produced,t.Consumed);
                foreach(var m in p.Messages)Row("消息","分支,编号,类别,来源,目的地,发送者,发出,预计,抵达,接收,解码,采纳,有效至,失效原因,原文",
                    key,m.Id,m.Kind,m.From,m.To,m.Sender,m.Sent,m.Due,m.Arrived,m.Received,m.Decoded,m.Adopted,m.Expires,m.Failure,m.Text);
                foreach(var m in p.People)Row("世代名册","分支,成员,姓名,家庭,世代,父,母,祖籍城,出生地,出生,离世,位置,船票",
                    key,m.Id,m.Name,m.Family,m.Generation,m.Father,m.Mother,m.Origin,m.Birthplace,m.Born,m.Died,m.Location,m.Ticket);
                foreach(var a in p.Transfers)Row("人口转移","分支,时刻,成员,来源,去向,航次,说明",key,a.At,a.Person,a.From,a.To,a.Flight,a.Cause);
                foreach(var y in p.Local)Row("两地年表","分支,时刻,年,星系,人口,出生,死亡,粮食,收成,用粮,材料,采矿,通信,决议",
                    key,y.At,y.Year,y.System,y.Population,y.Born,y.Died,y.Food,y.Produced,y.Use,y.Stock,y.Extraction,y.Signal,y.Decision);
                foreach(var t in p.Trades)Row("贸易","分支,编号,合同号,航次,起运,签收,来源,去向,数量",
                    key,t.Id,t.Contract,t.Flight,t.Sent,t.Received,t.From,t.To,t.Units);
            }
        }
    }
}
