using Cosmos.Core;
long n=0,ops=0,closures=0,resume=0,pairs=0,years=0;
for(int seed=20261201;seed<=20261212;seed++)
{
    var w=new World(seed,(seed%2==0?CivSettings.Partnership:CivSettings.FarTide) with { Ecological = true, Frontier = true });
    var rng=new Random(seed);
    for(int i=0;i<160 && w.Settlements.Count>0;i++)
    {
        w.Step(rng.Next(1,50)*World.DaySeconds+rng.Next(200));
        var all=new Dictionary<(int c,int r,int k),SiteWork>();
        var ids=new HashSet<int>();
        foreach(var p in w.Settlements)
        {
            int count=0;
            for(int k=0;k<9;k++)
            {
                if(w.Industry(p.CivId,p.RegionId,k) is not {} job)continue;
                n++;
                if(job.Stock+job.Load+job.Delivered!=job.Produced+job.OpeningLoad+job.OpeningStock||
                    job.Stock<0||job.Load<0||job.Delivered<0||job.Produced<0||job.Closed && job.Moving)
                    throw new Exception("货物守恒或封路出错");
                foreach(var person in job.Workers)
                {
                    if(!ids.Add(person.Id)||person.Sick && person.Contribution!=0)throw new Exception("重复派工或病休错误");
                    count++;
                }
                all.Add((p.CivId,p.RegionId,k),job);
            }
            if(count>p.Population)throw new Exception("派工超出人口");
        }
        if(all.Count==0)continue;
        var site=all.ElementAt(rng.Next(all.Count));
        var address=site.Key;
        Preview? change=(i%8) switch
        {
            0 => w.PreviewLight(.88+rng.Next(25)*.01),
            1 => w.PreviewAid(address.c,address.r,rng.Next(10,130)),
            2 => w.PreviewOrbit(2,.97+rng.Next(9)*.01),
            _ => w.PreviewRoad(address.c,address.r,address.k,!site.Value.Closed)
        };
        if(change!=null && w.CanConfirm(change))
        {
            var expected=w.Forecast(change);
            if(!w.Confirm(change))throw new Exception("无法确认");
            if(change.IsRoad){if(change.Value==1)closures++;else resume++;}
            ops++;
            if(!w.Forecast().Rows.Select(x=>x.Harvest).SequenceEqual(expected.Rows.Select(x=>x.Harvest)))
                throw new Exception($"预览差异 {seed} {i}");
            foreach(var ((c,r,k),pre) in all)
            {
                var post=w.Industry(c,r,k)!;
                if(pre.Stock!=post.Stock||pre.Load!=post.Load||pre.Delivered!=post.Delivered||pre.Trip!=post.Trip||pre.Produced!=post.Produced)
                    throw new Exception($"指令前后跳变 {seed} {i} {k}");
            }
        }
        if(i%40==39)
        {
            var replay=Timeline.Copy(w);
            if(replay.Digest()!=w.Digest())throw new Exception($"重演差异 {seed} {i}");
            pairs++;
        }
    }
    years+=w.Reports.Count;
}
Console.WriteLine($"STRESS_OK seeds=20261201-20261212 years={years} actions={ops} closures={closures} reopenings={resume} audits={n} replays={pairs}");
