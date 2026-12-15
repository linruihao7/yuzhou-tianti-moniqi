using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private const long Million = 1_000_000L * Year;
    private const long Limit = 30 * Million;

    private static World Primordial(int seed = Seed) => new(seed, new CivSettings(Primordial: true));

    // 隔离岬海的演化窗口。烬砂过热，远汐调至外界后过冷。T40 的十个自然样本不使用此布置。
    private static World IsolatedCape(bool storage = false)
    {
        var world = storage ? new World(Seed, new CivSettings(BayPreference: .15, Primordial: true)) : Primordial();
        Submit(world, world.PreviewOrbit(3, 2));
        Check(!world.Life(1).Habitable && world.Life(2).Habitable && !world.Life(3).Habitable, "隔离岬海环境");
        return world;
    }

    private static World NewCity(bool storage = false)
    {
        var world = IsolatedCape(storage);
        world.Paused = false;
        world.Step(Limit);
        Check(!world.Geological && world.Settlements.Count == 1, "岬海样本须在三千万年内建立首城");
        return world;
    }

    private static string GeologicalClock()
    {
        Equal(Million, World.MillionYears, "百万年秒数");
        var world = IsolatedCape();
        Check(world.Primordial && world.Geological && world.SocietyStart == -1, "无文明地质开局");
        Equal(0, world.Settlements.Count, "起始应无聚落");
        Equal(3, world.Biospheres.Count, "三个独立生命时钟");
        Check(world.Biospheres.All(l => l.Stage == LifeStage.Barren), "三颗行星初始无生命");
        Equal(Million, world.NextEvolutionSeconds, "最早的自然抽取时刻");
        var rng = world.Life(2).RandomState;
        world.Advance(Million);
        Equal(0L, world.Seconds, "暂停时地质时钟不变");
        world.Step(Million - 1);
        Equal(Million - 1, world.Life(2).StableSeconds, "宜居窗口到秒累计");
        Equal(rng, world.Life(2).RandomState, "提前一秒不可抽取");
        Submit(world, world.PreviewOrbit(2, .70));
        Check(!world.Life(2).Habitable, "调近后地区均过热");
        Equal(0L, world.Life(2).StableSeconds, "失宜立即清空未满窗口");
        world.Step(Million + 71);
        Equal(rng, world.Life(2).RandomState, "持续失宜不能抽取");
        Submit(world, world.PreviewOrbit(2, 1));
        Equal(world.Seconds + Million, world.NextEvolutionSeconds, "恢复后必须重新积累一整窗口");
        world.Step(Million - 1);
        Equal(rng, world.Life(2).RandomState, "恢复后原有零头不得保留");
        world.Step(1);
        Check(rng != world.Life(2).RandomState, "满百万年应恰好执行一次自然判定");
        Equal(0, world.Reports.Count + world.AnnualDigests.Count, "无生命时期不生成年报");
        var control = IsolatedCape();
        control.Step(Million);
        Equal(control.Life(2).RandomState, world.Life(2).RandomState, "相同有效窗口抽取次数");
        Equal(control.Life(2).Stage, world.Life(2).Stage, "相同随机流应得到相同起源结果");
        // 从 SplitMix64 独立预计算四个卡在百分比临界点的岬海首抽值。它们不进入平衡样本。
        foreach (var (seed, draw) in new[] { (20261395, 30), (20261403, 31), (20261241, 20), (20261280, 21) })
        {
            var boundary = Primordial(seed);
            bool origin = draw >= 30;
            if (!origin) Submit(boundary, boundary.PreviewSeed(2, 4));
            boundary.Step((origin ? 1 : 4) * Million - 1);
            Equal(origin ? LifeStage.Barren : LifeStage.Complex, boundary.Life(2).Stage, "不能提前执行概率判定");
            boundary.Step(1);
            var expected = draw switch
            {
                30 => LifeStage.Microbes, 31 => LifeStage.Barren, 20 => LifeStage.Settled, _ => LifeStage.Complex
            };
            Equal(expected, boundary.Life(2).Stage, $"首抽 {draw} 的演化边界");
        }
        return "在百万年窗口还差一秒时使岬海过热。持续失宜不消耗随机数，恢复后重新累计整窗，无文明期间未生成逐年账本。另以首抽 30、31 和 20、21 分别验证起源 30% 与智慧 20% 两侧的边界。";
    }

    private static string Dormancy()
    {
        var world = IsolatedCape();
        Submit(world, world.PreviewSeed(2, 4));
        world.Step(2 * Million);
        Equal(LifeStage.Microbes, world.Life(2).Stage, "尚未满三百万年");
        Submit(world, world.PreviewOrbit(2, .70));
        world.Step(Million - 1);
        var sleeping = world.Life(2);
        Check(sleeping.Dormant && !sleeping.Habitable, "微生物应进入休眠");
        Equal(LifeStage.Microbes, sleeping.Stage, "宽限期内不灭绝");
        Equal(Million - 1, sleeping.HostileSeconds, "失宜时间到秒");
        Submit(world, world.PreviewOrbit(2, 1));
        Check(!world.Life(2).Dormant && world.Life(2).Stage == LifeStage.Microbes, "宽限期内恢复宜居应苏醒");
        Equal(0L, world.Life(2).HostileSeconds, "苏醒重置失宜计时");
        world.Step(Million + 1);
        Equal(LifeStage.Microbes, world.Life(2).Stage, "连续宜居条件中断后须重新累计");
        Submit(world, world.PreviewOrbit(2, .70));
        world.Step(Million);
        Equal(LifeStage.Barren, world.Life(2).Stage, "连续失宜百万年回到无生命");
        Check(world.EvolutionLog.Any(e => e.PlanetId == 2 && e.Before == LifeStage.Microbes && e.After == LifeStage.Barren),
            "必须保留灭绝历史");
        return "在休眠宽限期结束前一秒恢复宜居，微生物苏醒，连续稳定期重新累计。再次连续失宜 100 万年后回到无生命并留下记录。";
    }

    private static string EcologicalRegression()
    {
        var world = IsolatedCape();
        Submit(world, world.PreviewSeed(2, 4));
        world.Step(3 * Million - 1);
        Equal(LifeStage.Microbes, world.Life(2).Stage, "生态升级不能提前");
        world.Step(1);
        Equal(LifeStage.Complex, world.Life(2).Stage, "连续宜居三百万年成为复杂生态");
        var rng = world.Life(2).RandomState;
        Submit(world, world.PreviewOrbit(2, .70));
        world.Step(Million - 1);
        Equal(LifeStage.Complex, world.Life(2).Stage, "退化门槛前一秒");
        world.Step(1);
        Equal(LifeStage.Microbes, world.Life(2).Stage, "复杂生态退化");
        world.Step(Million);
        Equal(LifeStage.Barren, world.Life(2).Stage, "二次退化");
        Equal(rng, world.Life(2).RandomState, "失宜时不能抽取智慧起源");
        var single = IsolatedCape();
        Submit(single, single.PreviewSeed(2, 4));
        single.Step(3 * Million);
        Submit(single, single.PreviewOrbit(2, .70));
        single.Step(2 * Million);
        SameState(world, single, "跨越两个退化窗口");
        return "第 300 万年形成复杂生态。持续失宜 100 万年退化为微生物，再过 100 万年灭绝。一次跨越两个退化窗口与逐个到达窗口的摘要一致。";
    }

    private static string FirstCity()
    {
        var world = NewCity();
        var start = world.SocietyStart;
        Check(world.Paused && start == world.Seconds && start is >= 5 * Million and <= Limit, "首次定居必须截停长快进");
        Equal(0, world.Reports.Count, "首城建立的同一秒不能提前结算社会年");
        var city = world.Settlements.Single();
        Equal(2, city.PlanetId, "岬海首城归属");
        Equal(2, world.HomePlanet(city.CivId), "文明母星");
        Check(world.Climate(2, city.RegionId).Habitable, "定居地点须宜居");
        Check(city.Population > 0 && world.Civilizations.Single(c => c.Id == city.CivId).Alive, "首城人口与存续");
        var life = world.Life(2);
        Equal(LifeStage.Settled, life.Stage, "智慧种群已定居");
        var intelligent = life with { Stage = LifeStage.Intelligent, CivId = -1, Waiting = false };
        var full = EvolutionClock.TrySettle(intelligent, city.RegionId, -1);
        Check(full.State.Waiting && full.State.Stage == LifeStage.Intelligent && full.Message.Contains("名额"),
            "席位已满须保留智慧种群并提示");
        var allowed = EvolutionClock.TrySettle(full.State, city.RegionId, 1);
        Check(!allowed.State.Waiting && allowed.State.Stage == LifeStage.Settled && allowed.State.CivId == 1,
            "空出名额后允许定居");
        world.Step(Year - 1);
        Equal(0, world.Reports.Count, "首个社会年不能提前入账");
        world.Step(1);
        Equal(1, world.Reports.Count, "首次社会年结");
        Equal(start + Year, world.Seconds, "地质与社会时间连续");
        ParallelCivilizations();
        return $"自然定居时刻为开局后 {start/Year:N0} 年。快进在首城出现时自动暂停，一年后首次结算。另用种子 20261302 令三颗行星同秒产生智慧。两处定居，远汐等待并说明名额已满。烬砂消亡后，远汐接替空缺，未继承旧文明的库存、科研和异常记录。重载保留烬砂原名与遗址。远汐调轨触发寒潮且同秒解除，事件快进可定位星河口。";
    }

    private static void ParallelCivilizations()
    {
        // 三行星的第一次抽取分别为 8、1、5。三处区域均为 4，特意检验按行星区分本地编号。
        var world = Primordial(20261302);
        Submit(world, world.PreviewOrbit(1, .92));
        Submit(world, world.PreviewOrbit(3, 1.08));
        Submit(world, world.PreviewLight(.85));
        var streams = world.Biospheres.ToArray();
        Check(streams.Select(l => l.RandomState).Distinct().Count() == 3, "行星随机流应独立");
        foreach (var life in streams)
        {
            Check(world.Climate(life.PlanetId, 4).Habitable, "同刻定居样本需三处宜居");
            Submit(world, world.PreviewSeed(life.PlanetId, 4));
        }
        world.Step(4 * Million - 1);
        Check(world.Geological && world.Biospheres.All(l => l.Stage == LifeStage.Complex), "三星尚未通过智慧窗口");
        world.Step(Year);
        Equal(4 * Million, world.SocietyStart, "同秒三处智慧判定");
        Equal(2, world.Settlements.Count, "世界最多两席");
        Check(!world.Relations.Contacted && !world.Relations.Cooperative,
            "不同星球即使使用相同地区编号也无法建立地面互助");
        Equal(1, world.HomePlanet(0), "烬砂按行星编号优先");
        Equal(2, world.HomePlanet(1), "岬海第二个定居");
        Check(world.Life(3).Stage == LifeStage.Intelligent && world.Life(3).Waiting, "远汐不能无名额定居");
        var waiting = world.EvolutionLog.Single(e => e.Kind == "Wait");
        Check(waiting.PlanetId == 3 && waiting.Text.Contains("名额"), "实际年表需标明等待原因");
        foreach (int planet in new[] { 1, 2, 3 })
        {
            var signal = Submit(world, world.PreviewSignal(planet, 4, 0));
            Equal(planet == 3 ? 0 : 1, signal.WitnessCount, "同号异星目击独立");
            if (planet == 3) continue;
            Equal(planet - 1, signal.Observations.Single().CivId, "目击文明应在本星");
            var aid = Submit(world, world.PreviewAid(planet - 1, 4, 17 * planet));
            Equal(planet, aid.TargetId, "赠粮按文明母星入账");
        }
        var report = world.FinishYear();
        Equal(0, report.Diplomacy.Count, "不同星球没有地面互助或知识交换");
        foreach (int planet in new[] { 1, 2 })
        {
            var row = Row(report, planet - 1, 4);
            Equal(planet, row.PlanetId, "年报聚落行星");
            Equal(17 * planet, row.Aid, "年末援粮各入一次");
            Check(report.Events.Where(e => e.CivId == planet - 1).All(e => e.PlanetId == planet),
                "不得串入其他行星社会事件");
        }
        using var disk = new DiskCase();
        var slot = disk.Store.Save(world, "三颗行星同秒出现智慧");
        SameState(world, disk.Store.Load(slot), "无名额的第三颗行星读回");
        CheckSuccession(world, disk.Store);
        var remote = Primordial(20261302);
        Submit(remote, remote.PreviewOrbit(2, .70));
        Submit(remote, remote.PreviewOrbit(3, 1.08));
        Submit(remote, remote.PreviewSeed(3, 4));
        remote.Step(4 * Million);
        Equal(world.Life(3).RandomState, remote.Life(3).RandomState, "其他行星演化不能消耗远汐的随机流");
        Equal(3, remote.HomePlanet(0), "若有名额，远汐可独立建立第一座城");
        Equal(1, Submit(remote, remote.PreviewSignal(3, 4, 2)).WitnessCount, "远汐有居民后可形成目击");
        Submit(remote, remote.PreviewAid(0, 4, 27));
        Equal(27, Row(remote.FinishYear(), 0, 4).Aid, "远汐账本");
        SameState(remote, disk.Store.Load(disk.Store.Save(remote, "远汐首城")), "远汐世界读回");
        CheckRemoteWeather(remote);
    }

    private static void CheckRemoteWeather(World remote)
    {
        var place = remote.Regions(3)[4].Name;
        Submit(remote, remote.PreviewOrbit(3, 1.55));
        Check(remote.Climate(3, 4).Cold && !remote.Climate(2, 4).Cold, "仅远汐星河口受寒");
        var freeze = Timeline.Jump(remote, "Cold", 1, 0, 4);
        Check(freeze.Found && freeze.Point is { PlanetId: 3, RegionId: 4, CivId: 0 }
            && freeze.Point.Text.Contains(place), "快进应命中远汐当秒寒潮并显示本地名称");
        SameState(remote, freeze.State, "远汐寒潮命中时刻");
        Submit(remote, remote.PreviewOrbit(3, 1.08));
        var thaw = Timeline.Jump(remote, "Thaw", 1, 0, 4);
        Check(thaw.Found && thaw.Point is { PlanetId: 3, RegionId: 4, CivId: 0 }
            && thaw.Point.Text.Contains(place), "快进应命中远汐同秒回暖");
        SameState(remote, thaw.State, "远汐回暖命中时刻");
        Check(!Timeline.Jump(remote, "Cold", 1, 0, 4).Found, "不能将同秒已解除的远汐寒潮误报为有效");
    }

    private static void CheckSuccession(World world, SaveStore store)
    {
        var oldName = world.Civilizations[0].Name;
        var observed = Submit(world, world.PreviewSignal(1, 4, 0)).Observations.Single();
        Check(observed.Anomaly && observed.PlanetId == 1, "烬砂跨年异常需在消亡前建立");
        Equal(1, Comparison.Compare(world, world).LeftMetrics.Single(c => c.CivId == 0).Anomalies, "原星球异常数");
        Submit(world, world.PreviewOrbit(1, .45));
        for (int i = 0; i < 100 && world.Life(3).Waiting; i++) world.FinishYear();
        var abandoned = world.Ruins.Single(r => r.PlanetId == 1 && r.RegionId == 4);
        Equal(LifeStage.Settled, world.Life(3).Stage, "烬砂消亡后远汐可使用空缺名额");
        Equal(3, world.HomePlanet(0), "名额重新分配给远汐");
        Equal(-1, world.Life(1).CivId, "消亡后旧星球不再持有活动名额");
        Equal(2, world.HomePlanet(1), "岬海不受名额变化影响");
        Equal(2, world.Settlements.Count, "空缺被接替后文明数量仍为二");
        Equal(300, world.Civilizations[0].Population, "新文明独立初始人口");
        Equal(24, world.Civilizations[0].Stock, "新文明不继承旧库存");
        Equal(0, world.Development(0).Progress + world.Development(0).Materials, "新文明不继承旧研究与材料");
        Equal(abandoned.Seconds, world.EvolutionLog.Single(e => e.Kind == "Settle" && e.PlanetId == 3).Seconds,
            "名额在末户消亡当秒释放");
        Check(world.Memories.Contains(observed) && world.Reports[abandoned.Year - 1].Civilizations[0].Name == abandoned.Name,
            "保留上一文明在烬砂的年报与旧口述");
        Check(world.Civilizations[0].Name != oldName && observed.CivName == oldName && abandoned.CivName == oldName,
            "遗址和目击记忆使用当时的文明名称");
        Equal(oldName, world.EvolutionLog.Single(e => e.PlanetId == 1 && e.Kind == "Settle").CivName, "首城原名");
        Equal(oldName, world.DevelopmentHistory.Single(d => d.Id == abandoned.EventId).CivName, "遗址发展记录原名");
        Equal(oldName, world.Events.Single(e => e.TargetId == 1 && e.Kind == "Aid").CivName, "授粮指令原名");
        Equal(oldName, world.Reports[0].Events.Single(e => e.PlanetId == 1 && e.Kind == "Aid").CivName, "授粮年报原名");
        Equal(0, Comparison.Compare(world, world).LeftMetrics.Single(c => c.CivId == 0).Anomalies, "新文明不继承烬砂异常数");
        var first = Submit(world, world.PreviewSignal(3, 4, 0)).Observations.Single();
        Check(!first.Anomaly && first.PlanetId == 3 && first.PreviousYear == 0 &&
            first.CivName == world.Civilizations[0].Name, "远汐同号区域首次目击独立");
        world.FinishYear();
        Equal(3, Row(world.Reports[^1], 0, 4).PlanetId, "新年账本属于远汐");
        Check(Submit(world, world.PreviewSignal(3, 4, 0)).Observations.Single().Anomaly, "远汐自己的跨年证据");
        Equal(1, Comparison.Compare(world, world).LeftMetrics.Single(c => c.CivId == 0).Anomalies, "仅统计在住远汐文明异常");
        SameState(world, store.Load(store.Save(world, "烬砂灭亡，远汐定居")), "名额复用后历史读回");
    }

    private static string Seeding()
    {
        using var disk = new DiskCase();
        var world = IsolatedCape();
        var before = world.Digest();
        var rng = world.Life(2).RandomState;
        Rejected(() => world.PreviewSeed(1, 0), "干热烬砂不可播种");
        Rejected(() => world.PreviewSeed(0, 4), "恒星不可播种");
        Rejected(() => world.PreviewSeed(2, 12), "播种地区越界");
        for (int i = 0; i < 20; i++) _ = world.PreviewSeed(2, 4);
        var proposed = world.PreviewSeed(2, 4);
        Check(proposed.IsSeed && proposed.TargetId == 2 && proposed.RegionId == 4, "播种对象");
        Equal(before, world.Digest(), "取消不改变世界或抽取随机数");
        var slot = disk.Store.Snapshot(world, "播种前");
        var entry = Submit(world, proposed);
        Equal("Seed", entry.Kind, "播种记录");
        var life = world.Life(2);
        Equal(LifeStage.Microbes, life.Stage, "播种跳过自然起源抽取");
        Equal(4, life.RegionId, "南谷播种位置");
        Equal(rng, life.RandomState, "播种不消费自然起源抽取");
        Check(world.EvolutionLog.Any(e => e.CommandId == entry.CommandId && e.After == LifeStage.Microbes),
            "演化记录应能回查播种指令");
        Rejected(() => world.PreviewSeed(2, 4), "已有生命不可重复播种");
        var branch = disk.Store.Fork(slot, "撤回播种");
        Equal(before, disk.Store.Load(branch).Digest(), "干涉前另存分支");
        Equal(LifeStage.Microbes, world.Life(2).Stage, "另存分支不抹除原局微生物");
        return "拒绝失宜、越界和重复播种。南谷播种直接出现微生物，保留原有演化随机流。播种前快照可单独回退，原局保持已播种。";
    }
}
