using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static CityArchitecture ArchitectureOf(World w,int region=0) =>
        new(w,w.Settlements.Single(x=>x.CivId==0 && x.RegionId==region && x.Population>0));

    private static string ArchitectureLevels()
    {
        var w=NewCity();
        var completed=new int[8];
        var phases=new int[8,2];
        var retained=new BuildingState?[2];
        var lastLevel=new int[8];
        int staggered=0;
        for(int year=0;year<40;year++)
        {
            var city=ArchitectureOf(w);
            int age=city.Age;
            if(age>0 && city.Started==w.Seconds)
            {
                var existing=city.At(-1,w.Seconds);
                var movedIn=city.At(4,w.Seconds,added:true);
                Check(existing is { Waiting:true, Working:false, Level:>=1 } && existing.Age==age-1,
                    "旧地标在开工前继续使用");
                Check(movedIn is { Waiting:true, Level:0 } && movedIn.Age==age,"新地址没有上一时代的旧屋");
                // The landmark has broken ground before the first ordinary residence.
                long at=w.Seconds+6*Day;
                Check(city.At(-1,at).Working && city.At(2,at).Waiting,"地标与民居分批动工");
                staggered++;
            }
            for(int lot=0;lot<2;lot++)
            {
                int cap=lot==0 ? 1 : 3;
                if(age<=cap) continue;
                var house=city.At(lot,w.Seconds);
                Check(house.Protected && house.Age==cap && !house.Working && !house.Waiting &&
                    house.Level==house.Target && house.Progress==1,"老街停留在实际完工样式");
                retained[lot]??=house;
                Equal(retained[lot]!.Value,house,"后续时代不能重写受保护建筑");
            }
            // The city clock is valid up to, but not including, the next annual account.
            for(int day=0;day<365;day++)
            {
                var state=city.At(-1,w.Seconds+day*Day);
                if(state.Waiting) continue;
                Equal(age,state.Age,"施工时代");
                Equal(city.Theme,state.Family,"同地标升级沿用原有风格");
                Equal(city.Variant(age,-1),state.Variant,"升级不可重新抽取立面");
                Check(state.Progress is >=0 and <=1 && state.Level is >=0 and <=3,"等级与进度范围");
                Check(state.Level>=lastLevel[age],"同一时代不能降级");
                lastLevel[age]=state.Level;
                if(!state.Working)
                {
                    Check(state.Level>0,"已完成的地标至少一级");
                    completed[age]|=1<<(state.Level-1);
                }
                else if(state.Target>=2)
                {
                    Equal(state.Level+1,state.Target,"逐级施工");
                    int order=state.Phase switch { "打基础"=>1, "搭主体"=>2, "封顶修饰"=>4, _=>0 };
                    ref int seen=ref phases[age,state.Target-2];
                    Check(order>0 && order<=seen+1 && order*2>seen,"三个工序不倒退、不跳过");
                    seen|=order;
                }
            }
            w.FinishYear();
        }
        for(int age=0;age<8;age++)
        {
            Equal(7,completed[age],CityAges.Names[age]+" 一级至三级");
            for(int tier=0;tier<2;tier++) Equal(7,phases[age,tier],CityAges.Names[age]+" 升级三个工序");
        }
        Equal(7,staggered,"七次改朝换代均分批施工");
        Check(retained.All(h=>h.HasValue),"两处保留建筑");
        return "逐日检查 40 个社会年。8 个时代的同址地标均经历三级形态，16 次升级依次打基础、搭主体、封顶修饰。七次换代分批施工，两处老屋保留。";
    }

    private static string ArchitectureSeeds()
    {
        var seen=new HashSet<string>();
        var themes=new HashSet<int>();
        for(int seed=Seed-6;seed<=Seed+6;seed++)
        {
            var a=ArchitectureOf(new World(seed));
            var b=ArchitectureOf(new World(seed));
            themes.Add(a.Theme);
            for(int age=0;age<8;age++)
            {
                var lots=Enumerable.Range(0,5).ToArray();
                var families=lots.Select(i=>a.Family(age,i)).ToArray();
                Equal(4,families.Count(f=>f==a.Family(age,-1)),"每五个地块有四个延续主风格");
                Equal(3,Enumerable.Range(0,10).Select(i=>a.Family(age,i)).Distinct().Count(),"两组地块包含两种客居风格");
                Check(Enumerable.Range(-6,6).All(i=>a.Family(age,i)==a.Family(age,-1)),"公共建筑遵循本地主风格");
                Equal(5,lots.Select(i=>a.Variant(age,i)).Distinct().Count(),"不同地块保有独立细节");
                foreach(int lot in lots.Reverse())
                {
                    Equal(families[lot],b.Family(age,lot),"同种子逆序查看仍是同一风格");
                    Equal(a.Variant(age,lot),b.Variant(age,lot),"同种子同地块复现");
                    seen.Add(CityArchitecture.Pattern(age,families[lot]));
                }
            }
        }
        Equal(3,themes.Count,"不同世界能产生三种地标");
        Equal(24,seen.Count,"每个时代的三种样式各有独立名字");
        Equal(24,Enumerable.Range(0,8).SelectMany(i=>Enumerable.Range(0,3)
            .Select(j=>CityArchitecture.Tradition(i,j))).Distinct().Count(),"八个时代的地方风格名互不混淆");
        var read=Winter('B');
        var control=Winter('B');
        read.FinishYear(); control.FinishYear();
        var bay=ArchitectureOf(read);
        var south=ArchitectureOf(read,4);
        Check(bay.Theme!=south.Theme && bay.At(-1,Year).Variant!=south.At(-1,Year).Variant,
            "固定样本中的南谷与白湾拥有不同的街区风格和地标");
        Equal(Year,south.Founded,"新聚落按迁入日期建造");
        Equal(0L,bay.Founded,"原聚落不因迁出重置");
        for(int i=0;i<11;i++)
        {
            foreach(var place in read.Settlements.Reverse())
            {
                var arch=new CityArchitecture(read,place);
                for(int lot=-6;lot<12;lot++)
                    for(int day=0;day<365;day+=13) _=arch.At(lot,read.Seconds+day*Day);
            }
            Equal(control.Digest(),read.Digest(),"查询建筑不消耗资源或改动世界");
            read.FinishYear(); control.FinishYear();
            Equal(control.Digest(),read.Digest(),"后续模拟随机流保持一致");
        }
        return "13 个种子覆盖 24 种样式。白湾和迁入南谷的居民拥有不同街区，同种子逆序查看、反复取样后，连续 11 次年结摘要均与未查看的世界一致。";
    }

    private static string ArchitectureRestore()
    {
        using var disk=new DiskCase();
        void RoundTrip(World world,string label)
        {
            var restored=disk.Store.Load(disk.Store.Snapshot(world,label));
            Equal(world.Digest(),restored.Digest(),label+" 世界摘要");
            foreach(var site in world.Settlements)
            {
                var other=restored.Settlements.Single(s=>s.PlanetId==site.PlanetId && s.CivId==site.CivId && s.RegionId==site.RegionId);
                var a=new CityArchitecture(world,site);
                var b=new CityArchitecture(restored,other);
                Equal(a.Founded,b.Founded,"重载定居时间");
                Equal(a.Started,b.Started,"重载施工起点");
                for(int lot=-6;lot<12;lot++) Equal(a.At(lot,world.Seconds),b.At(lot,restored.Seconds),label+" 重建地块");
            }
        }

        var w=NewCity();
        for(int year=0;year<20 && w.Development(0) is not { ProjectId:2, Progress:>0 and <12, CanInspire:true };year++)
            w.FinishYear();
        w.Step(23*Day);
        Submit(w,w.PreviewInspire(0));
        long start=w.Seconds;
        foreach(var (day,phase) in new[] { (10,"打基础"), (30,"搭主体"), (50,"封顶修饰") })
        {
            w.Step(start+day*Day-w.Seconds);
            var city=ArchitectureOf(w);
            Equal(start,city.Started,"年中启迪从当日开始施工");
            Equal(phase,city.At(-1,w.Seconds).Phase,"年中施工阶段");
            RoundTrip(w,phase);
        }

        var shortage=Winter('B');
        var provisioned=Winter('C');
        shortage.FinishYear(); provisioned.FinishYear();
        var slow=ArchitectureOf(shortage);
        var steady=ArchitectureOf(provisioned);
        Equal(.25f,slow.At(-1,Year).Rate,"缺粮拖慢下一年的施工");
        Equal(.7f,steady.At(-1,Year).Rate,"援粮补齐缺口但没有本地生产盈余");
        Equal(slow.At(-1,Year).Progress,steady.At(-1,Year).Progress,"结算不能重写已完成的工期");
        shortage.Step(240*Day); provisioned.Step(240*Day);
        Check(!slow.At(-1,shortage.Seconds).Working && steady.At(-1,provisioned.Seconds).Working,
            "同一天缺粮的白湾尚未开工，得到援粮的白湾正在升级");
        RoundTrip(shortage,"缺粮及新聚落");
        RoundTrip(provisioned,"援粮后扩建");

        foreach(int gifts in new[]{2,3})
        {
            var branch=Winter('B');
            for(int i=0;i<gifts;i++) Submit(branch,branch.PreviewInspire(0));
            branch.FinishYear();
            var colony=ArchitectureOf(branch,4);
            Equal(gifts,colony.Age,"启迪后饥荒暂停了工坊研发");
            Equal(colony.Age,colony.First,"南谷应从迁入当年的风格起步");
            Check(!colony.At(0,Year).Protected,"新聚落不能凭空继承旧时代民居");
            RoundTrip(branch,"启迪后迁居");
        }
        return "在年中启迪后的三个工序、缺粮与援粮分支、两处跨门槛迁居样本中完成 7 次独立磁盘读写，逐址复算一致。缺粮使次年工期放慢，援粮补足后可提前扩建。";
    }
}
