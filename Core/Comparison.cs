namespace Cosmos.Core;

public sealed record CivMetrics(int CivId, string Name, int Population, int Stock,
    int Migrated, int ShortageYears, string Locations, int Anomalies);

public sealed record ComparisonResult(bool Aligned, World Left, World Right,
    IReadOnlyList<CivMetrics> LeftMetrics, IReadOnlyList<CivMetrics> RightMetrics,
    IReadOnlyList<string> Differences, string FirstDifference, string LastDifference, string Message);

/// <summary>两侧均为脱离原档的副本。只有明确要求对齐时才向前推算较早的副本。</summary>
public static class Comparison
{
    public static ComparisonResult Compare(World left, World right, bool align = false) =>
        CompareOwned(Timeline.Copy(left), Timeline.Copy(right), align);

    // Each read creates a detached, verified instance. Replaying both again
    // just to get two more detached instances doubles work on long histories.
    public static ComparisonResult CompareSlots(SaveStore store, SaveSlot left, SaveSlot right, bool align = false) =>
        CompareOwned(store.Load(left), store.Load(right), align);

    private static ComparisonResult CompareOwned(World a, World b, bool align)
    {
        bool differentTime = a.Seconds != b.Seconds;
        if (differentTime && !align)
            return new(false, a, b, [], [], [], "", "",
                "两边时刻不同，可将较早一侧的副本推进至相同模拟秒。");
        if (differentTime)
        {
            long target = Math.Max(a.Seconds, b.Seconds);
            // 按实际年结次数限制推算，不计入地质空窗。
            var earlier = a.Seconds < b.Seconds ? a : b;
            var copy = Timeline.Copy(earlier);
            try { copy.RunToChecked(target, copy.Reports.Count + 1000); }
            catch (InvalidDataException)
            {
                return new(false, a, b, [], [], [], "", "",
                    "对齐将跨越超过 1,000 个社会年。请换用定居时刻更接近的两份存档。");
            }
            if (a.Seconds < b.Seconds) a = copy;
            else b = copy;
        }
        var am = Measure(a);
        var bm = Measure(b);
        var changes = new List<string>();
        CompareSetup(a, b, changes);
        CompareCommands(a, b, changes);
        string message = differentTime ? "已对齐副本，原档保留原时刻。" : "两边处于同一模拟秒。";
        if (changes.Count > 1) message += "有多项差异，需分别核对影响。";
        return new(true, a, b, am, bm, changes.AsReadOnly(),
            changes.FirstOrDefault() ?? "开局与操作一致", VisibleDifference(a, b, am, bm, changes), message);
    }

    private static IReadOnlyList<CivMetrics> Measure(World world)
    {
        var rows = new List<CivMetrics>();
        foreach (var civ in world.Civilizations)
        {
            var locations = world.Settlements.Where(s => s.CivId == civ.Id && s.Population > 0)
                .OrderBy(s => s.RegionId).Select(s => world.Regions(s.PlanetId)[s.RegionId].Name);
            int anomalies = world.Memories.Count(m => m.CivId == civ.Id && m.PlanetId == world.HomePlanet(civ.Id) && m.Anomaly);
            rows.Add(new(civ.Id, civ.Name, civ.Population, civ.Stock, civ.Migrated, civ.ShortageYears,
                string.Join("、", locations.DefaultIfEmpty("无聚落")), anomalies));
        }
        return rows.AsReadOnly();
    }

    private static void CompareSetup(World left, World right, List<string> result)
    {
        var a = left.Settings;
        var b = right.Settings;
        void Parameter<T>(string name, T x, T y)
        {
            if (!EqualityComparer<T>.Default.Equals(x, y))
                result.Add($"开局 · {name}　左 {x} / 右 {y}");
        }
        Parameter("世界种子", left.Seed, right.Seed);
        static string Opening(CivSettings s) => s.Interstellar ? "远汐来信" :
            s.Primordial ? "原初星海" : s.Cooperation ? "双城合作" : "白湾寒潮";
        Parameter("预设", Opening(a), Opening(b));
        Parameter("资源规则", left.Rules, right.Rules);
        Parameter("沿用旧规则的年数", a.LegacyYears, b.LegacyYears);
        Parameter("拓荒前的年数", a.FrontierYears, b.FrontierYears);
        Parameter("扩展期数",a.History?.Number??0,b.History?.Number??0);
        Parameter("扩展起算年",a.History?.AfterYears??0,b.History?.AfterYears??0);
        Parameter("地表开局",(int)a.Scene,(int)b.Scene);
        Parameter("远汐议会", a.Cautious ? "谨慎" : "求知", b.Cautious ? "谨慎" : "求知");
        Parameter("对侧开局", a.Opposite, b.Opposite);
        Parameter("首次发射秒", a.FirstTransmissionSeconds, b.FirstTransmissionSeconds);
        Parameter("自然人口变化", a.NaturalPopulation ? "开" : "关", b.NaturalPopulation ? "开" : "关");
        Parameter("白湾期初库存", a.BayStock, b.BayStock);
        Parameter("石脊期初库存", a.RidgeStock, b.RidgeStock);
        Parameter("白湾迁徙倾向", a.BayPreference, b.BayPreference);
        Parameter("石脊迁徙倾向", a.RidgePreference, b.RidgePreference);
        Parameter("南谷容量", a.ValleyCapacity, b.ValleyCapacity);
        Parameter("白湾预设援粮", a.BayAid, b.BayAid);
        Parameter("石脊预设援粮", a.RidgeAid, b.RidgeAid);
    }

