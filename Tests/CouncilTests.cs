using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static Observation Story(StoryMap id)=>Observation.Library.Single(x=>x.Map==id);

    private static string CouncilArchive()
    {
        using var after=new DiskCase();
        using var before=new DiskCase();
        foreach(string legacy in new[]{"拓荒版-对账/矿镇样档","资源版-对账/林场样档"})
        {
            var old=new SaveStore(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Reports",legacy)));
            var src=old.List().First(x=>x.Valid && !x.IsBackup && x.Kind=="Manual");
            var bytes=File.ReadAllBytes(old.PathFor(src.Id));
            var w=old.Load(src);
            if((w.Seconds-w.SocialEpoch)%Year!=0)w.FinishYear();
            var name=before.Store.Save(w,"原始年初");
            var upgraded=after.Store.ImportChapter(before.Store,name,"双文明接续",3);
            var v=after.Store.Load(upgraded);
            Check(v.HasCouncil && v.Rules=="D1.0" && upgraded.Format==7 && upgraded.ParentRevisionId==name.RevisionId &&
                v.AnnualDigests.SequenceEqual(w.AnnualDigests) && v.Settlements.SequenceEqual(w.Settlements) &&
                w.Civilizations.SequenceEqual(v.Civilizations) && v.NextCommandId==w.NextCommandId &&
                (!w.Frontier || w.Expeditions.SequenceEqual(v.Expeditions) && w.Places.SequenceEqual(v.Places)),"原历史与营地");
            Equal(Timeline.ReplayAt(w,w.Seconds-Day).Digest(),Timeline.ReplayAt(v,w.Seconds-Day).Digest(),"年界前原规则");
            v.Step(Year+16*Day);
            Equal(v.Digest(),Timeline.Copy(v).Digest(),"分支后重演");
            w.Step(1);
            var mid=before.Store.Save(w,"过了一秒");
            Throws<InvalidDataException>(()=>after.Store.ImportChapter(before.Store,mid,"年中",3),"未到新年");
            Check(bytes.SequenceEqual(File.ReadAllBytes(old.PathFor(src.Id))),"上版样档内容不变");
        }
        return "从各自发行包的矿镇、林场样档建立年初分支，旧历史逐年一致。错开 1 秒拒绝，原始字节未变。";
    }

    private static string CouncilBorder()
    {
        var a=Story(StoryMap.River).Create(false);
        var b=Story(StoryMap.River).Create(true);
        Check(a.Civilizations.Count==4 && a.Nations.Count==4 && a.Borders.Count==3,"四方三道");
        Check(a.KnownStock(1,2)==null && a.KnownStock(2,3)==null && a.KnownStock(1,0)==164+18 &&
              a.Mutual(2,1)==a.Mutual(1,2) && !a.CanPass(2,1),"接触前库存保密和双方对称");
        Check(a.CanPass(0,1) && a.CanPass(3,0) && !b.CanPass(0,1) && !b.CanPass(3,0),"按场区借路");
        var test=a.Forecast(a.PreviewRoad(0,0,4,true));
        Check(test.Diplomacy.All(e=>e.Kind!="Food") && a.CanPass(0,1),"草案封路，现有道路未改");
        a.FinishYear();b.FinishYear();
        Check(b.Reports[0].Diplomacy.Count(e=>e.Kind=="Refuse" && e.Text.Contains("封路"))==3 &&
            b.Reports[0].Rows.Sum(r=>r.FoodSent)==0 && a.Mutual(0,1).Trust==10 && b.Mutual(0,1).Trust==0 &&
            !b.RoadClosed(1,1,4) && !b.RoadClosed(0,10,4),"封路只作用于正确地址，不偷运");
        Check(b.SetRoadClosed(0,0,4,false) && b.CanPass(0,1),"转运场恢复通行");
        b.FinishYear();
        Check(b.CouncilLog.Any(e=>e.Kind=="Pass" && e.Year==2) && Timeline.Copy(b).Digest()==b.Digest(),"通行日志和重演");
        Check(a.KnownStock(2,3)==null && b.Mutual(2,3).ContactYear==1 && b.Mutual(2,3).Trust==0,"借道改变迁徙与新相遇的时点");
        a.FinishYear();
        Check(a.Mutual(2,3).ContactYear==2 && a.Borders.Count>3 && a.Borders.Where(k=>k.First!=0).All(p=>p.Terms.Trust==0 &&
            a.KnownStock(p.First,p.Second)==a.Civilizations[p.Second].Stock),"新相遇不继承别方信任");
        return "开局 4 方共 3 条已知通道。未接触查不到库存，封闭白湾转运场 3 次拒绝且无援粮，复通后记录新许可。";
    }

    private static string CouncilGrain()
    {
        var w=Story(StoryMap.River).Create(false);
        var initial=w.Digest();
        var claims=new GrainClaim[]{new(1,1,18,0),new(2,3,41,0),new(3,4,28,0)};
        for(int i=0;i<=100;i++)
        {
            var requests=claims.Select((c,n)=>c with {Promised=(i+7*n)%23}).ToArray();
            var result=World.DivideGrain(i,requests);
            Equal(Math.Min(i,87),result.Sum(),"有限总量");
            Check(result.SequenceEqual(World.DivideGrain(i,requests.Reverse().ToArray()).Reverse()) &&
                result.All(r=>r>=0) && result.Select((r,k)=>r<=requests[k].Need).All(b=>b),"序无关且均不超需");
        }
        Check(World.DivideGrain(8,[new(5,3,74,0),new(3,0,12,8)]).SequenceEqual([0,8]),"已签保供优先");
        _=w.Forecast();
        Equal(initial,w.Digest(),"外交意向只读");
        var r=w.FinishYear();
        var offered=r.Diplomacy.Where(e=>e.Kind=="Food").ToArray();
        Check(offered.Length==3 && offered.All(c=>c.Available==65 && c.Reserve==101) &&
            offered.Select(g=>g.Amount).SequenceEqual([14,31,20]) && offered.Sum(g=>g.Requested)==87,"三方真实分配");
        Equal(65,r.Rows.Sum(t=>t.FoodReceived),"三方收粮");
        Equal(65,r.Rows.Sum(t=>t.FoodSent),"只出一批");
        Check(w.SetRoadClosed(0,0,4,true),"承诺后切断路");
        r=w.FinishYear();
        Check(r.Diplomacy.Any(e=>e.Kind=="Breach"&&e.PledgeEventId!=null&&e.TrustAfter<e.TrustBefore),
            "有条件承诺未兑现能追查原单");
        return "101 种可分量正反序一致。白湾留 101 粮，可分 65 粮，按 18、41、28 的请求实付 14、31、20；下一年封路能回查旧约。";
    }

    private static string CouncilCharters()
    {
        var w=Story(StoryMap.River).Create(false);
        int place=w.Place(0,10)!.Id;
        w.RunTo(17*Year);
        Check(w.Dispatches.Single().Delivered==0 && w.CouncilLog.Any(e=>e.Kind=="Petition" && e.PlaceId==place),"聚落提出申请");
        var r=w.FinishYear();
        var nation=w.NationById(4)!;
        var c=w.Compacts.Single();
        Check(nation.Parent==0 && nation.Seat==place && nation.Mobility==w.NationById(0)!.Mobility &&
              w.Place(4,10)?.Id==place && w.Place(0,10)==null && c.Balance==c.Principal && c.Principal>0,"分立后继承与债务");
        var town=r.Rows.Single(x=>x.CivId==0 && x.RegionId==10);
        Check(w.Civilizations[4].Population==town.FinalPopulation && w.Civilizations[4].Stock==town.Remaining &&
              w.Mutual(0,4).Contacted && w.Industry(4,10,0)!=null && w.Industry(0,10,0)==null,"人口、余粮及作业归属");
        w.RunTo(25*Year);
        Check(w.Civilizations.Count==5 && !w.Civilizations[4].Alive && w.Authority(4)==0 && w.Place(0,10)?.Id==place &&
              w.Compacts.Single().PartyB==4 && w.Compacts.Single().Balance==0 &&
              w.CouncilLog.Count(e=>e.Kind=="Repay")==c.Principal,"并回后保留旧约，逐次还款");
        var letter=w.Dispatches.Last();
        w.RunTo(letter.Due-1);Equal(0L,w.Dispatches.Last().Delivered,"未到时不收信");
        w.Step(1);
        Check(w.Dispatches.Last().Delivered==letter.Due && w.Dispatches.Last().DeliveredTo==0 &&
              w.Dispatches.Last().Addressee==4,"到达时追溯继任接收方");
        w.RunTo(90*Year);
        Check(w.NationById(4)?.Successor==0 && w.NationById(5)?.Began>25,"退役编号不再次使用");
        return $"白鹭滩城址 {place} 第 18 年归 4 号自治领，6 次还清借款，第 25 年并回。信使在 90 天期限由白湾接收，新自治领另用 5 号。";
    }

    private static string CouncilReplay()
    {
        var story=Story(StoryMap.River);
        var fast=story.Create(false);var daily=story.Create(false);var map=story.Create(false);
        fast.RunTo(100*Year);
        for(int i=0;i<100;i++)
        {
            int start=map.Civilizations.Sum(c=>c.Population);
            for(int day=0;day<365;day++)daily.Step(Day);
            string hash=map.Digest();
            foreach(var b in map.Borders){_=map.KnownStock(b.First,b.Second);_=map.Seat(b.Second);}
            _=map.Forecast();
            Equal(hash,map.Digest(),"切换视角不写历史");
            var r=map.FinishYear();
            Equal(start+r.Rows.Sum(x=>x.Births-x.Deaths),map.Civilizations.Sum(c=>c.Population),"自治分合守恒");
            Equal(map.Civilizations.Sum(c=>c.Population),map.Settlements.Sum(t=>t.Population)+map.PioneerPopulation,"家庭与途中人数");
            Equal(r.Rows.Sum(x=>x.FoodSent),r.Rows.Sum(x=>x.FoodReceived),"粮食收付");
            Check(map.Civilizations.All(c=>c.Stock==map.Settlements.Where(x=>x.CivId==c.Id).Sum(x=>x.Stock)) &&
                map.Settlements.All(s=>s.Stock>=0 && s.PlanetId==map.HomePlanet(s.CivId)),"按归属核仓");
            Check(fast.AnnualDigests[i]==daily.AnnualDigests[i] && fast.AnnualDigests[i]==map.AnnualDigests[i],"三路径一致");
        }
        long[] cuts=[Year-1,Year,17*Year,17*Year+90*Day-1,17*Year+90*Day,18*Year,19*Year+1,
            24*Year,25*Year-1,25*Year,25*Year+90*Day-1,25*Year+90*Day];
        using var folder=new DiskCase();
        var sample=story.Create(false);var reference=story.Create(false);reference.RunTo(26*Year);
        foreach(long time in cuts)
        {
            sample.RunTo(time);
            var resumed=folder.Store.Load(folder.Store.Save(sample,"河谷年表"));
            Equal(sample.Digest(),resumed.Digest(),"转交时刻恢复");
            Check(sample.Nations.SequenceEqual(resumed.Nations) && sample.Dispatches.SequenceEqual(resumed.Dispatches) &&
                sample.Compacts.SequenceEqual(resumed.Compacts) && sample.CouncilLog.SequenceEqual(resumed.CouncilLog),"政区与消息原序");
            resumed.RunTo(26*Year);
            Check(resumed.AnnualDigests.SequenceEqual(reference.AnnualDigests) && resumed.Digest()==reference.Digest(),"同刻未来一致");
        }
        return $"四方逐日、快进、查图各 100 年，逐年相同，{cuts.Length} 次磁盘恢复后外交与城址一致。";
    }
}
