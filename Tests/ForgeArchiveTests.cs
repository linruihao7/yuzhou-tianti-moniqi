using Cosmos.Core;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string ForgeArchive()
    {
        Check(World.SaveDirectory(14)=="saves-forge" && World.SaveDirectory(13)=="saves-ice" &&
            Chapter.Matches(18,"S4.0") && !Chapter.Matches(17,"S4.0") && !Chapter.Matches(18,"S3.0") &&
            !Chapter.Matches(19,"S4.0"),"锻星规则与格式混用");
        Check(new World(Seed,CivSettings.Partnership.Extend(14)).HasForge &&
            !new World(Seed,CivSettings.Partnership.Extend(13)).HasForge &&
            !new World(Seed,CivSettings.FarTide.Extend(14)).HasForge &&
            !new World(Seed,CivSettings.Passage).HasForge,"太空工业越过普通世界边界");
        using var originals=new DiskCase();
        using var branches=new DiskCase();
        var source=originals.Store;
        var target=branches.Store;
        var proof=new List<string>();
        static string Hash(string path)
        {
            using var file=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }

        World Import(World old,string title,bool upgrade)
        {
            var slot=source.Save(old,title);
            string path=source.PathFor(slot.Id),sha=Hash(path);
            var child=target.ImportChapter(source,slot,title,14);
            var copy=target.Load(child);
            Check(child.Kind=="Branch" && child.Id!=slot.Id && child.BranchId!=slot.BranchId &&
                child.ParentId==slot.Id && child.ParentRevisionId==slot.RevisionId &&
                copy.NextCommandId==old.NextCommandId && copy.Seconds==old.Seconds &&
                copy.AnnualDigests.SequenceEqual(old.AnnualDigests) && Hash(path)==sha &&
                copy.NextStationEvent==old.NextStationEvent && copy.NextIceEvent==old.NextIceEvent &&
                JsonSerializer.Serialize(copy.Ice)==JsonSerializer.Serialize(old.Ice),
                title+" 原件、父修订、考察记录或调度时钟改变");
            if(upgrade)
                Check(child.Format==18 && child.Rules=="S4.0" && copy.HasForge && copy.Paused && copy.Forge==null &&
                    copy.Settings.History?.Previous==old.Settings.History,title+" 未在安全年界另开锻星分支");
            else
                Check(child.Format==17 && child.Rules=="S3.0" && !copy.HasForge && copy.Digest()==old.Digest(),
                    title+" 未保留探冰规则");
            proof.Add($"{title} · {slot.Rules} → {child.Rules}，模拟秒 {old.Seconds}，原件 SHA-256 {sha}");
            return copy;
        }

        var ice=World.IceStory();
        long start=ice.Seconds;
        var pending=Import(ice,"考察立项年初",false);
        pending.RunTo(start+220*Day);
        const string reference="CE4A0DFF1D702F24DAEACE878ECEBE8720D8206C3138E65EA70E00211FDA4C87";
        Equal(reference,pending.Digest(),"沿用探冰版第 220 天正常线");
        ice.Step(Year);
        Check(ice.Ice is {Finished:true} && ice.Outpost!.Trips.Any(t=>t.Active),"缺少考察后仍有站船在途的年界");
        Import(ice,"考察完成但站船在途",false);
        ice.Step(Year);
        var safe=Import(ice,"考察及站务结清",true);
        Equal(Timeline.ReplayAt(ice,ice.Seconds-1).Digest(),
            Timeline.ReplayAt(safe,safe.Seconds-1).Digest(),"锻星升级前一秒的旧世界");
        string before=ice.Digest();
        ice.SetIce(IceControl.Share,1);
        var same=Import(ice,"考察结清同秒共享",true);
        Equal(before,Timeline.ReplayAt(same,same.Seconds,0).Digest(),"年界共享指令前的探冰规则");
        ice.Step(1);
        Import(ice,"考察结清年界后一秒",false);
        for(int i=0;i<10 && safe.Forge==null;i++)safe.FinishYear();
        Check(safe.Forge!=null && safe.NextCommandId==1 && safe.Ice!.Laboratory==4 &&
            target.Load(target.Save(safe,"探冰接续后自主开工")).Digest()==safe.Digest(),
            "从探冰旧档接续后未能保留实样并自主开工");

        var story=World.ForgeStory();
        string original=story.Digest();
        var off=story.SetForge(ForgeControl.Power,0);
        string disconnected=story.Digest();
        story.SetForge(ForgeControl.Power,1);
        foreach(var control in Enum.GetValues<ForgeControl>().Except([ForgeControl.Power,ForgeControl.Scenario]))
        {
            int change=story.CanSetForge(control,0)?0:1;
            story.SetForge(control,change);
            story.SetForge(control,1-change);
        }
        var first=target.Save(story,"供电同秒恢复");
        var read=target.Load(first);
        Equal(story.Digest(),read.Digest(),"锻星同秒调度读回");
        Equal(original,Timeline.ReplayAt(read,off.Seconds,off.CommandId!.Value-1).Digest(),"切断工业供电前");
        Equal(disconnected,Timeline.ReplayAt(read,off.Seconds,off.CommandId.Value).Digest(),"恢复工业供电前");
        foreach(var bad in new[]{off with {Value=.5},off with {OldValue=0},off with {Facility=999},
            off with {TargetId=3},off with {Value=double.MaxValue}})
            Throws<InvalidDataException>(()=>Timeline.ReplayCommands(story.Seed,story.Settings,
                story.Events.Select(e=>e==off?bad:e),story.Seconds),"锻星调度指令被篡改");
        Throws<InvalidDataException>(()=>Timeline.ReplayCommands(story.Seed,story.Settings.Extend(13),
            story.Events,story.Seconds),"探冰规则拒绝锻星指令");

        static void Reach(World w,Func<ForgeProgram,bool> reached,string name)
        {
            for(int i=0;i<2000 && !reached(w.Forge!) && w.NextForgeEvent<long.MaxValue;i++)
                w.RunTo(w.NextForgeEvent);
            Check(reached(w.Forge!),$"{name} 未到达，当前 {w.Forge!.Phase} · {w.ForgeReason}");
        }
        int saves=0;
        World Reload(World w,string name)
        {
            var copy=target.Load(target.Save(w,name));
            Check(copy.Digest()==w.Digest() && copy.NextForgeEvent==w.NextForgeEvent &&
                copy.Forge is {} program && program.Accounted==program.Deposit &&
                JsonSerializer.Serialize(program)==JsonSerializer.Serialize(w.Forge),
                name+" 的矿体、货批、船籍或预约读回不一致");
            saves++;
            return copy;
        }

        // Repeatedly load a single evolving branch, comparing it with the
        // uninterrupted world at the very same event boundary each time.
        void Checkpoint(string name,Func<ForgeProgram,bool> reached)
        {
            Reach(story,reached,name);
            read.RunTo(story.Seconds);
            read=Reload(read,name);
            Equal(story.Digest(),read.Digest(),name+" 读档后续跑");
        }
        Checkpoint("目的仓已预约",f=>f.Reserved>0 && f.Transit==0);
        Checkpoint("矿料在途",f=>f.Transit>0);
        var second=target.Save(read,"运输存档",first.Id,first.RevisionId);
        var fork=target.Fork(second,"在途另存");
        var split=target.Load(fork);
        Check(fork.ParentRevisionId==second.RevisionId && fork.ParentId==second.Id && fork.BranchId!=second.BranchId &&
            split.Digest()==story.Digest(),"运输分支的父修订或在途账不符");
        split.SetForge(ForgeControl.Power,0);
        split.Step(Day);
        Reload(split,"在途停电");
        Check(target.Load(second).Digest()==story.Digest() && story.Forge!.Power,"断电分支污染在途原件");
        Checkpoint("泊位锁定",f=>f.Ships.Any(s=>s.Leg==ForgeLeg.Lock));
        Checkpoint("卸货尚未签收",f=>f.Ships.Any(s=>s.Leg==ForgeLeg.Unload));
        Checkpoint("到港签收",f=>f.Stored>0);
        Checkpoint("精炼在制",f=>f.Work>0);
        foreach(var phase in new[]{ForgePhase.Keel,ForgePhase.Hull,ForgePhase.Engine,ForgePhase.Payload,
            ForgePhase.Inspection,ForgePhase.Trial,ForgePhase.Delivery})
            Checkpoint("船台 "+phase,f=>f.Phase==phase);
        Checkpoint("工坊补货在途",f=>f.Descent>0);
        Checkpoint("工坊签收",f=>f.Ground>0 && f.Descent==0);
        Checkpoint("船队归港",f=>f.Phase==ForgePhase.Complete);
        Check(read.Forge!.Pieces.Count>0 && read.Forge.Pieces.All(p=>p.Hull==read.Forge.Hull &&
            read.Forge.Trace(p.Batch) is {Installed:>0}),"成船构件的船籍、矿源丢失");

        var depleted=World.ForgeStory(ForgeScenario.Depleted);
        Reach(depleted,f=>f.Evacuated,"矿体耗尽");
        var closed=Reload(depleted,"矿坑撤场");
        Check(closed.Forge is {Ore:0,ClosedAt:>0,Extracted:10} && closed.Forge.Batches.Sum(b=>b.Mass)==10,
            "读回后矿权或撤场记录丢失");
        var silver=World.ForgeStory(ForgeScenario.Silver);
        Reach(silver,f=>f.Platform>0,"碎银转运");
        var platform=Reload(silver,"碎银近轨交接");
        Reach(silver,f=>f.Stored>0 || f.Work>0,"碎银到港");
        platform.RunTo(silver.Seconds);
        Equal(silver.Digest(),platform.Digest(),"近轨台读回后重复交割");
        var lift=World.ForgeStory(ForgeScenario.Elevator);
        Reach(lift,f=>f.LiftCargo>0,"电梯装货");
        lift.SetForge(ForgeControl.Power,0);
        var stopped=Reload(lift,"电梯断电在途");
        stopped.SetForge(ForgeControl.Power,1);
        lift.SetForge(ForgeControl.Power,1);
        Reach(lift,f=>f.LiftCargo==0,"电梯卸货");
        stopped.RunTo(lift.Seconds);
        Equal(lift.Digest(),stopped.Digest(),"电梯恢复供电后交割");
        var busy=World.ForgeStory(ForgeScenario.Busy);
        Reach(busy,f=>f.Queue>0,"繁忙港排队");
        var queued=Reload(busy,"繁忙港待泊");
        busy.Step(Day);
        queued.Step(Day);
        Equal(busy.Digest(),queued.Digest(),"排队读回后泊位分配");

        // A newly computed checksum cannot make a forged ledger legitimate.
        string path=target.PathFor(first.Id),backup=target.PathFor(first.Id,true),backupHash=Hash(backup);
        var forged=JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        var batches=forged["State"]!["IndustryState"]!["Forge"]!["Forge"]!["Batches"]!.AsArray();
        var cargo=batches.First(b=>b!["Transit"]!.GetValue<int>()>0)!;
        cargo["Extracted"]=cargo["Extracted"]!.GetValue<int>()+1;
        forged["Checksum"]=SaveStore.CalculateChecksum(JsonSerializer.SerializeToElement(forged));
        File.WriteAllText(path,forged.ToJsonString());
        var rejected=Throws<InvalidDataException>(()=>target.Load(second),"拒绝重新校验过的伪造在途质量");
        Check(rejected.Message.Contains("快照与历史重演结果不符"),"未通过独立重演排除伪造货批");
        using(var cut=File.OpenWrite(path))cut.SetLength(97);
        string broken=Hash(path);
        Throws<InvalidDataException>(()=>target.Load(second),"锻星截断副本拒读");
        var recovered=target.Fork(first.Id,"锻星备份恢复",backup:true);
        Check(recovered.ParentRevisionId==first.RevisionId && recovered.Format==18 &&
            target.Load(recovered).Digest()==Timeline.ReplayAt(story,first.Seconds).Digest() &&
            Hash(path)==broken && Hash(backup)==backupHash,"锻星备份恢复改写原件或调度不符");
        proof.Add($"探冰第 220 天摘要 {reference}。锻星五条历史的货批、船台、工坊补货、耗尽撤场、碎银、电梯和繁忙港共 {saves} 次落盘重演一致。拒绝伪造货批，截断副本由备份另存，备份 SHA-256 {backupHash}。");
        return string.Join("\n\n",proof);
    }
}