    // 只对照指令的目标和实参。若之前的操作改变了库存或目击者，同一条后续操作仍应匹配。
    private static bool SameAction(WorldEvent a, WorldEvent b) =>
        a.Kind == b.Kind && a.TargetId == b.TargetId && a.RegionId == b.RegionId &&
        a.CivId == b.CivId && a.Facility == b.Facility && a.ProjectId == b.ProjectId && a.Pattern == b.Pattern && a.Amount == b.Amount &&
        (a.Kind is "Signal" or "Aid" or "Inspire" || a.Value == b.Value);

    private static string Describe(World world, WorldEvent entry, string side)
    {
        int year = world.SocietyYearAt(entry.Seconds);
        long since = year == 0 ? entry.Seconds : entry.Seconds - world.SocialPeriods.Last(p => p.StartSeconds <= entry.Seconds).StartSeconds;
        long day = since % World.YearSeconds / World.DaySeconds + 1;
        long offset = since % World.DaySeconds;
        string when = year == 0 ? $"地质{since / World.YearSeconds}年{day}日" : $"第{year}年{day}日";
        if (offset != 0) when += $" {offset}秒";
        string body = world.Bodies[entry.TargetId].Name;
        string place = entry.RegionId < 0 ? "" : world.Regions(entry.TargetId)[entry.RegionId].Name;
        string action = entry.Kind switch
        {
            "Orbit" => $"{body}调轨至 {entry.Value:R}",
            "Light" => $"{body}调光至 {entry.Value:R}",
            "Aid" => $"{place} · {entry.CivName}文明获赐 {entry.Amount} 粮",
            "Signal" => $"{body} · {place}发光 {World.SignalPatterns[entry.Pattern]}",
            _ => entry.Text
        };
        return $"{side} W{entry.Id:00}　{when}　{action}";
    }

    private static void CompareCommands(World a, World b, List<string> changes)
    {
        var left = a.Events.Where(e => e.CommandId.HasValue).ToLookup(e => e.Seconds);
        var right = b.Events.Where(e => e.CommandId.HasValue).ToLookup(e => e.Seconds);
        foreach (long tick in left.Select(g => g.Key).Union(right.Select(g => g.Key)).Order())
        {
            var x = left[tick].ToArray();
            var y = right[tick].ToArray();
            CompareTick(x, y, e => changes.Add(Describe(a, e, "左")), e => changes.Add(Describe(b, e, "右")));
        }
    }

    // 同秒内按顺序求最长公共子序列。插入一笔赐粮不应使其后的每条信号都被误报为差异。
    // 分治仅保留两行长度表，避免申请指令数平方大小的数组。
    private static void CompareTick(ReadOnlySpan<WorldEvent> x, ReadOnlySpan<WorldEvent> y,
        Action<WorldEvent> onlyLeft, Action<WorldEvent> onlyRight)
    {
        while (!x.IsEmpty && !y.IsEmpty && SameAction(x[0], y[0])) { x = x[1..]; y = y[1..]; }
        while (!x.IsEmpty && !y.IsEmpty && SameAction(x[^1], y[^1])) { x = x[..^1]; y = y[..^1]; }
        if (x.IsEmpty || y.IsEmpty)
        {
            foreach (var command in x) onlyLeft(command);
            foreach (var command in y) onlyRight(command);
            return;
        }
        if (x.Length == 1)
        {
            bool matched = false;
            foreach (var item in y)
            {
                if (!matched && SameAction(x[0], item)) matched = true;
                else onlyRight(item);
            }
            if (!matched) onlyLeft(x[0]);
            return;
        }
        int middle = x.Length / 2;
        var start = Lengths(x[..middle], y, false);
        var end = Lengths(x[middle..], y, true);
        int split = 0;
        for (int j = 1; j <= y.Length; j++)
            if (start[j] + end[y.Length - j] > start[split] + end[y.Length - split]) split = j;
        CompareTick(x[..middle], y[..split], onlyLeft, onlyRight);
        CompareTick(x[middle..], y[split..], onlyLeft, onlyRight);
    }

    private static int[] Lengths(ReadOnlySpan<WorldEvent> x, ReadOnlySpan<WorldEvent> y, bool reverse)
    {
        var row = new int[y.Length + 1];
        for (int i = 0; i < x.Length; i++)
        {
            int prior = 0;
            var item = x[reverse ? x.Length - i - 1 : i];
            for (int j = 1; j <= y.Length; j++)
            {
                int old = row[j];
                row[j] = SameAction(item, y[reverse ? y.Length - j : j - 1])
                    ? prior + 1 : Math.Max(old, row[j - 1]);
                prior = old;
            }
        }
        return row;
    }

