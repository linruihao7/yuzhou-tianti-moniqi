using Cosmos.Core;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static class HavenArchiveTests
    {
        private static string Hash(string path)
        {
            using var file=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }

        public static string Run()
        {
            Check(World.SaveDirectory(15)=="saves-haven" && World.SaveDirectory(14)=="saves-forge" &&
                Chapter.Matches(19,"S5.0") && !Chapter.Matches(18,"S5.0") && !Chapter.Matches(19,"S4.0") &&
                !Chapter.Matches(20,"S5.0"),"旋城规则、格式或存档目录混用");
            Check(new World(Seed,CivSettings.Partnership.Extend(15)).HasHaven &&
                !new World(Seed,CivSettings.Partnership.Extend(14)).HasHaven &&
                !new World(Seed,CivSettings.FarTide.Extend(15)).HasHaven &&
                !new World(Seed,CivSettings.Passage.Extend(15,StoryMap.Passage)).HasHaven,
                "旋城规则越过旧章节或远汐边界");
            using var originals=new DiskCase();
            using var branches=new DiskCase();
            var proof=new List<string>();
            CheckImport(originals.Store,branches.Store,proof);
            CheckFamily(branches.Store,proof);
            return string.Join("\n\n",proof);
        }

        private static void CheckImport(SaveStore source,SaveStore target,List<string> proof)
        {
            World Import(World old,string title,bool upgrade)
            {
                var slot=source.Save(old,title);
                string path=source.PathFor(slot.Id),sha=Hash(path);
                var child=target.ImportChapter(source,slot,title,15);
                var w=target.Load(child);
                Check(child.Kind=="Branch" && child.Id!=slot.Id && child.BranchId!=slot.BranchId &&
                    child.ParentId==slot.Id && child.ParentRevisionId==slot.RevisionId &&
                    w.Seconds==old.Seconds && w.NextCommandId==old.NextCommandId &&
                    w.AnnualDigests.SequenceEqual(old.AnnualDigests) && Hash(path)==sha &&
                    w.NextForgeEvent==old.NextForgeEvent && JsonSerializer.Serialize(w.Forge)==JsonSerializer.Serialize(old.Forge),
                    title+" 原件、父修订、工业史或调度时钟改变");
                if(upgrade)
                    Check(child.Format==19 && child.Rules=="S5.0" && w.HasHaven && w.Haven==null && w.Paused &&
                        w.Settings.History?.Previous==old.Settings.History,title+" 未从安全年界另开旋城分支");
                else
                    Check(child.Format==18 && child.Rules=="S4.0" && !w.HasHaven && w.Digest()==old.Digest(),
                        title+" 未保留锻星规则");
                proof.Add($"{title} · {slot.Rules} → {child.Rules}，模拟秒 {old.Seconds}，原件 SHA-256 {sha}");
                return w;
            }

            var old=World.ForgeStory();
            var pending=Import(old,"锻星立项年初",false);
            pending.Step(96*Day);
            Equal("3A16AACBC403CCD9B072FF4C2D67268C8E9D1E19CD0FFCEC7AA7204C0549A269",
                pending.Digest(),"锻星原版第 96 天造船结局");
            Import(pending,"完工当日仍在年中",false);
            old.FinishYear();
            var safe=Import(old,"锻星交付后年界",true);
            Equal(Timeline.ReplayAt(old,old.Seconds-1).Digest(),
                Timeline.ReplayAt(safe,safe.Seconds-1).Digest(),"旋城接续前一秒的锻星世界");
            string before=old.Digest();
            Check(old.Confirm(old.PreviewSignal(2,0,0)),"锻星年界信号");
            var same=Import(old,"年界同秒信号",true);
            Equal(before,Timeline.ReplayAt(same,same.Seconds,0).Digest(),"接续前的最后一条旧指令");
            Equal(safe.Seconds+1,safe.NextHavenEvent,"锻星交付后下一次复议");
            safe.Step(1);
            Check(safe.Haven?.Ships.First().Vessel==old.Forge!.Hull &&
                target.Load(target.Save(safe,"锻星接续后开工")).Digest()==safe.Digest(),
                "锻星安全分支没有沿用原船籍发展旋转城");
            safe.FinishYear();
            Check(safe.Haven is {Births:1,Child:>0} && safe.Haven.Person(safe.Haven.Child)?.Born==safe.Seconds &&
                target.Load(target.Save(safe,"接续后首个年界")).Digest()==safe.Digest(),
                "接续晚一秒开工时，跨年出生漏记或重复");
            var stars=new World(Seed,CivSettings.Constellation.Extend(14,StoryMap.Constellation));
            stars.Step(6*Year);
            var legacy=Import(stars,"旧三恒星故事",false);
            Check(legacy.SystemCount==3 && legacy.Sectors.All(s=>!s.HasPaths && !s.HasOrbital),
                "旧三恒星故事误启用新章节");
            var current=new World(Seed,CivSettings.Constellation.Extend(15,StoryMap.Constellation));
            current.Step(6*Year);
            var copy=target.Load(target.Save(current,"旋城三恒星在途"));
            Check(copy.SystemCount==3 && copy.Sectors.All(s=>s.HasHaven) &&
                copy.Sectors.Select(s=>s.Digest()).SequenceEqual(current.Sectors.Select(s=>s.Digest())),
                "旋城三恒星分区摘要未完整读回");
        }

        private static void CheckFamily(SaveStore target,List<string> proof)
        {
            var w=World.HavenStory();
            var h=w.Haven!;
            var controlled=Timeline.Copy(w);
            var off=controlled.SetHaven(HavenControl.Supply,0);
            string cut=controlled.Digest();
            controlled.SetHaven(HavenControl.Supply,1);
            controlled.SetHaven(HavenControl.Freight,7);
            foreach(var control in Enum.GetValues<HavenControl>().Except([HavenControl.Supply,HavenControl.Freight]))
            {
                int value=controlled.CanSetHaven(control,0)?0:1;
                controlled.SetHaven(control,value);
                controlled.SetHaven(control,1-value);
            }
            var commands=target.Load(target.Save(controlled,"旋城 同秒停航复航和运价"));
            Equal(controlled.Digest(),commands.Digest(),"旋城同秒调度重演");
            Equal(w.Digest(),Timeline.ReplayAt(commands,off.Seconds,off.CommandId!.Value-1).Digest(),"停航以前");
            Equal(cut,Timeline.ReplayAt(commands,off.Seconds,off.CommandId.Value).Digest(),"复航以前");
            foreach(var bad in new[]{off with {Value=.5},off with {OldValue=0},off with {Facility=999},
                off with {TargetId=999},off with {Value=double.MaxValue}})
                Throws<InvalidDataException>(()=>Timeline.ReplayCommands(commands.Seed,commands.Settings,
                    commands.Events.Select(e=>e.CommandId==off.CommandId?bad:e),commands.Seconds),"旋城日志篡改");
            Throws<InvalidDataException>(()=>Timeline.ReplayCommands(commands.Seed,commands.Settings.Extend(14),
                commands.Events,commands.Seconds),"锻星规则拒绝旋城指令");

            int count=0;
            var read=Timeline.Copy(w);
            SaveSlot Checkpoint(string title,string? focus=null)
            {
                read.RunTo(w.Seconds);
                var slot=target.Save(read,"旋城 "+title,null,null,focus);
                read=target.Load(slot);
                Check(slot.Format==19 && slot.Rules=="S5.0" && slot.HavenFocus==focus && read.Digest()==w.Digest() &&
                    read.NextHavenEvent==w.NextHavenEvent && read.AnnualDigests.SequenceEqual(w.AnnualDigests) &&
                    JsonSerializer.Serialize(read.Haven)==JsonSerializer.Serialize(h),
                    title+" 家谱、船票、货物、预约或调度读回不一致");
                count++;
                return slot;
            }

            var first=h.Flights.First(f=>f.Person>0);
            string focus=$"旋城 {first.Person} {first.Id} 0 1 0 1 1 1";
            var original=Checkpoint("乘员预约",focus);
            Check(target.Save(w,focus).HavenFocus==null,"用户自取的存档名误触发旋城跟随");
            Throws<ArgumentException>(()=>target.Save(w,"另一位旅客",null,null,"旋城 2147483647 0 0 1 0 0 0 0"),
                "拒绝恢复陌生居民");
            string initial=w.Digest();
            foreach(var leg in new[]{HavenLeg.Loading,HavenLeg.Cruise,HavenLeg.Approach,HavenLeg.Locked,
                HavenLeg.Unload,HavenLeg.Arrived})
            {
                for(int i=0;i<100 && first.Leg!=leg && first.Active && w.NextHavenEvent!=long.MaxValue;i++)
                    w.RunTo(w.NextHavenEvent);
                Equal(leg,first.Leg,"首航调度顺序");
                var slot=Checkpoint("首航 "+leg,focus);
                if(leg!=HavenLeg.Cruise)continue;
                var fork=target.Fork(slot,"旋城 途中断供");
                var split=target.Load(fork);
                Check(fork.ParentId==slot.Id && fork.ParentRevisionId==slot.RevisionId && fork.BranchId!=slot.BranchId && fork.HavenFocus==focus &&
                    split.Haven!.InTransit>0 && split.Haven.Person(first.Person)?.Ticket==first.Id,
                    "在途乘员、船票或父修订丢失");
                split.SetHaven(HavenControl.Supply,0);
                split.Step(30*Day);
                var resumed=target.Load(target.Save(split,"旋城 断供三十天"));
                Check(resumed.Digest()==split.Digest() && !resumed.Haven!.Supply &&
                    target.Load(slot).Digest()==w.Digest() && h.Supply,"断供后续跑污染原分支");
                while(resumed.Haven!.Letters.Count==0 && resumed.NextHavenEvent<h.Start+Year)
                    resumed.RunTo(resumed.NextHavenEvent);
                var mail=resumed.Haven.Letters.First();
                resumed.RunTo(mail.Due-1);
                var before=target.Save(resumed,"旋城 议案抵达前一秒");
                var lost=target.Load(before);
                lost.SetHaven(HavenControl.Signal,0);
                lost.Step(1+Day);
                Check(lost.Haven!.Letters[0] is {Received:0,Adopted:0,Failure.Length:>0},
                    "断联分支提前收到议案");
                resumed=target.Load(before);
                resumed.Step(1);
                Check(resumed.Haven!.Letters[0].Received==mail.Due && resumed.Haven.Letters[0].Adopted==0,
                    "收到议案的当秒尚不能执行");
                var received=target.Load(target.Save(resumed,"旋城 议案待表决"));
                received.Step(Day);
                split.RunTo(mail.Due+Day);
                Check(received.Haven!.Letters[0].Adopted==mail.Due+Day && received.Digest()==split.Digest(),
                    "议案在途读档或收信后复演改变执行时刻");
            }
            foreach(int year in new[]{2,25,45,65})
            {
                w.RunTo(h.Start+year*Year);
                Checkpoint("家谱第 "+year+" 年",focus);
            }
            Check(h.Person(h.Founder) is {Alive:false} && h.Person(h.Child) is {Birthplace:1} &&
                h.Person(h.Grandchild)!=null && h.Flight(first.Id)?.Person==first.Person,
                "跨代读档后首代死亡、太空出生、孙辈或首航船票丢失");

            // Alter a reference and recompute the checksum. Only replay can
            // detect that the passenger on this ticket was never replaced.
            var latest=target.Save(read,"旋城 三代同档",original.Id,original.RevisionId);
            string path=target.PathFor(latest.Id),backup=target.PathFor(latest.Id,true),sha=Hash(backup);
            var forged=JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            var flights=forged["State"]!["IndustryState"]!["Haven"]!["Haven"]!["Flights"]!.AsArray();
            flights.First(f=>f!["Id"]!.GetValue<int>()==first.Id)!["Person"]=h.Grandchild;
            forged["Checksum"]=SaveStore.CalculateChecksum(JsonSerializer.SerializeToElement(forged));
            File.WriteAllText(path,forged.ToJsonString());
            var error=Throws<InvalidDataException>(()=>target.Load(latest),"拒绝改签他人的历史船票");
            Check(error.Message.Contains("快照与历史重演结果不符"),"伪造船票未被独立重演拒绝");
            using(var stream=File.OpenWrite(path))stream.SetLength(97);
            string broken=Hash(path);
            Throws<InvalidDataException>(()=>target.Load(latest),"旋城截断主档");
            var recovered=target.Fork(latest.Id,"旋城 备份恢复",backup:true);
            Check(recovered.ParentRevisionId==original.RevisionId && recovered.Format==19 && recovered.HavenFocus==focus &&
                target.Load(recovered).Digest()==initial && Hash(path)==broken && Hash(backup)==sha,
                "备份另存改变原件、父修订或登船前状态");
            proof.Add($"首航至三代家谱连续 {count} 个落盘点均与未中断的世界相同。首代 {h.Founder}、子代 {h.Child}、孙代 {h.Grandchild}，首航 {first.Id}。同秒指令、途中断供、收信前一秒失联、送达次日表决和伪造船票拒读通过，截断主档由备份另存。备份 SHA-256 {sha}。");
        }
    }
}
