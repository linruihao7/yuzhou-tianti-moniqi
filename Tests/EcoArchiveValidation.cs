using Cosmos.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string EcologyVerifiedReads()
    {
        using var temp=new DiskCase();
        var w=new World(Seed,CivSettings.FarTide with { Ecological=true, NaturalPopulation=false });
        w.Step(260*Year);
        Check(w.Confirm(w.PreviewAid(0,0,60)),"长档含末秒命令");
        var slot=temp.Store.Save(w,"长历史");
        var reader=new SaveStore(temp.Root);
        string path=reader.PathFor(slot.Id);
        byte[] bytes=File.ReadAllBytes(path);
        Check(bytes.Length>=1024*1024 && reader.List().Single().Valid,"大档完整校验");
        var first=reader.Load(slot);
        first.Step(Year);
        Equal(w.Digest(),reader.Load(slot).Digest(),"不复用第一次取出的世界");
        var stamp=File.GetLastWriteTimeUtc(path);
        bytes[bytes.Length/2]^=1;
        File.WriteAllBytes(path,bytes);
        File.SetLastWriteTimeUtc(path,stamp);
        Throws<InvalidDataException>(()=>reader.Load(slot),"同长度同改写时间的内容变化必须重新校验");
        Check(!reader.List().Single().Valid,"目录不能复用旧条目");
        return $"生态远汐 260 年，{bytes.Length:N0} 字节，校验后再次读回独立。更改一个字节且还原文件时间时，旧修订和目录均拒绝读取。";
    }

    private static string EcologyArchiveBaseline()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Reports/资源版-旧档基准"));
        var baseline = new SaveStore(root);
        using var scratch = new DiskCase();
        var store = scratch.Store;
        int count = 0;
        foreach(var line in File.ReadLines(Path.Combine(root,"起点.csv")).Skip(1))
        {
            var f = line.Split(',');
            var original = File.ReadAllBytes(baseline.PathFor(f[1]));
            using var json = JsonDocument.Parse(original);
            Equal(f[2],SaveStore.CalculateChecksum(json.RootElement),"旧档源文件校验");
            var slot=baseline.List().Single(s=>s.Id==f[1] && s.Valid);
            var w=baseline.Load(slot);
            Check(!w.Ecological && w.Digest()==f[4],"开局旧规则");
            w.Step(10*Year);
            Equal(f[5],w.Digest(),f[0]+" 十年 M7.2 重演");
            var atTen=store.Save(w,"十年重演");
            var branch=store.ImportEcology(store,atTen,"转入资源版");
            var eco=store.Load(branch);
            Check(eco.Ecological && branch.Rules==World.EcologyRules && branch.Format==5 &&
                eco.ParentRevisionId==atTen.RevisionId && eco.AnnualDigests.SequenceEqual(w.AnnualDigests) &&
                eco.Settlements.SequenceEqual(w.Settlements),"旧年逐项一致");
            Equal(Timeline.ReplayAt(w,w.Seconds-Year).Digest(),Timeline.ReplayAt(eco,w.Seconds-Year).Digest(),"回看导入前");
            var r=eco.Resources(2,0);
            Equal(r.OreMax,r.Ore,"从导入时建账");
            eco.Step(4*Year+21*Day);
            var saved=store.Save(eco,"跨年续跑");
            SameState(eco,store.Load(saved),"接续复验");
            w.Step(1);
            var mid=store.Save(w,"年中旧档");
            Throws<InvalidDataException>(()=>store.ImportEcology(store,mid,"拒绝回填"),"年中不能推断历史采伐量");
            Check(original.SequenceEqual(File.ReadAllBytes(baseline.PathFor(slot.Id))),"原档不可改写");
            count++;
        }
        Equal(4,count,"基准数量");
        return "流畅版四组原始副本的校验、开局、十年摘要均一致。先重演十年，再在新年零秒另存格式 5 生态分支，复验过去一年、今后四年和旧文件原字节。年中过渡被拒绝。";
    }

    private static string EcologyRestoreCuts()
    {
        using var disk = new DiskCase();
        var store = disk.Store;
        var w = new World(Seed, CivSettings.Partnership with { Ecological=true });
        w.Step(2*Year);
        var samples = new List<SaveSlot>();
        void Keep(string label)
        {
            var slot=store.Save(w,label);
            var copy=store.Load(slot);
            SameState(w,copy,label);
            Equal(w.Resources(2,0),copy.Resources(2,0),label+" 林地与海面");
            foreach(int k in new[]{0,1,2})
                Equal(JsonSerializer.Serialize(w.Industry(0,0,k)),JsonSerializer.Serialize(copy.Industry(0,0,k)),label+" 岗位、场存与车载");
            samples.Add(slot);
        }
        Keep("封路前");
        Check(w.Confirm(w.PreviewRoad(0,0,0,true)!),"封路");
        Keep("刚封路");
        foreach(long t in new[]{20*Day-1,20*Day,55*Day-1,55*Day,Year-1,Year,Year+1})
        {
            w.Step(2*Year+t-w.Seconds);
            Keep($"相对秒 {t}");
        }
        int days=0;
        while(w.Industry(0,0,0) is {} b && b.Stock<b.Capacity && ++days<1095)w.Step(Day);
        Check(days<1095,"封路未满仓");
        Keep("满仓");
        w.Step(90*Day);
        Keep("复通前");
        long reopen=w.Seconds;
        Check(w.Confirm(w.PreviewRoad(0,0,0,false)!),"复通");
        Keep("复通后");
        w.Step(12*Year);
        Keep("恢复和耗竭");
        foreach(var slot in samples)
        {
            var copy=store.Load(slot);
            if(copy.NextCommandId==1)Check(copy.Confirm(copy.PreviewRoad(0,0,0,true)!),"重放封路");
            if(copy.NextCommandId==2)
            {
                copy.Step(reopen-copy.Seconds);
                Check(copy.Confirm(copy.PreviewRoad(0,0,0,false)!),"重放复通");
            }
            copy.Step(w.Seconds-copy.Seconds);
            Equal(w.Digest(),copy.Digest(),slot.Name+" 最终状态");
            Check(w.AnnualDigests.SequenceEqual(copy.AnnualDigests),"逐年一致");
        }
        var target=samples[^1];
        var old=w.Digest();
        w.Step(1);
        store.Save(w,"下一秒",target.Id,target.RevisionId);
        string path=store.PathFor(target.Id);
        var bytes=File.ReadAllBytes(path);
        File.WriteAllBytes(path,bytes[..^8]);
        Throws<InvalidDataException>(()=>store.Load(target.Id),"截断拒绝");
        Equal(old,store.Load(target.Id,true).Digest(),"备份保留");
        var node=JsonNode.Parse(bytes)!.AsObject();
        node["RuleVersion"]=World.RuleVersion;
        node["FormatVersion"]=4;
        node["Checksum"]=SaveStore.CalculateChecksum(JsonSerializer.SerializeToElement(node));
        File.WriteAllText(path,node.ToJsonString());
        Throws<InvalidDataException>(()=>store.Load(target.Id),"伪造规则头");
        return $"{samples.Count} 个时刻存读后续跑，含鱼群捕捞与卸货前后、跨年、满仓、复通、恢复和耗竭，逐年及最终摘要一致。截断副本可从上一修订恢复，重签错误规则头被拒绝。";
    }
}
