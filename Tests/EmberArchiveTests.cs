using Cosmos.Core;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static class EmberArchiveTests
    {
        private const string Focus="重光 1 1 0 -612 -301 1260 45 -31 0";
        private const string LakeView="湖岸 3 11 0 2 -612 -301 1260";
        private static string Hash(string path)
        {
            using var stream=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }

        private static void Csv(string folder,string name,IEnumerable<string> rows) =>
            File.WriteAllLines(Path.Combine(folder,name+".csv"),rows,new UTF8Encoding(true));

        // Keep the common suite bounded. The separate proof runs all long
        // histories, twelve unprompted starts and the 100,000-command pressure case.
        public static string Run()=>Verify(null);
        public static string Run(string output)
        {
            string folder=Path.GetFullPath(output);
            if(Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                throw new IOException("请指定空目录，保留原始样档与证据。");
            Directory.CreateDirectory(folder);
            string log=Verify(folder);
            File.WriteAllText(Path.Combine(folder,"档案复核.txt"),log+"\n",new UTF8Encoding(false));
            return log;
        }

        private static string Verify(string? folder)
        {
            Check(World.SaveDirectory(17)=="saves-ember" && World.SaveDirectory(16)=="saves-lake" &&
                Chapter.Matches(21,"S7.0") && Chapter.Matches(20,"S6.0") &&
                !Chapter.Matches(20,"S7.0") && !Chapter.Matches(21,"S6.0") && !Chapter.Matches(22,"S7.0"),
                "重光规则、格式或目录混用");
            Check(!new World(Seed,CivSettings.FarTide.Extend(17)).HasEmber &&
                !new World(Seed,CivSettings.Passage.Extend(17,StoryMap.Passage)).HasEmber,
                "重光越过孤立故事或远汐旧规则");
            var log=new List<string>{$"重光档案 · {World.BuildVersion}，S7.0，格式 21，种子 {Seed}。内核 SHA-256 {Hash(typeof(World).Assembly.Location)}。"};
            var initial=World.EmberStory();
            Check(initial is {Paused:true,HasEmber:true,Ember:{Policy:0,Choices.Count:0}} &&
                initial.Seconds==initial.Ember.Start && initial.NextEmberEvent>initial.Seconds,
                "起点没有停在首次提案之前");
            CheckControls(initial,log);
            CheckImports(log);
            if(folder==null)
                return string.Join("\n",log)+"\nEMBER_REPLAY_OK rules=S7.0 format=21";
            Recover(initial,log);
            var book=new Book(Path.Combine(folder,"样档"));
            Histories(initial,book,folder,log);
            Csv(folder,"重光落盘",book.Rows);
            Check(book.Rows.Count>10,"重光存档不足十个落盘点");
            NaturalStarts(folder,log);
            Measure(initial,folder,log);
            log.Add($"EMBER_ARCHIVE_OK seed={Seed} rules=S7.0 format=21 slots={book.Rows.Count-1} routes=3 years=100 boundary_years=1000 natural=12");
            return string.Join("\n\n",log);
        }

        private static void CheckControls(World initial,List<string> log)
        {
            using var disk=new DiskCase();
            var store=disk.Store;
            var w=Timeline.Copy(initial);
            var policy=w.SetEmber(EmberControl.Policy,3);
            string first=w.Digest();
            foreach(var control in Enum.GetValues<EmberControl>().Except([EmberControl.Policy,EmberControl.Legacy]))
            {
                int value=w.CanSetEmber(control,0)?0:1;
                var changed=w.SetEmber(control,value);
                w.SetEmber(control,(int)changed.OldValue);
            }
            var slot=store.Save(w,"重光同秒指令",null,null,null,null,Focus);
            var copy=new SaveStore(disk.Root).Load(slot);
            Equal(w.Digest(),copy.Digest(),"重光同秒指令读回");
            Equal(initial.Digest(),Timeline.ReplayAt(copy,policy.Seconds,policy.CommandId!.Value-1).Digest(),"首次决定前");
            Equal(first,Timeline.ReplayAt(copy,policy.Seconds,policy.CommandId.Value).Digest(),"首次决定后");
            Check(slot.EmberFocus==Focus && slot.LakeFocus==null && slot.HavenFocus==null,"重光镜头丢失");
            var points=Timeline.Steps(copy);
            var opening=points.Single(p=>p.Key=="Z01");
            Check(opening.Kind=="Survey" && opening.ThroughCommandId==0 &&
                points.Count(p=>p.IsCommand && p.Kind=="EmberControl")==w.NextCommandId-initial.NextCommandId &&
                points.All(p=>p.Kind!="Control" || !p.Key.StartsWith('Z')),"同秒的议案与控制记录重复或乱序");
            Equal(initial.Digest(),Timeline.ReplayAt(copy,opening).Digest(),"重放议会之前的勘探");
            copy.Advance(Year);
            Equal(w.Digest(),copy.Digest(),"暂停期间不能自动结算议会");
            copy.RunTo(initial.NextEmberEvent);
            var hold=copy.SetEmber(EmberControl.Policy,4);
            string held=copy.Digest();
            copy.SetEmber(EmberControl.Policy,2);
            var minute=Timeline.Steps(copy).Single(point=>point.Key.StartsWith('Z') && point.Kind=="Council" &&
                point.Seconds==hold.Seconds && point.ThroughCommandId==hold.CommandId);
            Equal(held,Timeline.ReplayAt(copy,minute).Digest(),"同秒两次改议时保留前一项决议的重放点");
            foreach(var bad in new[]{policy with {Value=.5},policy with {OldValue=9},policy with {Facility=999},
                policy with {TargetId=999},policy with {Value=double.MaxValue},policy with {Text="伪造指令"}})
                Throws<InvalidDataException>(()=>Timeline.ReplayCommands(w.Seed,w.Settings,
                    w.Events.Select(e=>e.CommandId==policy.CommandId?bad:e),w.Seconds),"伪造重光指令");
            Throws<InvalidDataException>(()=>Timeline.ReplayCommands(w.Seed,w.Settings.Extend(16),w.Events,w.Seconds),
                "湖岸规则不应接受重光指令");
            foreach(var focus in new[]{Focus+" 0","重光 5 1 0 0 0 1000 0 0 0","重光 0 14 0 0 0 1000 0 0 0",
                "重光 0 2 10000 0 0 1000 0 0 0","重光 0 2 0 -6301 0 1000 0 0 0","重光 0 2 0 0 1572 1000 0 0 0",
                "重光 0 1 0 0 0 249 0 0 0","重光 0 1 0 0 0 1000 381 0 0","重光 0 1 0 0 0 1000 0 0 8",
                "重光 0 2 0 0 0 1000 0 0 1","重光 2 8 0 0 0 1000 0 0 5"})
                Throws<ArgumentException>(()=>store.Save(w,"越界",null,null,null,null,focus),"无效重光视角");
            Throws<ArgumentException>(()=>store.Save(w,"双视角",null,null,null,LakeView,Focus),"冲突的焦点");
            log.Add($"同秒 {w.NextCommandId-initial.NextCommandId} 条指令，恢复镜头、决策前后回看、旧规则隔离和篡改拒读通过。");
        }

        private static void CheckImports(List<string> log)
        {
            using var source=new DiskCase();
            using var target=new DiskCase();
            var w=World.LakeStory();
            Check(!w.HasEmber && w.Ember==null,"第六期提前启动恒星工程");
            Throws<ArgumentException>(()=>source.Store.Save(w,"旧版镜头",null,null,null,null,Focus),"旧版混用新镜头");
            World Import(string title,bool eligible)
            {
                var slot=source.Store.Save(w,title,null,null,null,LakeView);
                string path=source.Store.PathFor(slot.Id),hash=Hash(path);
                var branch=target.Store.ImportNamed(source.Store,slot,title);
                var copy=target.Store.Load(branch);
                Check(branch.Kind=="Branch" && branch.ParentId==slot.Id && branch.Id!=slot.Id &&
                    branch.ParentRevisionId==slot.RevisionId && branch.BranchId!=slot.BranchId &&
                    branch.LakeFocus==LakeView && copy.Seconds==w.Seconds && copy.NextCommandId==w.NextCommandId &&
                    copy.NextLakeEvent==w.NextLakeEvent && copy.AnnualDigests.SequenceEqual(w.AnnualDigests) &&
                    copy.Lake!.Years.SequenceEqual(w.Lake!.Years) && copy.Lake.Moves.SequenceEqual(w.Lake.Moves) &&
                    copy.Lake.History.SequenceEqual(w.Lake.History) && Hash(path)==hash,title+" 接续前后的史料或原件有变化");
                if(eligible)
                    Check(copy is {Paused:true,HasEmber:true,Ember:null} && branch.Format==21 && branch.Rules=="S7.0" &&
                        copy.NextEmberEvent==w.Seconds+1 && copy.Settings.History?.Previous==w.Settings.History,
                        title+" 未从安全年界开始新分支");
                else
                    Check(copy.Digest()==w.Digest() && branch.Format==20 && !copy.HasEmber,title+" 未保留原规则");
                log.Add($"{title} · {slot.Rules} → {branch.Rules}，世界秒 {w.Seconds}，原件 SHA-256 {hash}。");
                return copy;
            }

            Import("湖岸议会未决",false);
            w.SetLake(LakeControl.Policy,0);
            w.Step(Year);
            string before=w.Digest();
            w.SetLake(LakeControl.Aim,1);
            var safe=Import("湖岸年初同秒转向",true);
            Equal(before,Timeline.ReplayAt(safe,w.Seconds,0).Digest(),"年初回到旧指令前");
            Equal(Timeline.ReplayAt(w,w.Seconds-1).Digest(),Timeline.ReplayAt(safe,w.Seconds-1).Digest(),"升级前一秒");
            safe.Step(1);
            Check(safe.NextEmberEvent>safe.Seconds && safe.AnnualDigests.SequenceEqual(w.AnnualDigests),"接续后复议时刻");
            w=World.LakeStory();
            w.SetLake(LakeControl.Policy,1);
            w.Step(Year);
            Check(w.Lake!.Flight!=null,"应有未完成的湖岸航次");
            Import("年界货船在途",false);
        }

        private static void Recover(World initial,List<string> log)
        {
            using var broken=new DiskCase();
            using var rescue=new DiskCase();
            var source=broken.Store;
            var target=rescue.Store;
            foreach(bool legacy in new[]{true,false})
            {
                var w=legacy?World.LakeStory():Timeline.Copy(initial);
                string start=w.Digest();
                SaveSlot Save(string title,SaveSlot? prior=null)=>source.Save(w,title,prior?.Id,prior?.RevisionId,null,
                    legacy?LakeView:null,legacy?null:Focus);
                var first=Save("首版");
                if(legacy)w.SetLake(LakeControl.Policy,1);
                else w.SetEmber(EmberControl.Policy,3);
                w.Step(11*Day);
                var updated=Save("更新",first);
                string path=source.PathFor(first.Id),backup=source.PathFor(first.Id,true),sha=Hash(backup);
                var previous=source.List().Single(s=>s.Id==first.Id && s.IsBackup);
                Throws<InvalidDataException>(()=>target.RecoverNamedBackup(source,previous,"跳过可用主档"),"主档可读时恢复备份");
                var fake=JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
                var chapter=fake["State"]!["IndustryState"]!;
                if(legacy)chapter["Lake"]!["Lake"]!["Region"]!["Water"]=w.Lake!.Region.Water+1;
                else chapter["Ember"]!["Ember"]!["Dock"]!["Builder"]=w.Ember!.Dock.Builder+1;
                fake["Checksum"]=SaveStore.CalculateChecksum(JsonSerializer.SerializeToElement(fake));
                File.WriteAllText(path,fake.ToJsonString());
                var error=Throws<InvalidDataException>(()=>source.Load(updated),"伪造后重签的档案");
                Check(error.Message.Contains("快照与历史重演结果不符"),"重签篡改未被独立重演拒读");
                using(var stream=File.OpenWrite(path))stream.SetLength(97);
                string damaged=Hash(path);
                Check(!source.List().Single(s=>s.Id==first.Id && !s.IsBackup).Valid,"截断主档仍标记正常");
                Throws<InvalidDataException>(()=>target.ImportNamed(source,updated,"错误接续"),"旧档截断仍能接续");
                Throws<InvalidDataException>(()=>Save("错误覆盖",updated),"允许覆盖截断主档");
                var recovered=target.RecoverNamedBackup(source,previous,"备份恢复");
                Check(recovered.ParentId==first.Id && recovered.ParentRevisionId==first.RevisionId &&
                    recovered.Rules==first.Rules && recovered.EmberFocus==first.EmberFocus && recovered.LakeFocus==first.LakeFocus &&
                    target.Load(recovered).Digest()==start && Hash(path)==damaged && Hash(backup)==sha,"恢复覆盖原件、丢失镜头或串线");
                File.Move(path,path+".damaged");
                var orphan=target.RecoverNamedBackup(source,previous,"缺失主档恢复");
                Check(!File.Exists(path) && Hash(backup)==sha && Hash(path+".damaged")==damaged &&
                    target.Load(orphan).Digest()==start,"缺失主档时改写原件");
                log.Add($"{first.Rules} 签名重算后拒绝虚假快照。主档截断至 97 字节及主档缺失均另存恢复，备份 SHA-256 {sha}，截断副本 {damaged}，恢复摘要 {start}。");
            }
        }

        private sealed class Book(string path)
        {
            public readonly SaveStore Store=new(path);
            public readonly List<string> Rows=["边界,世界秒,工程年,提案,采集器,并网,航次,方舟,消息,母港常住,在途,殖地,母港熄灭,旧址发现,重光,视角,摘要,档号,修订,分支,父档,父修订,文件,SHA256,原址新居民,字节,读回毫秒"];
            public SaveSlot Save(World w,string name,string focus=Focus) =>
                Store.Save(w,name,null,null,null,null,focus);

            public World Read(World w,SaveSlot slot)
            {
                var timer=Stopwatch.StartNew();
                var read=new SaveStore(path).Load(slot);
                double readMs=timer.Elapsed.TotalMilliseconds;
                string digest=w.Digest();
                var p=w.Ember!;
                Check(slot.Format==21 && slot.Rules=="S7.0" && slot.EmberFocus!=null &&
                    read.Digest()==digest && read.NextEmberEvent==w.NextEmberEvent &&
                    read.NextCommandId==w.NextCommandId && read.AnnualDigests.SequenceEqual(w.AnnualDigests) &&
                    read.Ember is {} copy && copy.History.SequenceEqual(p.History) && copy.Messages.SequenceEqual(p.Messages) &&
                    copy.Transfers.SequenceEqual(p.Transfers) && copy.Operators.SequenceEqual(p.Operators) &&
                    copy.People.Select(a=>(a.Id,a.Family,a.Generation,a.Location,a.Died))
                        .SequenceEqual(p.People.Select(a=>(a.Id,a.Family,a.Generation,a.Location,a.Died))) &&
                    copy.Collectors.Select(a=>(a.Index,a.Id,a.Owner,a.Builder,a.Failed))
                        .SequenceEqual(p.Collectors.Select(a=>(a.Index,a.Id,a.Owner,a.Builder,a.Failed))),
                    slot.Name+" 时钟、历史、队列、谱系或采集器不一致");
                string file=Store.PathFor(slot.Id);
                Rows.Add($"{slot.Name},{w.Seconds},{p.YearsElapsed},{p.Policy},{p.Collectors.Count},{p.Online},{p.Flights.Count},{p.Ark?.Leg},"+
                    $"{p.Messages.Count},{p.Home},{p.Travellers},{p.Colony},{p.Dock.Dark},{p.Dock.Found},{p.Dock.Relit},{slot.EmberFocus},{digest},"+
                    $"{slot.Id},{slot.RevisionId},{slot.BranchId},{slot.ParentId},{slot.ParentRevisionId},{Path.GetFileName(file)},{Hash(file)},"+
                    $"{p.Settled},{new FileInfo(file).Length},{readMs:F1}");
                return read;
            }

            public World Resume(World w,string name)
            {
                string focus=name switch
                {
                    "方舟预约" or "方舟装载" or "方舟离港" or "跨代航行" or "方舟锁定" or "方舟交割前一秒"=>"重光 3 7 0 0 245 1150 0 0 2",
                    "殖地接管" or "中继复通"=>"重光 2 8 0 106 221 980 11 -10 5",
                    "收信前一秒" or "收信"=>"重光 3 5 0 106 221 980 11 -10 6",
                    "首台并网" or "首束供电"=>"重光 3 2 0 -170 190 1060 11 42 1",
                    "首次失效"=>$"重光 3 2 {w.Ember!.Collectors.First(c=>c.Failed==w.Seconds).Index} -170 190 1060 11 42 1",
                    "拆解留址"=>"重光 4 12 0 140 -120 870 10 -23 3",
                    "旧港熄灭" or "遗迹发现" or "原址保护" or "修复前一秒" or "码头重光" or "重光 千年重访"=>"重光 3 4 0 240 -150 1250 10 -23 3",
                    _=>Focus
                };
                return Read(w,Save(w,name,focus));
            }
        }

        private static void Choose(World w,int route)
        {
            w.SetEmber(EmberControl.Policy,route);
        }

        private static void Histories(World initial,Book book,string folder,List<string> log)
        {
            var parent=book.Save(initial,"议会前共同起点");
            book.Read(initial,parent);
            var years=new List<string>{"路线,工程年,世界秒,逐日,快进,落盘续跑,采集器,并网,在途,殖地,出生,死亡,历史序号"};
            var endings=new List<string>{"路线,世界秒,首次供能,方舟离港,殖地接管,母港熄灭,重光,逐日,快进,落盘续跑"};
            foreach(var (route,name) in new[]{(1,"采光"),(2,"远航"),(3,"重光")})
            {
                var fork=book.Store.Fork(parent,name+" 议会前");
                Check(fork.ParentId==parent.Id && fork.ParentRevisionId==parent.RevisionId &&
                    fork.BranchId!=parent.BranchId && fork.EmberFocus==Focus,name+" 分支来源错位");
                var resumed=book.Read(initial,fork);
                var daily=Timeline.Copy(initial);
                var fast=Timeline.Copy(initial);
                long start=initial.Seconds;
                int offset=initial.AnnualDigests.Count;
                foreach(var w in new[]{daily,fast,resumed})Choose(w,route);
                fast.RunTo(start+100*Year);
                var p=fast.Ember!;
                Check(p.YearsElapsed==100,name+" 百年工程账缺失");
                var stops=new SortedDictionary<long,string>();
                if(route==1)
                {
                    Check(p.Collectors.Count>0 && p.Ark==null && p.Founded==0,"采光线意外移民");
                    stops[p.History.First(e=>e.Kind=="Online").At]="首台并网";
                    stops[p.FirstPower]="首束供电";
                }
                if(route==2)
                    Check(p.Collectors.Count==0 && p.Ark is {Arrived:>0} && p.Founded>0,"远航线依赖戴森群或未抵达");
                if(route==3)
                {
                    var ark=p.Ark??throw new InvalidOperationException("重光线缺少方舟");
                    Check(ark.Ordered<ark.Loaded && ark.Loaded<=ark.Departed && ark.Departed<ark.Locked &&
                        ark.Locked<ark.Arrived && p.Founded==ark.Arrived,"方舟预约、装船、锁定与接管顺序");
                    stops[initial.NextEmberEvent-1]="议会前一秒";
                    stops[initial.NextEmberEvent]="议会表决";
                    stops[ark.Ordered]="方舟预约";
                    stops[ark.Loaded]="方舟装载";
                    stops[ark.Departed]="方舟离港";
                    stops[ark.Departed+25*Year]="跨代航行";
                    stops[ark.Locked]="方舟锁定";
                    stops[ark.Arrived-1]="方舟交割前一秒";
                    stops[ark.Arrived]="殖地接管";
                    stops[p.FirstFailure]="首次失效";
                    var letter=p.Messages.First(m=>m.Received>m.Sent);
                    stops[letter.Received-1]="收信前一秒";
                    stops[letter.Received]="收信";
                }
                stops[start+100*Year]=name+" 百年";
                Check(stops.Keys.All(t=>t>start && t<=fast.Seconds),name+" 未触发百年内的存档边界");
                for(int n=1;n<=100;n++)
                {
                    long tick=start+n*Year;
                    for(int d=0;d<365;d++)daily.Step(Day);
                    foreach(var (time,title) in stops.Where(kv=>kv.Key>tick-Year && kv.Key<=tick))
                    {
                        resumed.RunTo(time);
                        resumed=book.Resume(resumed,title);
                        var now=resumed.Ember!;
                        Check(title switch
                        {
                            "议会前一秒"=>now.Choices.Count==0,
                            "议会表决"=>now.Choices.Count==1,
                            "首台并网"=>now.Online==1 && now.Collectors[0].Connected==time,
                            "首束供电"=>now.FirstPower==time,
                            "方舟交割前一秒"=>now.Founded==0 && now.Ark!.Arrived==0,
                            "殖地接管"=>now.Founded==time && now.Colony>0,
                            "跨代航行"=>now.Travellers>0 && now.Founded==0,
                            "收信"=>now.Messages.Any(m=>m.Received==time),
                            _=>true
                        },title+" 读档后队列错位");
                    }
                    resumed.RunTo(tick);
                    string a=daily.AnnualDigests[^1],b=fast.AnnualDigests[offset+n-1],c=resumed.AnnualDigests[^1];
                    var nowYear=resumed.Ember!;
                    Check(a==b && b==c,$"{name} 第{n}年 {tick} 秒首次分歧，事件 {nowYear.History.Count}，逐日 {a}，快进 {b}，落盘 {c}");
                    years.Add($"{name},{n},{tick},{a},{b},{c},{nowYear.Collectors.Count},{nowYear.Online},{nowYear.Travellers},"+
                        $"{nowYear.Colony},{nowYear.Births},{nowYear.Deaths},{nowYear.History.Count}");
                }
                string x=daily.Digest(),y=fast.Digest(),z=resumed.Digest();
                Check(x==y && y==z && fast.AnnualDigests.SequenceEqual(daily.AnnualDigests) &&
                    fast.AnnualDigests.SequenceEqual(resumed.AnnualDigests),name+" 百年终点不同");
                endings.Add($"{name},{daily.Seconds},{p.FirstPower},{p.Ark?.Departed},{p.Founded},{p.Dock.Dark},{p.Dock.Relit},{x},{y},{z}");
                log.Add($"{name} · 受控提案 {route}，逐日、整段快进和存档续跑核对 100 个年界，终点 {z}。");
            }
            Csv(folder,"逐年重演",years);
            Csv(folder,"三线终点",endings);
            Millennium(initial,book,parent,folder,log);
            Equal(initial.Digest(),book.Store.Load(parent).Digest(),"分支覆盖了共同起点");
        }

        private static void Millennium(World initial,Book book,SaveSlot parent,string folder,List<string> log)
        {
            var fast=Timeline.Copy(initial);
            var branch=book.Store.Fork(parent,"千年 议会前");
            var boundary=book.Read(initial,branch);
            Choose(fast,3);
            Choose(boundary,3);
            long start=initial.Seconds;
            int offset=initial.AnnualDigests.Count;
            fast.RunTo(start+1000*Year);
            var p=fast.Ember!;
            var d=p.Dock;
            Check(p.YearsElapsed==1000 && p.Extinct>start && d.Dark>=p.Extinct && d.Found>=d.Dark &&
                d.Surveyed>=d.Found && d.Relit>=d.Surveyed && d.Builder!=d.Operator && p.Births>0 &&
                p.Reconnected-p.Offline==49*Year,"千年内未复现断联、撤离、调查、继承和修复");
            var stops=new SortedDictionary<long,string>();
            stops[p.Reconnected]="中继复通";
            stops[p.Extinct]="原文明撤离";
            stops[d.Dark]="旧港熄灭";
            stops[d.Found]="遗迹发现";
            stops[d.Surveyed]="遗迹调查";
            stops[d.Relit-1]="修复前一秒";
            stops[d.Relit]="码头重光";
            stops[fast.Seconds]="重光 千年重访";
            var audit=new List<string>{"工程年,世界秒,事件边界数,末条事件,快进,按事件推进,原建造者,现运营者,殖地,在途,出生,死亡,熄灭,发现,调查,修复"};
            int events=0;
            for(int n=1;n<=1000;n++)
            {
                long target=start+n*Year;
                while(boundary.Seconds<target)
                {
                    long next=Math.Min(target,boundary.NextEmberEvent);
                    Check(next>boundary.Seconds,"下一事件没有越过当前秒");
                    if(stops.ContainsKey(next-1) && next-1>boundary.Seconds)next--;
                    if(next==boundary.NextEmberEvent)events++;
                    boundary.RunTo(next);
                    if(stops.TryGetValue(next,out string? title))
                    {
                        if(title=="遗迹调查")
                        {
                            var choice=book.Save(boundary,title,"重光 3 10 0 240 -150 1250 10 -23 3");
                            boundary=book.Read(boundary,choice);
                            LegacyChoices(book,boundary,choice,d.Relit,log);
                        }
                        else boundary=book.Resume(boundary,title);
                        var dock=boundary.Ember!.Dock;
                        Check(dock.Id==d.Id && dock.Builder==d.Builder && dock.Family==d.Family &&
                            dock.Relit==(next>=d.Relit?d.Relit:0) && dock.Found==(next>=d.Found?d.Found:0),
                            title+" 恢复后旧港的建造史或调查时间不符");
                        stops.Remove(next);
                    }
                }
                var live=boundary.Ember!;
                string a=fast.AnnualDigests[offset+n-1],b=boundary.AnnualDigests[^1];
                Check(a==b,$"第{n}年 {target} 秒首次分歧，末条事件 {live.History.Count}，千年快进 {a}，边界推进 {b}");
                audit.Add($"{n},{target},{events},{live.History.Count},{a},{b},{live.Dock.Builder},{live.Dock.Operator},"+
                    $"{live.Colony},{live.Travellers},{live.Births},{live.Deaths},{live.Dock.Dark},{live.Dock.Found},{live.Dock.Surveyed},{live.Dock.Relit}");
            }
            Check(stops.Count==0 && fast.Digest()==boundary.Digest() && fast.AnnualDigests.SequenceEqual(boundary.AnnualDigests) &&
                p.History.SequenceEqual(boundary.Ember!.History) && p.Operators.SequenceEqual(boundary.Ember.Operators) &&
                p.Transfers.SequenceEqual(boundary.Ember.Transfers),"千年事件、交接史或最终摘要不一致");
            var points=Timeline.Steps(boundary).Where(point=>point.Key.StartsWith('Z')).ToArray();
            var notes=p.History.Where(e=>e.Kind!="Control").ToArray();
            Check(points.Length==notes.Length,"千年纪事有遗漏或重复");
            var journal=new List<string>{"回放键,历史序号,上一序号,世界秒,同秒指令上限,类型,实体,航次,人物,纪事"};
            for(int i=0;i<points.Length;i++)
            {
                var point=points[i];
                var e=notes[i];
                Check(point.Key==$"Z{e.Id:00}" && point.Seconds==e.At && point.Kind==e.Kind && point.Text==e.Text,
                    $"纪事第 {i+1} 项与实际事件 {e.Id} 不一致");
                string text=e.Text.Replace("\"","\"\"");
                journal.Add($"{point.Key},{e.Id},{e.Previous},{e.At},{point.ThroughCommandId},{e.Kind},{e.Asset},{e.Flight},{e.Person},\"{text}\"");
            }
            Csv(folder,"千年纪事",journal);
            var relit=points.Single(point=>point.Kind=="Relit");
            var replay=Timeline.ReplayAt(boundary,relit);
            Check(relit.Seconds==d.Relit && replay.Ember!.Dock.Id==d.Id && replay.Ember.Dock.Operator==d.Operator &&
                replay.Ember.Dock.Relit==d.Relit,"千年档按纪事回看重光时刻");
            Csv(folder,"千年边界",audit);
            log.Add($"重光线 · 受控合建、返乡者自主处置，整段推进和 {events} 次事件边界逐年核对 1,000 年。原运营文明撤离 {p.Extinct} 秒，码头 {d.Id} 从建造者 {d.Builder} 交给 {d.Operator}，重启 {d.Relit} 秒。千年终点 {fast.Digest()}。");
        }

        private static void LegacyChoices(Book book,World original,SaveSlot parent,long decision,List<string> log)
        {
            string source=Hash(book.Store.PathFor(parent.Id));
            foreach(var (preference,title) in new[]{(1,"原址保护"),(2,"拆解留址")})
            {
                var fork=book.Store.Fork(parent,title+" 决议前");
                var w=book.Read(original,fork);
                Check(fork.ParentRevisionId==parent.RevisionId && fork.EmberFocus==parent.EmberFocus &&
                    w.Ember!.Dock.Surveyed==w.Seconds && decision>w.Seconds,title+" 未继承调查结果");
                var dock=w.Ember!.Dock;
                var input=w.SetEmber(EmberControl.Legacy,preference);
                w.RunTo(decision);
                var copy=book.Resume(w,title);
                var d=copy.Ember!.Dock;
                Check(d.Id==dock.Id && d.Builder==dock.Builder && d.Relit==0 &&
                    (preference==1 ? d.Protected==decision && d.Scrapped==0 && copy.Ember.Salvage==0 :
                        d.Scrapped==decision && d.Protected==0 && copy.Ember.Salvage>0) &&
                    !copy.CanSetEmber(EmberControl.Legacy,3),title+" 反复处置或建造史改变");
                int salvaged=copy.Ember.Salvage;
                copy.Step(Year);
                Check(copy.Ember.Salvage==salvaged && !copy.CanSetEmber(EmberControl.Legacy,3) &&
                    Hash(book.Store.PathFor(parent.Id))==source,title+" 残料重复入账或覆盖调查前史");
                log.Add($"{title} · 从调查修订 {parent.RevisionId} 另开分支，以指令 {input.CommandId} 指定处置。回收 {salvaged} 份，一年后未重复入账。");
            }
        }

        private static void NaturalStarts(string folder,List<string> log)
        {
            var rows=new List<string>{"种子,社会年,首发秒,旋城秒,湖岸秒,重光秒,首次决定,采集器,方舟离港,结论,摘要,重演摘要"};
            int count=0;
            for(int seed=Seed;seed<Seed+12;seed++)
            {
                var w=new World(seed,new CivSettings(Primordial:true).Extend(17));
                w.Step(30*World.MillionYears);
                for(int n=0;n<750 && !w.Geological && w.WeatherSatellite==null;n++)w.FinishYear();
                if(w.WeatherSatellite is {} star)
                {
                    w.RunTo(star.Order.Ordered+9*Year);
                    for(int n=0;n<100 && !w.Geological && w.Ember==null;n++)w.FinishYear();
                    if(w.Ember!=null){count++;w.RunTo(w.Seconds+100*Year);}
                }
                var p=w.Ember;
                string reason=p?.Choices.FirstOrDefault()?.Reason??(w.Outpost==null?w.StationReason:w.Ice==null?w.IceReason:
                    w.Forge==null?w.ForgeReason:w.Haven==null?w.HavenReason:w.Lake==null?w.LakeReason:w.EmberReason);
                string cell=reason.Replace(',','，').Replace('\n',' ').Replace('\r',' ');
                var copy=Timeline.Copy(w);
                string a=w.Digest(),b=copy.Digest();
                Check(w.NextCommandId==1 && a==b && w.AnnualDigests.SequenceEqual(copy.AnnualDigests),
                    $"自然开局种子 {seed} 有干预或重演分歧");
                rows.Add($"{seed},{w.Year},{w.WeatherSatellite?.Launch},{w.Haven?.Start},{w.Lake?.Start},{p?.Start},"+
                    $"{p?.Choices.FirstOrDefault()?.Decision},{p?.Collectors.Count},{p?.Ark?.Departed},{cell},{a},{b}");
            }
            Csv(folder,"自然开局",rows);
            log.Add($"原初开局 · 种子 {Seed}–{Seed+11}，12 例均无玩家指令，{count} 例进入重光议会。逐年摘要及终点与独立重演相同。");
        }

        private static void Measure(World initial,string folder,List<string> log)
        {
            using var disk=new DiskCase();
            var w=Timeline.Copy(initial);
            const int count=100_000;
            for(int i=0;i<count;i++)
            {
                w.Step(1);
                w.SetEmber(EmberControl.Receiver,i%2);
            }
            var parent=disk.Store.Save(w,"接收站十万次切换",null,null,null,null,Focus);
            var fork=disk.Store.Fork(parent,"接收站停机对照");
            var childWorld=disk.Store.Load(fork);
            childWorld.SetEmber(EmberControl.Receiver,0);
            var child=disk.Store.Save(childWorld,"接收站停机",null,null,null,null,Focus);
            string path=Path.Combine(folder,"十万历史");
            Directory.CreateDirectory(path);
            var rows=new List<string>{"样档,指令数,文件,字节,SHA256,摘要"};
            foreach(var (slot,owner) in new[]{(parent,w),(child,childWorld)})
            {
                string source=disk.Store.PathFor(slot.Id);
                string file=Path.Combine(path,Path.GetFileName(source));
                File.Copy(source,file);
                rows.Add($"{slot.Name},{owner.NextCommandId-1},{Path.GetFileName(file)},{new FileInfo(file).Length},{Hash(file)},{owner.Digest()}");
            }
            Csv(folder,"十万历史",rows);
            var timer=Stopwatch.StartNew();
            var single=new SaveStore(path).Load(parent);
            double singleMs=timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            var pair=Comparison.CompareSlots(new SaveStore(path),parent,child);
            double pairMs=timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            var scan=new SaveStore(path).List();
            double scanMs=timer.Elapsed.TotalMilliseconds;
            Check(scan.Count==2 && scan.All(s=>s.Valid) && pair.Aligned && pair.Differences.Count==1 &&
                child.ParentId==parent.Id && child.ParentRevisionId==parent.RevisionId &&
                single.Events.Count(e=>e.Kind=="EmberControl" && e.Facility==(int)EmberControl.Receiver)==count &&
                pair.Left.Ember!.Receiver && !pair.Right.Ember!.Receiver && single.Digest()==w.Digest() &&
                pair.Left.Digest()==w.Digest() && pair.Right.Digest()==childWorld.Digest(),"十万次切换或停机对照不符");
            using var process=Process.GetCurrentProcess();
            string result=$"EMBER_PRESSURE commands={count} load_ms={singleMs:F1} pair_ms={pairMs:F1} scan_ms={scanMs:F1} process_peak_MiB={process.PeakWorkingSet64/1048576d:F1} within_budget={singleMs<=5000 && pairMs<=10000}";
            File.WriteAllText(Path.Combine(folder,"压力实测.txt"),result+"\n");
            log.Add(result);
            Check(singleMs<=5000 && pairMs<=10000,result);
        }
    }
}
