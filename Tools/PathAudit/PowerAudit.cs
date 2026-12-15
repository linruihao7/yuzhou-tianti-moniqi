using Cosmos.Core;
using System.Text;
internal static class PowerAudit
{
    public static void Verify(string path)
    {
        using var file=new StreamWriter(Path.Combine(path,"白湾线索与道路.csv"),false,new UTF8Encoding(true)){AutoFlush=true};
        file.WriteLine("种子,首日操作,首日额外研究点,相同提示被拒,白湾学派,本地工艺,走到试点年份,镇上师傅,第90年年初人口,收成,在库,首个提货者,封路后等待,重开后结案天数,粮箱入库,结案,重演一致");
        const long Y=World.YearSeconds,D=World.DaySeconds;
        int delivered=0,lost=0;
        foreach(int seed in new[]{20261212,20261213,8888})
        foreach(var clue in new Influence?[]{null,Influence.Echo,Influence.Joint,Influence.Bloom,Influence.Charter,Influence.Archive,Influence.Grove})
        {
            var world=new World(seed,new CivSettings(Primordial:true).Extend());
            world.Step(30*World.MillionYears);
            int first=world.Development(0).Progress;
            if(clue is {} k && (!world.Confirm(world.PreviewInfluence(2,0,k)!) ||
                world.PreviewInfluence(2,0,k)!=null))throw new Exception("线索重复生效");
            int points=world.Development(0).Progress-first;
            world.Step(90*Y);
            var place=world.Place(0,0)!;int town=place.Id;
            var school=world.SchoolAt(town)!;
            var start=world.PathLog.FirstOrDefault(e=>e.Kind=="试点" && e.Town==town);
            var row=world.Reports[^1].Rows.First(r=>r.CivId==0 && r.RegionId==0);
            world.Step(31*D);
            if(!world.Confirm(world.PreviewRoad(0,0,1,true)!) ||
                !world.Confirm(world.PreviewInfluence(2,0,Influence.Crates)!))throw new Exception("道路或粮箱未提交");
            int startBook=world.GoodsBook.Count;
            world.Step(30*D);
            bool pending=world.FoodDrops.Count==1 && !world.FoodDrops[0].Moving && !world.GoodsBook.Skip(startBook).Any(g=>g.Reason=="领取外来粮箱");
            var mid=Timeline.Copy(world);
            if(!world.Confirm(world.PreviewRoad(0,0,1,false)!) ||
                !mid.Confirm(mid.PreviewRoad(0,0,1,false)!))throw new Exception("未通车");
            int days=0;
            while(world.FoodDrops.Count>0 && days<160){world.Step(D);days++;}
            mid.Step(days*D);
            var pickup=world.PathLog.LastOrDefault(e=>e.Kind=="提货");
            int delta=world.GoodsBook.Skip(startBook).Where(g=>g.Reason=="领取外来粮箱" && g.Place==town).Sum(g=>g.Delta);
            bool expire=world.PathLog.Any(e=>e.Kind=="损耗" && e.Town==town);
            if(expire)lost++;else delivered++;
            if(points!=0 || delta!=(expire?0:30) || !pending || days>=160 || mid.Digest()!=world.Digest())
                throw new Exception($"封路在途重演未对齐 {seed} {clue} {pending} {days} {delta}");
            file.WriteLine(string.Join(",",seed,clue.HasValue?InfluenceInfo.Label(clue.Value):"无",points,clue.HasValue?"是":"未操作",
                Paths.Name(school.Focus),Paths.Technique(school.Focus,school.Line),start?.Year,world.Person(school.Mentor)?.Name,
                row.Population,row.Harvest,place.Stock,world.Person(pickup?.Person??0)?.Name,pending,days,delta,expire?"逾期损耗":"送达","是"));
        }
        if(delivered==0)throw new Exception("所有分支都无法领取");
        Console.WriteLine($"POWER_AUDIT_OK branches=21 duplicate=18 blocked=21 delivery={delivered} expire={lost}");
    }
}
