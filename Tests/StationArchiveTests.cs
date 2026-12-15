using Cosmos.Core;
using System.Security.Cryptography;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string StationArchive()
    {
        Check(World.SaveDirectory(12)=="saves-station" && World.SaveDirectory(11)=="saves-survey" &&
            Chapter.Matches(16,"S2.0") && !Chapter.Matches(15,"S2.0") && !Chapter.Matches(16,"S1.1") &&
            !Chapter.Matches(17,"S2.0"),"合港规则与格式混用");
        Check(new World(Seed,CivSettings.Partnership.Extend(12)).HasStation &&
            !new World(Seed,CivSettings.Partnership.Extend(11)).HasStation &&
            !new World(Seed,CivSettings.FarTide.Extend(12)).HasStation &&
            !new World(Seed,CivSettings.Passage).HasStation,"合港机制越过普通世界边界");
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

        World Import(World old,string name,bool upgrade)
        {
            var parent=source.Save(old,name);
            string path=source.PathFor(parent.Id),hash=Hash(path);
            var child=target.ImportChapter(source,parent,name,12);
            var w=target.Load(child);
            Check(child.Kind=="Branch" && child.BranchId!=parent.BranchId && child.Id!=parent.Id &&
                child.ParentId==parent.Id && child.ParentRevisionId==parent.RevisionId &&
                w.Seconds==old.Seconds && w.NextCommandId==old.NextCommandId && Hash(path)==hash &&
                w.AnnualDigests.SequenceEqual(old.AnnualDigests) && w.Stations.SequenceEqual(old.Stations) &&
                w.OrbitHistory.SequenceEqual(old.OrbitHistory) && w.SurveyHistory.SequenceEqual(old.SurveyHistory) &&
                w.Developments.Select(d=>d.Materials).SequenceEqual(old.Developments.Select(d=>d.Materials)),
                name+" 父档、年结、原件或轨道旧账改变");
            if(upgrade)
                Check(w.HasStation && w.Paused && child.Format==16 && child.Rules=="S2.0" &&
                    w.Settings.History?.Previous==old.Settings.History,name+" 年初没有另开合港分支");
            else
                Check(!w.HasStation && child.Format==parent.Format && child.Rules==parent.Rules &&
                    w.Digest()==old.Digest() && w.NextSurveyEvent==old.NextSurveyEvent,name+" 未保留原规则");
            var relay=w.Station(2);
            if(relay.Visible)
            {
                var mapped=w.LegacyRelays.Single(x=>x.Relay.PlanetId==2);
                Check(mapped.Id.Part==OrbitalPart.Relay && mapped.Relay==relay,name+" 旧中继映射");
            }
            proof.Add($"{name} · {parent.Rules} → {child.Rules}，第 {old.Reports.Count} 次年结，发起方 {relay.OwnerPaid}、伙伴 {relay.PartnerPaid}，旧档 SHA-256 {hash}");
            return w;
        }

        // A real joint project, including contributions from both towns. Dim
        // the star after launch until two consecutive unpaid maintenance years.
        var relay=new World(Seed,CivSettings.Partnership.Extend(7));
        relay.RunTo(9*Year);
        Check(relay.Station(2) is {Invested:20,OwnerPaid:10,PartnerPaid:10},"共同出资样本");
        var partial=Import(relay,"旧中继首笔出资",true);
        partial.FinishYear();
        Equal(partial.Station(2).Invested,partial.OrbitHistory.Where(e=>e.Kind=="Contribute").Sum(e=>e.Amount),
            "已投入的材料不得在新分支重新扣除");
        relay.RunTo(55*Year);
        Check(relay.Station(2) is {Active:true,OwnerPaid:50,PartnerPaid:50},"旧中继入轨样本");
        var online=Import(relay,"旧中继在线",true);
        Submit(relay,relay.PreviewLight(.60));
        relay.RunTo(200*Year);
        Check(relay.Station(2) is {Status:"Offline",Visible:true,Invested:100,MissedYears:>=2},"旧中继离线样本");
        var offline=Import(relay,"旧中继离线",true);
        Equal(online.LegacyRelays.Single().Id,offline.LegacyRelays.Single().Id,"停机不能换掉原站号");
        offline.FinishYear();
        Check(offline.Station(2).Invested==100 &&
            offline.OrbitHistory.Where(e=>e.Kind=="Contribute").Sum(e=>e.Amount)==100 &&
            Timeline.Copy(offline).Digest()==offline.Digest(),"离线分支重复扣款或历史丢失");

        var survey=new World(Seed,CivSettings.Partnership.Extend(11));
        survey.RunTo(86*Year);
        Check(survey.WeatherSatellite is {Reserved:8},"立项年界样本");
        var order=Import(survey,"巡天立项当秒",false);
        survey.Step(Year);
        Check(survey.SurveyFleet.Any(c=>c.Arrival>survey.Seconds),"巡天飞行跨年样本");
        var transit=Import(survey,"探路船在途年界",false);
        survey.Step(Year);
        var settled=Import(survey,"巡天已入轨且无在途订单",true);
        Check(settled.WeatherSatellite is {Retired:false} && settled.SurveyMail.SequenceEqual(survey.SurveyMail) &&
            settled.NextSurveyEvent==survey.NextSurveyEvent && settled.NextWeatherEvent==survey.NextWeatherEvent,
            "稳定在轨的服务与通信调度丢失");
        survey.RunTo(95*Year);
        const string reference="1C5A67AC02DA69D5DB014078A7E9C262BC5EF8FFD92E49570049C378176233BF";
        foreach(var w in new[]{survey,order,transit})
        {
            w.RunTo(95*Year);
            Check(w.Digest()==reference && w.AnnualDigests.SequenceEqual(survey.AnnualDigests),"巡天九年历史摘要");
        }
        Submit(survey,survey.PreviewSignal(2,0,1));
        var safe=Import(survey,"巡天回收完成后同秒指令",true);
        Equal(reference,Timeline.ReplayAt(safe,safe.Seconds,0).Digest(),"指令之前必须仍是巡天规则");
        survey.Step(1);
        Import(survey,"巡天年初过一秒",false);

        var story=World.StationStory();
        settled.RunTo(story.Seconds);
        Check(settled.Outpost is {} port && port.Id==story.Outpost!.Id &&
            port.Orders.SequenceEqual(story.Outpost.Orders) && settled.NextStationEvent==story.NextStationEvent &&
            settled.SurveyHistory.SequenceEqual(story.SurveyHistory) && Timeline.Copy(settled).Digest()==settled.Digest(),
            "在轨接续后未能保留巡天历史并进入真实建站流程");
        string before=story.Digest();
        var command=story.SetStationSupply(StationSupply.Delayed);
        var saved=target.Save(story,"延期命令");
        var read=target.Load(saved);
        Equal(story.Digest(),read.Digest(),"合港调度读回");
        Equal(before,Timeline.ReplayAt(read,command.Seconds,command.CommandId!.Value-1).Digest(),"回到补给变化前");
        Throws<InvalidDataException>(()=>Timeline.ReplayCommands(story.Seed,story.Settings,
            story.Events.Select(e=>e==command?e with {Value=1.5}:e),story.Seconds),"拒绝非整数调度");
        var next=Timeline.Copy(read);
        next.Step(52*Day);
        var isolation=next.SetStationModule(StationPart.Antenna,false);
        Check(isolation.TargetId==2 && isolation.Facility==(int)StationPart.Antenna,"舱号混入天体编号");
        var isolated=target.Save(next,"隔离通信舱",saved.Id,saved.RevisionId);
        Equal(next.Digest(),target.Load(isolated).Digest(),"隔离舱段调度读回");
        string primary=target.PathFor(saved.Id),backup=target.PathFor(saved.Id,true),prior=Hash(backup);
        using(var cut=File.OpenWrite(primary))cut.SetLength(97);
        string broken=Hash(primary);
        Throws<InvalidDataException>(()=>target.Load(saved.Id),"合港截断主档拒读");
        var recovered=target.Fork(saved.Id,"合港备份恢复",backup:true);
        Check(recovered.ParentRevisionId==saved.RevisionId && recovered.Format==16 &&
            target.Load(recovered).Digest()==story.Digest() && Hash(primary)==broken && Hash(backup)==prior,
            "合港备份恢复修改原档或调度不符");
        proof.Add($"巡天第 95 次年结摘要 {reference}。合港调度回看、截断副本拒读和备份分支通过，备份 SHA-256 {prior}。");
        return string.Join("\n\n",proof);
    }
}
