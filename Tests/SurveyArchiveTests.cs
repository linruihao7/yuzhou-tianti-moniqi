using Cosmos.Core;
using System.Security.Cryptography;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string SurveyArchive()
    {
        Check(World.SaveDirectory(11)=="saves-survey" && World.SaveDirectory(10)=="saves-orbital" &&
            Chapter.Matches(15,"S1.1") && Chapter.Matches(14,"S1.0") && !Chapter.Matches(14,"S1.1") &&
            !Chapter.Matches(15,"S1.0") && !Chapter.Matches(16,"S1.1"),"巡天版与初轨版版本隔离");
        Check(new World(Seed,CivSettings.Partnership.Extend()).HasSurvey &&
            !new World(Seed,CivSettings.FarTide.Extend()).HasSurvey &&
            !new World(Seed,CivSettings.Passage).HasSurvey,"普通世界与故事规则混用");

        using var originals=new DiskCase();
        using var branches=new DiskCase();
        var source=originals.Store;
        var target=branches.Store;
        static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        World Import(World old,string title,bool upgrade)
        {
            var slot=source.Save(old,title);
            string path=source.PathFor(slot.Id),hash=Hash(path);
            var branch=target.ImportChapter(source,slot,title,11);
            var copy=target.Load(branch);
            Check(slot.Format==14 && slot.Rules=="S1.0" && branch.Kind=="Branch" &&
                branch.Id!=slot.Id && branch.BranchId!=slot.BranchId && branch.ParentId==slot.Id &&
                branch.ParentRevisionId==slot.RevisionId && copy.Seconds==old.Seconds &&
                copy.NextCommandId==old.NextCommandId && copy.AnnualDigests.SequenceEqual(old.AnnualDigests) &&
                Hash(path)==hash,title+" 来源与历史");
            if(upgrade)
                Check(branch.Format==15 && branch.Rules=="S1.1" && copy.HasSurvey && copy.Paused &&
                    copy.Settings.History?.Previous==old.Settings.History,title+" 年界升级");
            else
                Check(branch.Format==14 && copy.HasOrbital && !copy.HasSurvey && copy.Digest()==old.Digest() &&
                    copy.WeatherSatellite?.Order==old.WeatherSatellite?.Order &&
                    copy.NextWeatherEvent==old.NextWeatherEvent && copy.WeatherHistory.SequenceEqual(old.WeatherHistory),
                    title+" 改动了旧订单或调度");
            return copy;
        }

        // Three rules start in one second, separated by commands. Scrubbing
        // across the last input must expose the original S1.0 intermediate state.
        var first=new World(Seed,CivSettings.Partnership.Extend(9));
        first.Step(Year);
        string before=first.Digest();
        Submit(first,first.PreviewSignal(2,0,0));
        var parent=source.Save(first,"修订版首条信号");
        var orbital=source.Load(source.ImportChapter(source,parent,"初轨版接续",10));
        string initial=orbital.Digest();
        Change(orbital,Influence.Frost);
        var survey=Import(orbital,"同秒转入巡天",true);
        string migrated=survey.Digest();
        Change(survey,Influence.Clear);
        survey.Step(Year);
        var saved=target.Save(survey,"巡天版续跑");
        var replay=target.Load(saved);
        Equal(before,Timeline.ReplayAt(replay,Year,0).Digest(),"旧信号前");
        Equal(initial,Timeline.ReplayAt(replay,Year,1).Digest(),"初轨版指令前");
        Equal(migrated,Timeline.ReplayAt(replay,Year,2).Digest(),"巡天版指令前");
        Equal(survey.Digest(),replay.Digest(),"三版同秒边界读回");
        var auto=source.Snapshot(orbital,"旧档快照");
        Throws<InvalidDataException>(()=>target.ImportNamed(source,auto,"自动导入"),"自动快照不参与批量接续");

        var old=new World(Seed,CivSettings.Partnership.Extend(10));
        old.Step(Year+1);
        var mid=Import(old,"年界后一秒",false);
        old.RunTo(85*Year);
        mid.RunTo(old.Seconds);
        Equal(old.Digest(),mid.Digest(),"年中分支逐年续跑");
        var safe=Import(old,"气象任务前一年",true);
        Equal(Timeline.ReplayAt(old,84*Year).Digest(),Timeline.ReplayAt(safe,84*Year).Digest(),"年界前回看");
        safe.Step(2*Year);
        var stable=target.Save(safe,"新规则跨年");
        Equal(safe.Digest(),target.Load(stable).Digest(),"新规则独立落盘");
        var later=Timeline.Copy(safe);
        later.Step(Day);
        target.Save(later,"隔离样本续写",stable.Id,stable.RevisionId);
        string primary=target.PathFor(stable.Id),backup=target.PathFor(stable.Id,true);
        string priorHash=Hash(backup);
        using(var cut=File.OpenWrite(primary))cut.SetLength(97);
        string broken=Hash(primary);
        Throws<InvalidDataException>(()=>target.Load(stable.Id),"拒绝损坏的新版主档");
        var recovered=target.Fork(stable.Id,"巡天版备份分支",backup:true);
        Check(recovered.ParentRevisionId==stable.RevisionId && recovered.Format==15 &&
            target.Load(recovered).Digest()==safe.Digest() && Hash(primary)==broken && Hash(backup)==priorHash,
            "巡天版备份恢复改动了原件或指错修订");
        old.Step(Year);
        Check(old.WeatherSatellite is {Reserved:8,Launch:0},"首星预留年界");
        var reserved=Import(old,"立项当秒",false);
        old.Step(Year);
        Check(old.WeatherSatellite is {Orbit:>0,Retired:false},"在役年界");
        var flying=Import(old,"在役跨年",false);
        old.Step(8*Year);
        Check(old.WeatherSatellite is {Orbit:>0,Retired:true},"退役留轨年界");
        var retired=Import(old,"退役留轨",false);
        // 0.10.0, Reports/初轨版-航天核账/货批与读档.csv, nine years after reservation.
        const string reference="4E4BB4420F9D5593F778B69D64D17C397052CA111644B392DD49BB60C6EC97D8";
        foreach(var w in new[]{old,reserved,flying,retired})
        {
            w.RunTo(95*Year);
            Check(w.Digest()==reference && w.AnnualDigests.SequenceEqual(old.AnnualDigests),
                "初轨版九年对照或逐年摘要改变");
        }
        return $"格式 14 与 15 隔离。同秒三版、无指令年界和年中接续，新版截断副本从备份另存。预留、在役及退役留轨各自续跑，初轨版第 95 次年结摘要 {reference}。";
    }
}
