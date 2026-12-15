using Cosmos.Core;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static class LakeArchiveTests
    {
        private const string Focus="湖岸 3 11 0 2 -612 -301 1260";
        private static string Hash(string path)
        {
            using var file=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }

        public static string Run()=>Verify(null);

        public static string Run(string output)
        {
            string folder=Path.GetFullPath(output);
            if(Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                throw new IOException("请指定空目录，已有证据保留。");
            Directory.CreateDirectory(folder);
            string report=Verify(folder);
            File.WriteAllText(Path.Combine(folder,"档案复核.txt"),report+"\n",new UTF8Encoding(false));
            return report;
        }

        private static void Csv(string? folder,string name,IEnumerable<string> rows)
        {
            if(folder!=null)File.WriteAllLines(Path.Combine(folder,name+".csv"),rows,new UTF8Encoding(true));
        }

        private static string Verify(string? folder)
        {
            Check(World.SaveDirectory(16)=="saves-lake" && World.SaveDirectory(15)=="saves-haven" &&
                Chapter.Matches(20,"S6.0") && !Chapter.Matches(19,"S6.0") && !Chapter.Matches(20,"S5.0") &&
                !Chapter.Matches(21,"S6.0"),"湖岸规则、格式或存档目录混用");
            Check(new World(Seed,CivSettings.Partnership.Extend(16)).HasLake &&
                !new World(Seed,CivSettings.Partnership.Extend(15)).HasLake &&
                !new World(Seed,CivSettings.FarTide.Extend(16)).HasLake &&
                !new World(Seed,CivSettings.Passage.Extend(16,StoryMap.Passage)).HasLake,
                "行星工程越过旧规则或孤立故事边界");
            var log=new List<string>{$"湖岸档案 · {World.BuildVersion}，S6.0，格式 20，种子 {Seed}。内核 SHA-256 {Hash(typeof(World).Assembly.Location)}。"};
            using var originals=new DiskCase();
            using var branches=new DiskCase();
            CheckImports(originals.Store,branches.Store,log);
            var initial=World.LakeStory();
            Check(initial is {HasLake:true,Paused:true,Lake.Policy:3} && initial.Lake.Start==initial.Seconds,
                "湖岸开局未停在第一次议会前");
            CheckControls(initial,branches.Store,log);
            Recover(initial,log);
            using var samples=new DiskCase();
            var book=new Book(folder==null?samples.Root:Path.Combine(folder,"样档"));
            var parent=book.Save(initial,"同日起点");
            YearlyRuns(initial,book,parent,folder,log);
            Check(book.Rows.Count>10,"湖岸档案不足十个落盘点");
            Csv(folder,"湖岸落盘",book.Rows);
            log.Add($"共 {book.Rows.Count-1} 份独立落盘样档。每次使用新目录索引重新读盘，核对下一事件、湖盆水热、人口与工程记录、年度摘要及终点摘要。");
            if(folder!=null)
            {
                NaturalStarts(folder,log);
                Measure(folder,log);
            }
            log.Add($"LAKE_ARCHIVE_OK seed={Seed} rules=S6.0 format=20 slots={book.Rows.Count-1} routes=3 years=100");
            return string.Join("\n\n",log);
        }

        private static void CheckImports(SaveStore source,SaveStore target,List<string> log)
        {
            World Import(World old,string title,bool upgrade)
            {
                var h=old.Haven!;
                string focus=$"旋城 {h.Founder} 1 0 1 0 1 1 1";
                var slot=source.Save(old,title,null,null,focus);
                string path=source.PathFor(slot.Id),sha=Hash(path);
                var child=target.ImportChapter(source,slot,title,16);
                var copy=target.Load(child);
                Check(child.Kind=="Branch" && child.Id!=slot.Id && child.BranchId!=slot.BranchId &&
                    child.ParentId==slot.Id && child.ParentRevisionId==slot.RevisionId && child.HavenFocus==focus &&
                    copy.Seconds==old.Seconds && copy.NextCommandId==old.NextCommandId &&
                    copy.AnnualDigests.SequenceEqual(old.AnnualDigests) && Hash(path)==sha &&
                    copy.NextHavenEvent==old.NextHavenEvent && JsonSerializer.Serialize(copy.Haven)==JsonSerializer.Serialize(old.Haven),
                    title+" 原件、父修订、家庭史或调度时钟改变");
                if(upgrade)
                    Check(child.Format==20 && child.Rules=="S6.0" && copy.HasLake && copy.Lake==null && copy.Paused &&
                        copy.NextLakeEvent==copy.Seconds+1 && copy.Settings.History?.Previous==old.Settings.History,
                        title+" 未从安全年界另开湖岸分支");
                else
                    Check(child.Format==19 && child.Rules=="S5.0" && !copy.HasLake && copy.Digest()==old.Digest(),
                        title+" 未保留旋城规则");
                log.Add($"{title} · {slot.Rules} → {child.Rules}，模拟秒 {old.Seconds}，原件 SHA-256 {sha}。");
                return copy;
            }

            var old=World.HavenStory();
            var pending=Import(old,"年界已有乘员预约",false);
            pending.Step(2*Day);
            Check(pending.Haven!.InTransit>0,"首航尚未离港");
            Import(pending,"首航乘员在途",false);
            old.Step(3*Year);
            var safe=Import(old,"旋城交割后年初",true);
            Equal(Timeline.ReplayAt(old,old.Seconds-1).Digest(),
                Timeline.ReplayAt(safe,safe.Seconds-1).Digest(),"湖岸起算前一秒仍是旋城");
            string before=old.Digest();
            old.SetHaven(HavenControl.Parts,0);
            var same=Import(old,"同秒旋城断件",true);
            Equal(before,Timeline.ReplayAt(same,same.Seconds,0).Digest(),"升级前同秒指令回退");
            safe.Step(1);
            Check(safe.NextLakeEvent>safe.Seconds && target.Load(target.Save(safe,"接续后第一次复议")).Digest()==safe.Digest(),
                "接续后下一秒重复复议");
            safe.Step(2*Year);
            Equal(safe.Digest(),target.Load(target.Save(safe,"接续后跨年")).Digest(),"接续后的非整年周年");
            Throws<ArgumentException>(()=>source.Save(old,"旧世界不存湖岸镜头",null,null,null,Focus),"格式 19 混用格式 20 镜头");
        }

        private static void CheckControls(World initial,SaveStore store,List<string> log)
        {
            var w=Timeline.Copy(initial);
            var policy=w.SetLake(LakeControl.Policy,1);
            string engineering=w.Digest();
            foreach(var control in Enum.GetValues<LakeControl>().Except([LakeControl.Policy]))
            {
                int value=w.CanSetLake(control,0)?0:1;
                var entry=w.SetLake(control,value);
                w.SetLake(control,(int)entry.OldValue);
            }
            var loaded=store.Load(store.Save(w,"湖岸同秒控制"));
            Equal(w.Digest(),loaded.Digest(),"同秒指令回放");
            Equal(initial.Digest(),Timeline.ReplayAt(loaded,policy.Seconds,policy.CommandId!.Value-1).Digest(),"选择前");
            Equal(engineering,Timeline.ReplayAt(loaded,policy.Seconds,policy.CommandId.Value).Digest(),"第一条之后");
            foreach(var bad in new[]{policy with {Value=.5},policy with {OldValue=0},policy with {Facility=999},
                policy with {TargetId=999},policy with {Value=double.MaxValue},policy with {Text="伪造议案"}})
                Throws<InvalidDataException>(()=>Timeline.ReplayCommands(loaded.Seed,loaded.Settings,
                    loaded.Events.Select(e=>e.CommandId==policy.CommandId?bad:e),loaded.Seconds),"篡改湖岸指令");
            Throws<InvalidDataException>(()=>Timeline.ReplayCommands(loaded.Seed,loaded.Settings.Extend(15),
                loaded.Events,loaded.Seconds),"旋城规则拒绝湖岸指令");
            Check(store.Save(initial,Focus).LakeFocus==null,"存档名称误触发镜头恢复");
            foreach(string bad in new[]{"湖岸 4 0 0 0 0 0 1000","湖岸 0 12 0 0 0 0 1000","湖岸 1 -1 0 0 0 0 1000",
                "湖岸 1 2 128 0 0 0 1000","湖岸 1 2 0 6 0 0 1000","湖岸 1 2 0 0 -6301 0 1000",
                "湖岸 1 2 0 0 0 1521 1000","湖岸 1 2 0 0 0 0 349",Focus+" 0"})
                Throws<ArgumentException>(()=>store.Save(initial,"错误视角",null,null,null,bad),"无效湖岸镜头");
            string haven=$"旋城 {initial.Haven!.Founder} 1 0 1 0 1 1 1";
            Throws<ArgumentException>(()=>store.Save(initial,"双镜头",null,null,haven,Focus),"同时保存两个视角");
            log.Add($"同秒 {w.NextCommandId-initial.NextCommandId} 条行星工程指令逐项回放，选择前后回退、伪造指令、错版、镜头范围及双焦点均核对通过。");
        }

        private static void Recover(World initial,List<string> log)
        {
            using var broken=new DiskCase();
            var store=broken.Store;
            var w=Timeline.Copy(initial);
            var original=store.Save(w,"湖岸开场",null,null,null,Focus);
            w.SetLake(LakeControl.Policy,1);
            w.Step(2*Year+37);
            var updated=store.Save(w,"建设中",original.Id,original.RevisionId,null,Focus);
            string path=store.PathFor(updated.Id),backup=store.PathFor(updated.Id,true),sha=Hash(backup);
            // A syntactically valid, re-signed edit must fail the independent replay.
            var forged=JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            var district=forged["State"]!["IndustryState"]!["Lake"]!["Lake"]!["Region"]!;
            district["Water"]=w.Lake!.Region.Water+1;
            forged["Checksum"]=SaveStore.CalculateChecksum(JsonSerializer.SerializeToElement(forged));
            File.WriteAllText(path,forged.ToJsonString());
            var error=Throws<InvalidDataException>(()=>store.Load(updated),"伪造湖水");
            Check(error.Message.Contains("快照与历史重演结果不符"),"伪造湖水未由重演拒读");
            using(var stream=File.OpenWrite(path))stream.SetLength(97);
            string damaged=Hash(path);
            var slots=store.List();
            Check(slots.Count==2 && slots.Single(s=>!s.IsBackup) is {Valid:false} &&
                slots.Single(s=>s.IsBackup) is {Valid:true},"坏档与备份目录标记");
            Throws<InvalidDataException>(()=>store.Load(updated),"截断主档");
            var restored=store.Fork(updated.Id,"湖岸备份恢复",backup:true);
            Check(restored.ParentRevisionId==original.RevisionId && restored.LakeFocus==Focus &&
                store.Load(restored).Digest()==initial.Digest() && Hash(path)==damaged && Hash(backup)==sha,
                "恢复覆盖主档或备份，丢失镜头或回退秒改变");
            log.Add($"隔离副本改水量并重签后由独立重演拒读。主档截为 97 字节后从备份另存，原件及备份未改。备份 SHA-256 {sha}，恢复摘要 {initial.Digest()}。");
        }

        private sealed class Book(string path)
        {
            public readonly SaveStore Store=new(path);
            public readonly List<string> Rows=["边界,世界秒,工程年,湖水,岸线,地貌修订,运冰在途,设备,供能,人口,旧港,新港,旧路阻塞,航次,阶段,搬迁记录,视角,摘要,档号,父修订,文件,SHA256"];

            public SaveSlot Save(World w,string title)
            {
                var slot=Store.Save(w,title,null,null,null,Focus);
                VerifySlot(w,slot);
                return slot;
            }

            public World VerifySlot(World w,SaveSlot slot,string focus=Focus)
            {
                var read=new SaveStore(path).Load(slot);
                var a=w.Lake!;
                var r=a.Region;
                string digest=w.Digest();
                Check(slot.Format==20 && slot.Rules=="S6.0" && slot.LakeFocus==focus && read.Digest()==digest &&
                    read.NextLakeEvent==w.NextLakeEvent && read.AnnualDigests.SequenceEqual(w.AnnualDigests) &&
                    JsonSerializer.Serialize(read.Lake)==JsonSerializer.Serialize(a),slot.Name+" 工程记录或摘要不一致");
                string file=Store.PathFor(slot.Id);
                Rows.Add($"{slot.Name},{w.Seconds},{a.YearsElapsed},{r.Water},{r.Shore},{r.Revision},{a.InTransit},{a.Assets.Count},{a.Power},{r.Population},"+
                    $"{r.OldPort},{r.NewPort},{r.RoadBlocked},{a.Flight?.Id},{a.Flight?.Leg},{a.Moves.Count},{focus},{digest},{slot.Id},{slot.ParentRevisionId},{Path.GetFileName(file)},{Hash(file)}");
                return read;
            }

            public World Resume(World w,string title)
            {
                string focus=title switch
                {
                    "旧港停航等泊" or "运冰锁定" or "卸冰前一秒" or "运冰在途"=>"湖岸 1 5 0 2 0 140 1100",
                    "旧路淹没" or "原港复通"=>"湖岸 1 7 0 3 -100 180 870",
                    "新港迁居改道" or "新港离水"=>"湖岸 1 8 0 3 205 260 1200",
                    "首镜架设" or "首镜校准" or "首镜投用"=>"湖岸 1 1 0 1 -80 14 990",
                    "三段投用"=>"湖岸 1 4 2 1 300 -110 1300",
                    _=>Focus
                };
                return VerifySlot(w,Store.Save(w,title,null,null,null,focus),focus);
            }
        }

        private static void YearlyRuns(World initial,Book book,SaveSlot parent,string? folder,List<string> log)
        {
            var years=new List<string>{"路线,工程年,世界秒,逐日,快进,落盘续跑,冰线,水量,可居住区,作物,人口,旧址人口,新址人口,旧港,新港,岸线,地貌修订,供电"};
            var endings=new List<string>{"路线,世界秒,首次成湖,迁移,回退,逐日,快进,落盘续跑"};
            long start=initial.Seconds;
            int offset=initial.AnnualDigests.Count;
            foreach(string route in new[]{"自然","工程","停机"})
            {
                var branch=book.Store.Fork(parent,"湖岸 "+route+"起点");
                Check(branch.ParentId==parent.Id && branch.ParentRevisionId==parent.RevisionId &&
                    branch.BranchId!=parent.BranchId && branch.LakeFocus==Focus,route+" 共同起点或父修订丢失");
                var resumed=book.VerifySlot(initial,branch);
                var daily=Timeline.Copy(initial);
                var fast=Timeline.Copy(initial);
                foreach(var w in new[]{daily,fast,resumed})
                {
                    w.SetLake(LakeControl.Policy,route=="自然"?0:1);
                    if(route=="停机")w.SetLake(LakeControl.Sunset,1);
                }
                fast.RunTo(start+100*Year);
                var p=fast.Lake!;
                Check(p.YearsElapsed==100 && p.Years.Count==200,route+" 两地百年环境序列缺失");
                var stops=new SortedDictionary<long,string>();
                if(route=="工程")
                {
                    var first=p.Flights.First(f=>f.Kind==LakeCargo.Ice && f.Arrived>0);
                    var mirror=p.Assets.First(a=>a.Kind==LakePart.Mirror && a.Online>0);
                    Check(first.Ordered<first.LoadedAt && first.LoadedAt<=first.Departed && first.Departed<first.Locked &&
                        first.Locked<first.Arrived,"首批运冰时间线");
                    stops[start+10*Day-1]="议会表决前一秒";
                    stops[start+10*Day]="议会表决";
                    stops[mirror.Started]="首镜架设";
                    stops[mirror.Online-1]="首镜校准";
                    stops[mirror.Online]="首镜投用";
                    stops[first.Ordered]="运冰预约";
                    stops[first.LoadedAt]="采冰装载";
                    stops[first.Departed]="运冰在途";
                    stops[first.Locked]="运冰锁定";
                    stops[first.Arrived-1]="卸冰前一秒";
                    stops[first.Arrived]="卸冰交割";
                    stops[p.Assets.Single(a=>a.Kind==LakePart.Belt && a.Index==2).Online]="三段投用";
                    stops[p.FirstLake-1]="成湖前一秒";
                    stops[p.FirstLake]="旧路淹没";
                    stops[p.History.First(e=>e.Kind=="Wait" && e.At>=p.FirstLake).At]="旧港停航等泊";
                    stops[p.Relocated-1]="迁入前一秒";
                    stops[p.Relocated]="新港迁居改道";
                }
                if(route=="停机")
                {
                    stops[start+10*Year-1]="停机前一秒";
                    stops[p.Receded-1]="退湖前一秒";
                    stops[p.Receded]="新港离水";
                    stops[p.History.First(e=>e.Kind=="Road" && e.At>p.Receded).At]="原港复通";
                }
                foreach(int n in new[]{1,10,50,100})stops[start+n*Year]=$"{route} 第{n}年";
                for(int n=1;n<=100;n++)
                {
                    long tick=start+n*Year;
                    for(int d=0;d<365;d++)daily.Step(Day);
                    foreach(var (time,title) in stops.Where(kv=>kv.Key>tick-Year && kv.Key<=tick))
                    {
                        resumed.RunTo(time);
                        resumed=book.Resume(resumed,title);
                        var now=resumed.Lake!;
                        Check(title switch
                        {
                            "三段投用"=>now.Segments==3,
                            "成湖前一秒"=>!now.Region.Lake && now.Region.OldPort,
                            "旧路淹没"=>now.Region is {Lake:true,RoadBlocked:true,OldPort:false,NewPort:false},
                            "旧港停航等泊" or "迁入前一秒"=>now.Flight is {Leg:LakeLeg.Waiting,Cargo:>0} &&
                                now.Region is {NewPort:false,OldResidents:>0},
                            "新港迁居改道"=>now.Flight is {Leg:LakeLeg.Approach,Destination:1,Cargo:>0} &&
                                now.Region is {OldPort:false,NewPort:true,OldResidents:0,NewResidents:>0},
                            "停机前一秒"=>now is {Power:true,Sunset:true},
                            "退湖前一秒"=>now.Region is {Lake:true,NewPort:true},
                            "新港离水"=>now.Region is {Lake:false,RoadBlocked:true,NewPort:false,OldPort:false},
                            "原港复通"=>now.Region is {Lake:false,OldPort:true,OldResidents:>0,NewResidents:0,NewPortBuilt:true},
                            _=>true
                        },title+" 读回后时序、航运或居民地址不正确");
                    }
                    resumed.RunTo(tick);
                    string a=daily.AnnualDigests[^1],b=fast.AnnualDigests[offset+n-1],c=resumed.AnnualDigests[^1];
                    Check(a==b && b==c,$"{route} 第 {n} 年 {tick} 秒首次分歧，逐日 {a}，快进 {b}，落盘 {c}");
                    var r=daily.Lake!.Region;
                    years.Add($"{route},{n},{tick},{a},{b},{c},{r.IceLine},{r.Water},{r.Habitable},{r.Crops},{r.Population},{r.OldResidents},{r.NewResidents},{r.OldPort},{r.NewPort},{r.Shore},{r.Revision},{daily.Lake.Power}");
                }
                Check(stops.Keys.All(t=>t>start && t<=fast.Seconds),route+" 存档边界越出百年比较窗口");
                if(route=="停机")
                    Check(!p.Power && !p.Sunset && p.History.Single(e=>e.Kind=="Sunset").At==start+10*Year,
                        "停机预约执行提前、丢失或重复");
                string x=daily.Digest(),y=fast.Digest(),z=resumed.Digest();
                Check(x==y && y==z && fast.AnnualDigests.SequenceEqual(resumed.AnnualDigests) &&
                    fast.AnnualDigests.SequenceEqual(daily.AnnualDigests),route+" 三种推进的百年摘要不符");
                endings.Add($"{route},{daily.Seconds},{p.FirstLake},{p.Relocated},{p.Receded},{x},{y},{z}");
                log.Add($"同日起点 {start} 秒 · {route} 100 年，逐日、整段快进、连续读写共核对 100 次年界，终点 {y}。");
            }
            Equal(initial.Digest(),book.Store.Load(parent).Digest(),"三线写回污染共同起点");
            Csv(folder,"逐年重演",years);
            Csv(folder,"三线终点",endings);
        }

        private static void NaturalStarts(string folder,List<string> log)
        {
            var starts=new List<string>{"种子,社会年,首发秒,旋城秒,湖岸秒,议会决定,成湖秒,迁移秒,结论,摘要,重演摘要"};
            int found=0;
            for(int seed=Seed;seed<Seed+12;seed++)
            {
                var w=new World(seed,new CivSettings(Primordial:true).Extend(16));
                w.Step(30*World.MillionYears);
                for(int n=0;n<750 && !w.Geological && w.WeatherSatellite==null;n++)w.FinishYear();
                if(w.WeatherSatellite is {} star)
                {
                    w.RunTo(star.Order.Ordered+9*Year);
                    for(int n=0;n<72 && !w.Geological && w.Lake==null;n++)w.FinishYear();
                    if(w.Lake!=null){found++;w.Step(50*Year);}
                }
                var observed=w.Lake;
                string reason=observed?.Reason??(w.Outpost==null?w.StationReason:w.Ice==null?w.IceReason:
                    w.Forge==null?w.ForgeReason:w.Haven==null?w.HavenReason:w.LakeReason);
                string cell=reason.Replace(',','，').Replace('\n',' ').Replace('\r',' ');
                var copy=Timeline.Copy(w);
                string a=w.Digest(),b=copy.Digest();
                Check(w.NextCommandId==1 && a==b && w.AnnualDigests.SequenceEqual(copy.AnnualDigests),
                    $"种子 {seed} 的自然开局或重演不一致");
                starts.Add($"{seed},{w.Year},{w.WeatherSatellite?.Launch},{w.Haven?.Start},{observed?.Start},{observed?.Decision},{observed?.FirstLake},{observed?.Relocated},{cell},{a},{b}");
            }
            Csv(folder,"自然开局",starts);
            log.Add($"种子 {Seed}–{Seed+11}，原初自然开局 12 个，{found} 个形成湖岸议题。未输入玩家指令，逐年摘要和终点一致。");
        }

        private static void Measure(string folder,List<string> log)
        {
            // Exercise the real command and history paths on a world with active
            // engineering. Only count independent commands, not mirrored notes.
            using var disk=new DiskCase();
            var w=World.LakeStory();
            w.SetLake(LakeControl.Policy,1);
            w.Step(3*Year);
            const int count=100_000;
            for(int i=0;i<count;i++)
            {
                w.Step(60);
                w.SetLake(LakeControl.Aim,(i+1)%3);
            }
            var parent=disk.Store.Save(w,"十万次镜面转向",null,null,null,Focus);
            var split=disk.Store.Fork(parent,"湖岸停电对照");
            var branch=disk.Store.Load(split);
            branch.SetLake(LakeControl.Power,0);
            var child=disk.Store.Save(branch,"湖岸停电",null,null,null,Focus);
            // Read the exact two revisions from a fresh directory. A new store
            // per pass keeps the verified-entry cache out of all three timings.
            string path=Path.Combine(folder,"十万历史");
            Directory.CreateDirectory(path);
            var table=new List<string>{"样档,指令数,文件,字节,SHA256,摘要"};
            foreach(var (slot,owner) in new[]{(parent,w),(child,branch)})
            {
                string source=disk.Store.PathFor(slot.Id);
                string target=Path.Combine(path,Path.GetFileName(source));
                File.Copy(source,target);
                table.Add($"{slot.Name},{owner.NextCommandId-1},{Path.GetFileName(target)},{new FileInfo(target).Length},{Hash(target)},{owner.Digest()}");
            }
            Csv(folder,"十万历史",table);
            var clock=Stopwatch.StartNew();
            var single=new SaveStore(path).Load(parent);
            double singleMs=clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var pair=Comparison.CompareSlots(new SaveStore(path),parent,child);
            double pairMs=clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var scan=new SaveStore(path).List();
            double scanMs=clock.Elapsed.TotalMilliseconds;
            Check(scan.Count==2 && scan.All(s=>s.Valid) && pair.Aligned && pair.Differences.Count==1 &&
                child.ParentId==parent.Id && child.ParentRevisionId==parent.RevisionId &&
                single.Events.Count(e=>e.Kind=="LakeControl" && e.Facility==(int)LakeControl.Aim)==count &&
                pair.Left.Lake!.Power && !pair.Right.Lake!.Power && single.Digest()==w.Digest() &&
                pair.Left.Digest()==w.Digest() && pair.Right.Digest()==branch.Digest(),"十万条湖岸调度或停电分支对照不符");
            using var process=Process.GetCurrentProcess();
            string result=$"LAKE_PRESSURE commands={count} load_ms={singleMs:F1} pair_ms={pairMs:F1} scan_ms={scanMs:F1} process_peak_MiB={process.PeakWorkingSet64/1048576d:F1} within_budget={singleMs<5000 && pairMs<10000}";
            File.WriteAllText(Path.Combine(folder,"压力实测.txt"),result+"\n");
            Check(singleMs<5000 && pairMs<10000,result);
            log.Add(result);
        }
    }
}