    private static string VisibleDifference(World left, World right, IReadOnlyList<CivMetrics> a,
        IReadOnlyList<CivMetrics> b, IReadOnlyList<string> changes)
    {
        static string Result(string? kind) => kind switch
        {
            "Receive" => "回信已送达", "Return" or "Reply" => "已回传", "Silence" => "保持沉默",
            "Deliver" => "已收信", "Send" => "在途", "Unreceived" => "无人接收",
            "Request" => "等待应约", "Matched" => "按约回应", "Different" => "不同光序",
            "Silent" => "未回应", "Retest" => "复测", _ => "无记录"
        };
        if (!left.SkyHistory.SequenceEqual(right.SkyHistory))
            return $"地表约定　左 {Result(left.SkyHistory.LastOrDefault()?.Kind)} / 右 {Result(right.SkyHistory.LastOrDefault()?.Kind)}";
        if (left.RadioHistory.LastOrDefault()?.Kind != right.RadioHistory.LastOrDefault()?.Kind)
            return $"跨星通信　左 {Result(left.RadioHistory.LastOrDefault()?.Kind)} / 右 {Result(right.RadioHistory.LastOrDefault()?.Kind)}";
        if (left.RadioRelations != right.RadioRelations)
        {
            static string Contact(RadioRelation r) => r.Contacted ? $"信任 {r.Trust}、警戒 {r.Alert}" : "尚未接触";
            return $"跨星关系　左 {Contact(left.RadioRelations)} / 右 {Contact(right.RadioRelations)}";
        }
        if (left.Messages.LastOrDefault()?.ArrivalSeconds != right.Messages.LastOrDefault()?.ArrivalSeconds)
            return $"信号抵达秒　左 {left.Messages.LastOrDefault()?.ArrivalSeconds} / 右 {right.Messages.LastOrDefault()?.ArrivalSeconds}";
        // 展示当前对齐时刻可观察的结果。人口和粮食相同也可能仍有聚落与记忆差异。
        for (int i = 0; i < a.Count; i++)
        {
            var x = a[i];
            var y = b[i];
            string Pair(string label, int l, int r) => $"{x.Name}{label}　左 {l:N0} / 右 {r:N0}";
            if (x.Population != y.Population) return Pair("人口", x.Population, y.Population);
            if (x.Stock != y.Stock) return Pair("库存", x.Stock, y.Stock);
            if (x.Locations != y.Locations) return $"{x.Name}聚落　左 {x.Locations} / 右 {y.Locations}";
            if (x.Migrated != y.Migrated) return Pair("累计迁出", x.Migrated, y.Migrated);
            if (x.ShortageYears != y.ShortageYears) return Pair("缺粮年数", x.ShortageYears, y.ShortageYears);
            var l = left.Development(i);
            var r = right.Development(i);
            if (l.Stage != r.Stage) return $"{x.Name}阶段　左 {l.Stage} / 右 {r.Stage}";
            if (l.Materials != r.Materials) return Pair("材料", l.Materials, r.Materials);
            if (l.Project != r.Project || l.Progress != r.Progress)
                return $"{x.Name}研究　左 {l.Project} {l.Progress} / 右 {r.Project} {r.Progress}";
            if (x.Anomalies != y.Anomalies) return Pair("异常记录", x.Anomalies, y.Anomalies);
        }
        if (left.Relations.Trust != right.Relations.Trust)
            return $"互助信任　左 {left.Relations.Trust} / 右 {right.Relations.Trust}";
        for (int p = 1; p <= 3; p++)
        {
            var aStation = left.Station(p);
            var bStation = right.Station(p);
            if (aStation.Invested != bStation.Invested || aStation.Status != bStation.Status)
                return $"{left.Bodies[p].Name}中继站　左 {aStation.Invested} 材料 / 右 {bStation.Invested} 材料，" +
                    $"通信{(aStation.Active ? "可用" : "停用")} / {(bStation.Active ? "可用" : "停用")}";
            var l = left.Life(p);
            var r = right.Life(p);
            if (l.Stage != r.Stage || l.Dormant != r.Dormant || l.StableSeconds != r.StableSeconds)
                return $"{left.Bodies[p].Name}的生命阶段、休眠状态或连续宜居时间不同。";
        }
        if (left.Memories.Count != right.Memories.Count)
            return $"目击记录　左 {left.Memories.Count} / 右 {right.Memories.Count}";
        if (left.Luminosity != right.Luminosity)
            return $"岁灯光度　左 {left.Luminosity:R} / 右 {right.Luminosity:R}";
        for (int i = 1; i <= 3; i++)
            if (left.Bodies[i].Radius != right.Bodies[i].Radius)
                return $"{left.Bodies[i].Name}轨道　左 {left.Bodies[i].Radius:R} / 右 {right.Bodies[i].Radius:R}";
        return changes.Count == 0 ? "对照指标一致" : "当前指标一致，最近差异为" + changes[^1];
    }
}
