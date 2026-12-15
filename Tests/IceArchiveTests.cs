using Cosmos.Core;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string IceArchive()
    {
        Check(World.SaveDirectory(13)=="saves-ice" && World.SaveDirectory(12)=="saves-station" &&
            Chapter.Matches(17,"S3.0") && !Chapter.Matches(16,"S3.0") && !Chapter.Matches(17,"S2.0") &&
            !Chapter.Matches(18,"S3.0"),"合港、探冰规则与格式混用");
        Check(new World(Seed,CivSettings.Partnership.Extend(13)).HasIce &&
            !new World(Seed,CivSettings.Partnership.Extend(12)).HasIce &&
            !new World(Seed,CivSettings.FarTide.Extend(13)).HasIce &&
            !new World(Seed,CivSettings.Passage).HasIce,"探冰任务越过普通世界边界");
        using var originals=new DiskCase();
        using var branches=new DiskCase();
        var source=originals.Store;
        var target=branches.Store;
        var proof=new List<string>();
        static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

        World Import(World old,string title,bool upgrade)
        {
            var slot=source.Save(old,title);
            string path=source.PathFor(slot.Id),sha=Hash(path);
            var child=target.ImportChapter(source,slot,title,13);
            var copy=target.Load(child);
            Check(child.Kind=="Branch" && child.Id!=slot.Id && child.BranchId!=slot.BranchId &&
                child.ParentId==slot.Id && child.ParentRevisionId==slot.RevisionId &&
                copy.NextCommandId==old.NextCommandId && copy.Seconds==old.Seconds &&
                copy.AnnualDigests.SequenceEqual(old.AnnualDigests) && Hash(path)==sha &&
                copy.StationHistory.SequenceEqual(old.StationHistory) && copy.NextStationEvent==old.NextStationEvent &&
                JsonSerializer.Serialize(copy.Outpost)==JsonSerializer.Serialize(old.Outpost),
                title+" 原档、父修订或站务记录改变");
            if(upgrade)
                Check(child.Format==17 && child.Rules=="S3.0" && copy.HasIce && copy.Paused && copy.Ice==null &&
                    copy.Settings.History?.Previous==old.Settings.History,title+" 未在安全年界另开探冰分支");
            else
                Check(child.Format==16 && child.Rules=="S2.0" && !copy.HasIce && copy.Digest()==old.Digest(),
                    title+" 沿用合港规则失败");
            proof.Add($"{title} · {slot.Rules} → {child.Rules}，模拟秒 {old.Seconds}，原件 SHA-256 {sha}");
            return copy;
        }

        var station=World.StationStory();
        long start=station.Seconds;
        station.SetStationSupply(StationSupply.Delayed);
        Check(station.Outpost!.Trips.Any(t=>t.Active),"合港立项年界缺少未结船次");
        var pending=Import(station,"合港开工年界",false);
        station.Step(365*Day);
        string prior=station.Digest();
        var safe=Import(station,"站务结清年界",true);
        Equal(Timeline.ReplayAt(station,station.Seconds-1).Digest(),
            Timeline.ReplayAt(safe,safe.Seconds-1).Digest(),"升级前一秒的规则");
        station.SetStationSupply(StationSupply.Normal);
        var same=Import(station,"年界当秒恢复供货",true);
        Equal(prior,Timeline.ReplayAt(same,same.Seconds,same.NextCommandId-2).Digest(),"同秒调度以前必须沿用合港规则");
        station.Step(1);
        Import(station,"合港年界后一秒",false);
        pending.RunTo(start+370*Day);
        const string reference="D23C86ADA396E9936F5F7D95F70A15A7D9EDA833E312C0E3D5C25A9EDD81A499";
        Equal(reference,pending.Digest(),"合港版延误线第 370 天摘要");
        safe.Step(Year);
        Equal(safe.Digest(),target.Load(target.Save(safe,"探冰分支次年")).Digest(),"年界升级次年重演");

        var story=World.IceStory();
        string original=story.Digest();
        var off=story.SetIce(IceControl.Relay,0);
        string disconnected=story.Digest();
        story.SetIce(IceControl.Relay,1);
        var first=target.Save(story,"中继同秒恢复");
        var read=target.Load(first);
        Equal(story.Digest(),read.Digest(),"探冰调度读回");
        Equal(original,Timeline.ReplayAt(read,off.Seconds,off.CommandId!.Value-1).Digest(),"中继关闭前");
        Equal(disconnected,Timeline.ReplayAt(read,off.Seconds,off.CommandId.Value).Digest(),"中继同秒重开前");
        foreach(var bad in new[]{off with {Value=.5},off with {OldValue=0},off with {Facility=999},off with {TargetId=2}})
            Throws<InvalidDataException>(()=>Timeline.ReplayCommands(story.Seed,story.Settings,
                story.Events.Select(e=>e==off?bad:e),story.Seconds),"探冰调度参数被篡改");

        // Neither city may use a measurement before its own decoding time.
        var sourceMission=read.Ice!;
        for(int j=0;j<256 && sourceMission.Reports.Count==0 && read.NextIceEvent<long.MaxValue;j++)
            read.RunTo(read.NextIceEvent);
        var unsent=target.Load(target.Save(read,"探冰首扫未发送"));
        Check(unsent.Digest()==read.Digest() && unsent.Ice is {Separated:true} split &&
            split.Reports is [{Sent:0,Received:0,Decoded:0}] && split.Probe==sourceMission.Probe &&
            split.Mother==sourceMission.Mother,"首扫档丢失母子编号或提前发送");
        for(int j=0;j<256 && !sourceMission.Reports.Any(r=>r.InTransit) && read.NextIceEvent<long.MaxValue;j++)
            read.RunTo(read.NextIceEvent);
        var mail=sourceMission.Reports.First(r=>r.InTransit);
        var second=target.Save(read,"探冰报告在途",first.Id,first.RevisionId);
        var flight=target.Load(second);
        var mission=flight.Ice!;
        Check(read.Digest()==flight.Digest() && flight.NextIceEvent==read.NextIceEvent &&
            mission.Reports.SequenceEqual(sourceMission.Reports) && mission.Known(mission.Owner,mail.Site,flight.Seconds)==null &&
            mission.Known(mission.Ally,mail.Site,flight.Seconds)==null,"在途报告被提前采用");
        read.RunTo(mail.Due);
        flight.RunTo(mail.Due);
        var delivered=target.Load(target.Save(flight,"探冰首报待解译"));
        var arrival=delivered.Ice!.Reports.Single(r=>r.Id==mail.Id);
        Check(read.Digest()==flight.Digest() && delivered.Digest()==flight.Digest() &&
            arrival.Received==mail.Due && arrival.Decoded==0 &&
            delivered.Ice.Known(mission.Owner,mail.Site,delivered.Seconds)==null,"读回后的到达或解译时刻错误");
        delivered.RunTo(arrival.Next);
        var local=target.Load(target.Save(delivered,"首报已解译未共享"));
        Check(local.Digest()==delivered.Digest() && local.Ice!.Known(mission.Owner,mail.Site,local.Seconds)?.Id==mail.Id &&
            local.Ice.Known(mission.Ally,mail.Site,local.Seconds)==null,"读回后双方共享了未转发的知识");

        // Continue from each actual disk load, comparing to a second world
        // that has not been saved since the first receipt.
        var checkpoints=new[]{IcePhase.Release,IcePhase.Traverse,IcePhase.Retrace,IcePhase.Ascent,
            IcePhase.Returning,IcePhase.Lab,IcePhase.Complete};
        foreach(var phase in checkpoints)
        {
            for(int j=0;j<256 && delivered.Ice!.Phase!=phase && delivered.NextIceEvent<long.MaxValue;j++)
                delivered.RunTo(delivered.NextIceEvent);
            Check(delivered.Ice!.Phase==phase,"未到达探冰读档点 "+phase);
            local.RunTo(delivered.Seconds);
            local=target.Load(target.Save(local,"探冰采样 "+phase));
            var m=local.Ice!;
            Check(local.Digest()==delivered.Digest() && local.NextIceEvent==delivered.NextIceEvent &&
                m.Rover==mission.Rover && m.Capsule==mission.Capsule &&
                m.Remaining+m.OnRover+m.InCapsule+m.Laboratory==m.Deposit &&
                (phase==IcePhase.Complete?m.Laboratory>0 && m.Researched==local.Seconds:m.Laboratory==0),
                "巡视、封存或实验室接收读回错误 "+phase);
        }

        // A valid checksum alone must not let a forged observation through.
        string path=target.PathFor(first.Id),backup=target.PathFor(first.Id,true),backupHash=Hash(backup);
        var forged=JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        var messages=forged["State"]!["IndustryState"]!["Ice"]!["Ice"]!["Reports"]!.AsArray();
        messages.Single(r=>r!["Id"]!.GetValue<int>()==mail.Id)!["Decoded"]=mail.Sent;
        forged["Checksum"]=SaveStore.CalculateChecksum(JsonSerializer.SerializeToElement(forged));
        File.WriteAllText(path,forged.ToJsonString());
        var rejected=Throws<InvalidDataException>(()=>target.Load(second),"拒绝重新校验过的伪造解译时间");
        Check(rejected.Message.Contains("快照与历史重演结果不符"),"没有通过独立重演核对伪造解译时间");
        using(var cut=File.OpenWrite(path))cut.SetLength(97);
        string broken=Hash(path);
        Throws<InvalidDataException>(()=>target.Load(second),"探冰截断副本拒读");
        var recovered=target.Fork(first.Id,"中继备份恢复",backup:true);
        Check(recovered.ParentRevisionId==first.RevisionId && recovered.Format==17 &&
            target.Load(recovered).Digest()==story.Digest() && Hash(path)==broken && Hash(backup)==backupHash,
            "探冰备份恢复改写原件或调度不符");
        proof.Add($"合港版延误线第 370 天摘要 {reference}。探冰同秒调度、首扫、传输、到达、解译与七个分离至签收时点读回一致。伪造解译被拒，截断副本从备份另存，备份 SHA-256 {backupHash}。");
        return string.Join("\n\n",proof);
    }
}
