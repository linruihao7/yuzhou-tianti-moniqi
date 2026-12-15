using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World EarlyTown(int seed=Seed,int phase=World.ReleaseChapter)
    {
        var w=new World(seed,new CivSettings(Primordial:true).Extend(phase));
        w.Step(30*World.MillionYears);
        Check(w.Settlements.Count>0 && !w.Geological && w.Phase==phase,"首城未落地");
        return w;
    }
    private static void Change(World w,Influence k,int dose=1,int span=1)
    {
        var preview=w.PreviewInfluence(2,0,k,dose,span);
        Check(preview!=null && w.CanConfirm(preview) && w.Confirm(preview) && !w.Confirm(preview),"预览提交或重复保护 "+k);
    }
    private static string PathsWater()
    {
        var w=EarlyTown();var dry=EarlyTown();var normal=EarlyTown();
        string origin=w.Digest();
        var first=w.PreviewInfluence(2,0,Influence.Rain,2,3);
        Check(first!=null && w.Digest()==origin && !w.CanConfirm(first with{Pattern=4}) &&
            !dry.CanConfirm(first) && w.AffectedRegions(2,0,3).Distinct().Count()==3,"选区预览污染");
        Change(w,Influence.Rain,2);
        Change(dry,Influence.Dry,2);
        Check(w.RiskAt(2,0).Flood>dry.RiskAt(2,0).Flood,"洪险方向");
        foreach(var item in new[]{w,dry,normal})item.Step(100*Day);
        int wet=w.Resources(2,0).Water,natural=normal.Resources(2,0).Water,low=dry.Resources(2,0).Water;
        Check(wet>=natural && low<=natural && wet>low && !w.IsAffected(2,0,Influence.Rain),"季节水账未改变");
        Check(w.Resources(2,6).Water==normal.Resources(2,6).Water,"跨流域凭空加水");
        Change(w,Influence.Frost,3);Change(w,Influence.Clear);
        Change(w,Influence.Channel);Change(w,Influence.Vein);Change(w,Influence.Woods);
        Change(w,Influence.Fish);Change(w,Influence.Marsh);Change(w,Influence.Crop);
        w.Step(Year-100*Day-1);
        Change(w,Influence.Spring);w.Step(1);
        Check(Timeline.Copy(w).Digest()==w.Digest(),"年界重演失败");
        return $"第一季余水，雨 {wet}，自然 {natural}，少雨 {low}。未波及非相连地区。跨季、清除、年界重演一致。";
    }
    private static string PathsPeople()
    {
        using var disk=new DiskCase();
        var directions=new HashSet<PathKind>();
        foreach(var clue in new[]{Influence.Echo,Influence.Joint,Influence.Bloom,Influence.Charter,Influence.Archive,Influence.Grove})
        {
            var other=EarlyTown();Change(other,clue);other.Step(9*Year);
            directions.Add(other.Schools.First().Focus);
        }
        Check(directions.Count>=3,"不同知识线索未改变研究方向");
        var w=EarlyTown();w.Step(Year*6);
        int stock=w.Place(0,0)!.Stock;
        var development=w.Development(0);
        Change(w,Influence.Joint);
        Check(w.Development(0).Progress==development.Progress && w.PreviewInfluence(2,0,Influence.Joint)==null,"线索可刷研究");
        Change(w,Influence.Crates,2);
        w.Step(2*Day);
        Check(w.FoodDrops is [{Moving:true,Driver:>0}] && w.Place(0,0)!.Stock==stock,"粮箱提前入账或无承运人");
        var saved=disk.Store.Save(w,"取粮在途");
        var read=disk.Store.Load(saved);
        Check(w.Digest()==read.Digest(),"粮箱重载");
        w.Step(20*Day);
        Check(w.FoodDrops.Count==0 && w.Place(0,0)!.Stock==stock+60 && w.PathLog.Count(x=>x.Kind=="送达")==1,"粮箱未交割");
        read.Step(20*Day);
        Check(w.Digest()==read.Digest(),"交割后读档");
        Change(w,Influence.Hold);long at=w.Seconds;
        w.Step(60*Year);
        Check(w.Development(0).Progress==development.Progress && w.FrozenEra(0) && w.Schools.Any(s=>s.Mentor>0),"时代锁或学徒接班失效");
        Change(w,Influence.Hold);
        w.Step(80*Year);
        Check(CityAges.At(w,0)>=1 && w.Schools.Any(s=>s.Level>=2) && w.PathLog.Any(n=>n.Kind=="传承"),"解除后未运转");
        var prior=Timeline.ReplayAt(w,at,read.NextCommandId-1);
        Check(prior.Digest()==read.Digest() && Timeline.Copy(w).Digest()==w.Digest(),"回退或分支不一致");
        return "留下线索不加点。60 份粮在居民取回后入库一次。保持时代 60 年，师徒照常交接，解除后进入试点。";
    }
    private static string PathsClock()
    {
        string? baseline=null;
        foreach(int speed in new[]{1,4,12})
        {
            var w=EarlyTown();w.Step(135*Day);
            Change(w,Influence.Rain,3,2);
            Change(w,Influence.Bloom);Change(w,Influence.Pass);
            long until=w.SocialEpoch+100*Year;
            while(w.Seconds<until)
            {
                w.Step(Math.Min(until-w.Seconds,speed*Day));
                if(w.Day%23==0){_=w.Resources(2,0);_=w.Industry(0,0,1);}
            }
            baseline??=w.Digest();
            Check(baseline==w.Digest() && Timeline.Copy(w).Digest()==baseline,"步长或查询次序影响历史 "+speed);
        }
        return "1 / 4 / 12 日步长与整段重演，含中途查图、降水、作物线索和山口，百年摘要相同。";
    }
    private static string PathsLegacy()
    {
        using var before=new DiskCase();using var after=new DiskCase();
        var old=EarlyTown(Seed,7);old.Step(12*Year);
        var named=before.Store.Save(old,"远航版年界");
        var hash=old.Digest();
        int age=CityAges.At(old,0);
        var upgraded=after.Store.ImportChapter(before.Store,named,"百川分支");
        var w=after.Store.Load(upgraded);
        Check(w.HasPaths && w.AnnualDigests.SequenceEqual(old.AnnualDigests) &&
            w.Settlements.SequenceEqual(old.Settlements) && CityAges.At(w,0)==age &&
            !w.Station(2).Active && before.Store.Load(named).Digest()==hash,"迁移丢失时代或覆盖原世界");
        w.Step(3*Year);
        Check(Timeline.Copy(w).Digest()==w.Digest(),"迁移后的首年重演不一致");
        return $"格式 11 原件保留，年初另存格式 {upgraded.Format}，继承 {old.AnnualDigests.Count} 年历史与第 {age+1} 阶段。";
    }
}
