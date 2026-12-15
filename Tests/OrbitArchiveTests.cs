using Cosmos.Core;
using System.Security.Cryptography;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string OrbitArchive()
    {
        using var originals=new DiskCase();
        using var branches=new DiskCase();
        var source=originals.Store;
        var target=branches.Store;
        static string Hash(string path)
        {
            using var file=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(file));
        }

        var matrix=new List<string>();
        World Import(World old,string title,bool upgrade)
        {
            var parent=source.Save(old,title);
            string path=source.PathFor(parent.Id),sha=Hash(path);
            var slot=target.ImportChapter(source,parent,title,10);
            var copy=target.Load(slot);
            Check(slot.Kind=="Branch" && slot.ParentId==parent.Id && slot.ParentRevisionId==parent.RevisionId &&
                slot.Id!=parent.Id && slot.BranchId!=parent.BranchId && copy.Seconds==old.Seconds &&
                copy.NextCommandId==old.NextCommandId && copy.AnnualDigests.SequenceEqual(old.AnnualDigests) &&
                copy.Settlements.SequenceEqual(old.Settlements) && Hash(path)==sha,title+" 原件、父修订或历史");
            if(upgrade)
                Check(slot.Format==14 && slot.Rules=="S1.0" && copy.HasOrbital && copy.Paused,title+" 未升级");
            else
                Check(slot.Format==parent.Format && slot.Rules==parent.Rules && !copy.HasOrbital &&
                    copy.Digest()==old.Digest() && copy.NextFlightEvent==old.NextFlightEvent &&
                    copy.Logbook.SequenceEqual(old.Logbook),title+" 旧规则或航程改变");
            matrix.Add($"{title}，{parent.Rules} → {slot.Rules}，模拟秒 {old.Seconds}，原件 SHA-256 {sha}");
            return copy;
        }

        Check(World.SaveDirectory(10)=="saves-orbital" && World.SaveDirectory(9)=="saves-revision" &&
            Chapter.Matches(14,"S1.0") && !Chapter.Matches(13,"S1.0") && !Chapter.Matches(14,"R1.1") &&
            !Chapter.Matches(15,"S1.0"),"版本隔离");
        var revision=new World(Seed,CivSettings.Partnership.Extend(9));
        revision.Step(Year);
        var opening=Import(revision,"万象修订版年初",true);
        revision.Step(1);
        var mid=Import(revision,"错开年界一秒",false);
        revision.Step(Year);mid.Step(Year);
        Equal(revision.Digest(),mid.Digest(),"年中旧规则继续一年");
        var orbit=new World(Seed,CivSettings.Passage.Extend(7,StoryMap.Passage));
        orbit.Step(52*Day+1500);
        Check(orbit.Mission(1) is {Stage:FlightStage.Orbit,Airborne:true},"远航版在轨取样");
        var ship=Import(orbit,"远航版移民船在轨",false);
        orbit.Step(Year);ship.Step(Year);
        Equal(orbit.Digest(),ship.Digest(),"在轨任务续跑");
        // An ordinary, unmodified 0.9.20 campaign. Its first ship is in
        // interplanetary flight across the 524th annual boundary.
        var transit=EarlyTown(8888,8);
        transit.Step(524*Year);
        Check(transit.Scene==StoryMap.Ordinary && transit.Mission(1) is {Airborne:true} &&
            transit.Seconds-transit.SocialEpoch==524*Year,"万象版普通开局在飞年界");
        var continued=Import(transit,"普通开局年初仍在飞行",false);
        transit.Step(Year);continued.Step(Year);
        Equal(transit.Digest(),continued.Digest(),"年初飞行分支交付一致");
        Import(new World(Seed,CivSettings.FarTide.Extend(9)),"远汐旧中继",false);

        // Preserve both first-second boundaries. The old inspiration is
        // legal only before R1.1, the next command belongs to R1.1.
        var v=new World(Seed,CivSettings.Partnership.Extend(7));
        v.Step(Year);
        string before=v.Digest();
        Submit(v,v.PreviewInspire(0));
        var vSlot=source.Save(v,"远航版年界启迪");
        var revised=source.Load(source.ImportChapter(source,vSlot,"修订版接续",9));
        string revisedAtOne=revised.Digest();
        var same=Import(revised,"同一指令后连续接续两版",true);
        Equal(before,Timeline.ReplayAt(same,Year,0).Digest(),"两代同一指令之前");
        Submit(revised,revised.PreviewSignal(2,0,0));
        var current=Import(revised,"同秒两代指令边界",true);
        string orbitalAtTwo=current.Digest();
        Change(current,Influence.Frost);
        Equal(before,Timeline.ReplayAt(current,Year,0).Digest(),"第一代指令之前");
        Equal(revisedAtOne,Timeline.ReplayAt(current,Year,1).Digest(),"两代指令之间");
        Equal(orbitalAtTwo,Timeline.ReplayAt(current,Year,2).Digest(),"第二代指令之后");
        _=Timeline.Jump(current,"Cold",1);
        current.Step(Year);
        Equal(current.Digest(),target.Load(target.Save(current,"初轨版续跑")).Digest(),"同秒三代年结");
        revised.Step(Year);
        var next=Import(revised,"次年无新指令接续",true);
        Equal(revisedAtOne,Timeline.ReplayAt(next,Year,1).Digest(),"无指令年界前仍有旧指令边界");
        Submit(revised,revised.PreviewSignal(2,0,1));
        var later=Import(revised,"次年含指令接续",true);
        Equal(revisedAtOne,Timeline.ReplayAt(later,Year,1).Digest(),"两代不同年份回看");

        // Faults are injected only into separate test copies. Verify that
        // neither the corrupt primary nor its good predecessor is rewritten.
        var stable=source.Save(opening,"隔离故障样本");
        string savedHash=Hash(source.PathFor(stable.Id));
        opening.Step(1);
        source.Save(opening,"隔离故障样本第二次",stable.Id,stable.RevisionId);
        string primary=source.PathFor(stable.Id),backup=source.PathFor(stable.Id,true);
        var prior=source.List().Single(s=>s.Id==stable.Id && s.IsBackup && s.Valid);
        Throws<InvalidDataException>(()=>target.RecoverNamedBackup(source,prior,"健康主档"),"健康主档不回退");
        using(var cut=File.OpenWrite(primary))cut.SetLength(97);
        string broken=Hash(primary);
        var invalid=source.List().Single(s=>s.Id==stable.Id && !s.IsBackup);
        Check(!invalid.Valid && prior.RevisionId==stable.RevisionId,"截断副本识别");
        Throws<InvalidDataException>(()=>target.ImportNamed(source,invalid,"坏主档"),"拒绝损坏主档");
        var recovered=target.RecoverNamedBackup(source,prior,"恢复至独立目录");
        Check(recovered.ParentRevisionId==stable.RevisionId && recovered.ParentId==stable.Id &&
            target.Load(recovered).Digest()==source.Load(prior).Digest() &&
            Hash(backup)==savedHash && Hash(primary)==broken,"恢复覆盖源文件或指向错误修订");
        matrix.Add($"截断至 97 字节，主档拒读，备份恢复为 {recovered.Rules} 新分支。主档 SHA-256 {broken}，原件和备份 SHA-256 {savedHash}");
        return string.Join("\n\n",matrix);
    }
}
