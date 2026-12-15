using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string FrontierArchives()
    {
        using var before = new DiskCase();
        using var after = new DiskCase();
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Reports/资源版-对账/林场样档"));
        var old = new SaveStore(path);
        var src = old.List().Single(s=>!s.IsBackup && s.Kind=="Manual");
        var bytes = File.ReadAllBytes(old.PathFor(src.Id));
        var snapshot = old.Load(src);
        Check(src.Valid && snapshot.Rules==World.EcologyRules && snapshot.Year==3,"核验上一版实际发布样档");
        var w = snapshot;
        w.Step(5*Year);
        Check(w.SetRoadClosed(0,0,2,true),"在年界保留一条有效封路指令");
        var at = before.Store.Save(w,"矿业交接");
        var prior = File.ReadAllBytes(before.Store.PathFor(at.Id));
        var fork = after.Store.ImportFrontier(before.Store,at,"拓荒分支");
        var copy = after.Store.Load(fork);
        Check(copy.Frontier && copy.Ecological && copy.Rules==World.FrontierRules &&
            fork.Format==6 && fork.ParentRevisionId==at.RevisionId && w.AnnualDigests.SequenceEqual(copy.AnnualDigests)
            && copy.Settlements.SequenceEqual(w.Settlements) && copy.NextCommandId==w.NextCommandId,"原史及期初人口");
        for(int planet=1;planet<=3;planet++)
        for(int area=0;area<12;area++)
        {
            var a=w.Resources(planet,area);
            var b=copy.Resources(planet,area);
            Check(a.Ore==b.Ore && a.Forest==b.Forest && a.Saplings==b.Saplings && a.Water==b.Water &&
                a.Fish==b.Fish && a.Pasture==b.Pasture,"接续时保存三颗行星各地水草、林矿和渔场");
        }
        Equal(Timeline.ReplayAt(w, w.Seconds-Day).Digest(),Timeline.ReplayAt(copy, w.Seconds-Day).Digest(),"回到分支前");
        Check(!copy.SetRoadClosed(0,0,2,true),"已生效的封路不重复");
        Check(copy.SetRoadClosed(0,0,2,false),"原道路仍可复通");
        copy.Step(4*Year+93*Day);
        var target=after.Store.Save(copy,"接续后");
        var reloaded=after.Store.Load(target);
        Check(copy.Digest()==reloaded.Digest() && copy.FrontierLog.SequenceEqual(reloaded.FrontierLog) &&
            copy.Places.SequenceEqual(reloaded.Places) && copy.Expeditions.SequenceEqual(reloaded.Expeditions),"队伍与营地重演");
        w.Step(1);
        var mid = before.Store.Save(w,"年中");
        Throws<InvalidDataException>(()=>after.Store.ImportFrontier(before.Store,mid,"拒绝年中迁移"),"拒绝重复扣年中补给");
        Check(bytes.SequenceEqual(File.ReadAllBytes(old.PathFor(src.Id))) &&
            prior.SequenceEqual(File.ReadAllBytes(before.Store.PathFor(at.Id))),"前版档案完整");

        // Exercise both version boundaries in the same history.
        var original = new World(Seed,CivSettings.Partnership);
        original.Step(2*Year);
        var legacy=before.Store.Save(original,"M7.2");
        var eco=before.Store.ImportEcology(before.Store,legacy,"E1.0");
        var step=before.Store.Load(eco);
        step.Step(3*Year);
        var second=before.Store.Save(step,"生态三年");
        var twice=after.Store.Load(after.Store.ImportFrontier(before.Store,second,"F1.0"));
        Equal(World.RuleVersion,Timeline.ReplayAt(twice,Year).Rules,"首个边界之前");
        Equal(World.EcologyRules,Timeline.ReplayAt(twice,3*Year).Rules,"两个边界之间");
        Equal(World.FrontierRules,twice.Rules,"第二个边界之后");
        return "0.9.12 实际林场样档续跑到第 8 年初，保留 36 地区的林矿、水草、渔场和年界道路，启用格式 6 后跨年复验。原件逐字节一致，另核对 M7.2 → E1.0 → F1.0 两道年界及回看。";
    }
}
