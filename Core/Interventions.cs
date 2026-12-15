namespace Cosmos.Core;

public sealed partial class World
{
    public static IReadOnlyList<string> SignalPatterns { get; } =
        Array.AsReadOnly<string>(["三短", "短短长", "长短长"]);
    public IReadOnlyList<SignalMemory> Memories { get; }

    // 年内指令的引用仅用于结账时按原顺序回指。读者拿到的历史对象保持不变。
    private readonly List<WorldEvent> _surfaceActions = [];
    private int[,] _received = new int[2, 12];
    private readonly List<SignalMemory> _memories = [];
    private readonly Dictionary<(int Planet, int Region), int> _lastPattern = [];
    // 每个星球最多建立一次本土文明。复用活跃名额时母星一定不同，旧口述不能成为新文明的证据。
    private readonly Dictionary<(int Civ, int Planet, int Region, int Pattern),
        (SignalMemory Last, int FirstYear, long LastSeen)> _rumors = [];
    private const long OralWindow = 30 * YearSeconds;

    public Preview PreviewAid(int civId, int regionId, int amount)
    {
        if (amount is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(amount));
        if (civId < 0 || civId >= Civilizations.Count) throw new ArgumentOutOfRangeException(nameof(civId));
        var settlement = Settlements.FirstOrDefault(s =>
            s.CivId == civId && s.RegionId == regionId && s.Population > 0);
        if (settlement is null) throw new ArgumentOutOfRangeException(nameof(regionId), "请选中有居民的聚落。");
        int stock = settlement.Stock;
        return new Preview(_nextCommand, Seconds, settlement.PlanetId, stock, checked(stock + amount), amount)
            { Kind = "Aid", Owner = _identity, CivId = civId, RegionId = regionId, Amount = amount };
    }

    public Preview PreviewSignal(int planetId, int regionId, int pattern)
    {
        CheckPlanet(planetId);
        if (regionId is < 0 or >= 12) throw new ArgumentOutOfRangeException(nameof(regionId));
        if (pattern < 0 || pattern >= SignalPatterns.Count) throw new ArgumentOutOfRangeException(nameof(pattern));
        // M3 光只覆盖一个区域。两支不同文明即使同居一个区域，也分别形成口述记录。
        int witnesses = Settlements.Count(s => s.PlanetId == planetId && s.RegionId == regionId && s.Population > 0);
        int last = _lastPattern.GetValueOrDefault((planetId, regionId), -1);
        return new Preview(_nextCommand, Seconds, planetId, last, pattern, pattern)
        {
            Kind = "Signal", Owner = _identity, RegionId = regionId,
            Pattern = pattern, WitnessCount = witnesses
        };
    }

    /// <summary>三十整年未复现的旧口述保留，但不再单独支持下一次异常判断。</summary>
    public bool IsFaded(SignalMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        return !_rumors.TryGetValue((memory.CivId, memory.PlanetId, memory.RegionId, memory.Pattern),
                   out var series)
            || memory.Year < series.FirstYear || Seconds - series.LastSeen >= OralWindow;
    }

    private bool IsCurrent(Preview preview)
    {
        if (preview.Owner != _identity || preview.Id != _nextCommand || preview.Seconds != Seconds
            || !double.IsFinite(preview.Requested)) return false;
        try
        {
            var expected = preview.Kind switch
            {
                "Port" when preview.Facility is int line && preview.Amount is 0 or 1=>PreviewPort((PortControl)line,preview.Amount==1),
                "Influence" when preview.Facility is int act=>PreviewInfluence(preview.TargetId,preview.RegionId,(Influence)act,preview.Amount,preview.Pattern,preview.CivId),
                "Rain"=>PreviewRain(preview.TargetId,preview.RegionId,preview.Amount),
                "Guard" when preview.Facility is int hazard && Place(preview.CivId,preview.RegionId) is {} home=>
                    PreviewGuard(home.Id,(Danger)hazard),
                "Light" => PreviewLight(preview.Requested),
                "Orbit" => PreviewOrbit(preview.TargetId, preview.Requested),
                "Aid" => PreviewAid(preview.CivId, preview.RegionId, preview.Amount),
                "Road" when preview.Facility is int kind =>
                    PreviewRoad(preview.CivId, preview.RegionId, kind, preview.Value == 1),
                "Signal" => PreviewSignal(preview.TargetId, preview.RegionId, preview.Pattern),
                "Seed" => PreviewSeed(preview.TargetId, preview.RegionId),
                "Inspire" => PreviewInspire(preview.CivId),
                _ => null
            };
            return preview == expected;
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or InvalidOperationException)
        {
            // 无效目标、越界值或被改写的预览均不可入账。
            return false;
        }
    }

    private IReadOnlyList<SignalMemory> Observe(Preview p)
    {
        if (p.WitnessCount == 0) return Array.Empty<SignalMemory>();
        var result = new List<SignalMemory>(p.WitnessCount);
        foreach (var settlement in Settlements)
        {
            if (settlement.PlanetId != p.TargetId || settlement.RegionId != p.RegionId || settlement.Population <= 0) continue;
            int civ = settlement.CivId;
            var key = (civ, p.TargetId, p.RegionId, p.Pattern);
            int previousYear = 0;
            if (_rumors.TryGetValue(key, out var series))
            {
                if (series.Last.Year == Year) continue;
                if (Seconds - series.LastSeen < OralWindow) previousYear = series.Last.Year;
            }
            string place = Regions(p.TargetId)[p.RegionId].Name;
            string pattern = SignalPatterns[p.Pattern];
            string account = previousYear == 0 ? $"{place}的夜空闪过一串光，节奏是{pattern}。"
                : $"{place}上空又闪起{pattern}的光，和第 {previousYear} 年的记述一样。";
            result.Add(new SignalMemory(civ, p.TargetId, p.RegionId, p.Pattern, Year, Seconds,
                previousYear > 0, account) { PreviousYear = previousYear, CivName = Civilizations[civ].Name });
        }
        return result.AsReadOnly();
    }

    private WorldEvent SurfaceEvent(Preview p)
    {
        string place = Regions(p.TargetId)[p.RegionId].Name;
        var records = p.IsSignal ? Observe(p) : Array.Empty<SignalMemory>();
        string text;
        if (p.IsAid)
            text = $"{place} · 赐粮 {p.Amount}，库存 {p.OldValue} → {p.Value}";
        else if(p.Kind=="Port")text=place+" · "+(p.Facility switch {0=>"补给航线",2=>"气象下传",_=>"远程接收"})+(p.Amount==1?"恢复":"暂停");
        else if(p.Kind=="Influence")text=place+" · "+InfluenceText(p);
        else if(p.Kind=="Rain")text=place+(p.Amount==0?" · 恢复自然降水":p.Amount>0?" · 局地降雨 90 天":" · 雨量减少 90 天");
        else if(p.Kind=="Guard")text=place+(p.Facility==0?" · 开始修堤":" · 开辟防火隔离带");
        else if (p.IsRoad)
            text = $"{place} · {FieldNetwork.Names[p.Facility!.Value]}道路{(p.Value == 1 ? "封闭" : "恢复通行")}";
        else
        {
            string outcome = p.WitnessCount == 0 ? "这里已经没有目击者" :
                records.Count == 0 ? "本年已有相同记录" :
                records.Any(m => m.Anomaly) ? "跨年重现，留下异常线索" : "当地居民目击";
            text = $"{_bodies[p.TargetId].Name}·{place} · {SignalPatterns[p.Pattern]}，{outcome}";
        }
        return new WorldEvent(_events.Count + 1L, Seconds, p.TargetId, p.Kind, text)
        {
            CommandId = p.Id, CivId = p.CivId, RegionId = p.RegionId,
            CivName = p.CivId < 0 ? "" : Civilizations[p.CivId].Name,
            Amount = p.Amount, Pattern = p.Pattern, WitnessCount = p.WitnessCount, Facility = p.Facility,
            OldValue = p.OldValue, Value = p.Value, Observations = records
        };
    }

    private void CommitSurfaceAction(Preview p)
    {
        var entry = SurfaceEvent(p);
        if (p.IsAid)
        {
            // 立即可见的库存包含本年已赠粮。冻结期初账本时扣回这部分，再作为年内收入结算一次。
            var settlements = Settlements.ToArray();
            int index = Array.FindIndex(settlements, s => s.CivId == p.CivId && s.RegionId == p.RegionId);
            settlements[index] = settlements[index] with { Stock = (int)p.Value };
            var civs = Civilizations.ToArray();
            civs[p.CivId] = civs[p.CivId] with { Stock = checked(civs[p.CivId].Stock + p.Amount) };
            _received[p.CivId, p.RegionId] += p.Amount;
            Settlements = Array.AsReadOnly(settlements);
            Civilizations = Array.AsReadOnly(civs);
            if(Frontier && Place(p.CivId,p.RegionId) is {} home)
                _places[home.Id-1]=home with {Stock=settlements[index].Stock};
        }
        else if (p.IsSignal)
        {
            _lastPattern[(p.TargetId, p.RegionId)] = p.Pattern;
            // 重复闪光只延后口述衰减的起点，不增加证据或改写最早一次目击的时刻。
            if (p.WitnessCount > entry.Observations.Count)
            {
                foreach (var s in Settlements)
                {
                    if (s.PlanetId != p.TargetId || s.RegionId != p.RegionId || s.Population <= 0) continue;
                    var key = (s.CivId, p.TargetId, p.RegionId, p.Pattern);
                    if (_rumors.TryGetValue(key, out var series) && series.Last.Year == Year)
                        _rumors[key] = (series.Last, series.FirstYear, Seconds);
                }
            }
            foreach (var memory in entry.Observations)
            {
                var key = (memory.CivId, memory.PlanetId, memory.RegionId, memory.Pattern);
                int first = memory.Anomaly ? _rumors[key].FirstYear : memory.Year;
                _rumors[key] = (memory, first, Seconds);
                _memories.Add(memory);
            }
        }
        _nextCommand++;
        _events.Add(entry);
        if (!Geological) _surfaceActions.Add(entry);
        RememberInput(entry);
        if(p.Kind is "Rain" or "Guard")HazardCommand(p);
        if(HasPaths && p.Kind=="Rain")SetRainShift(p);
        if(p.Kind=="Influence")CommitInfluence(p);
        if(p.Kind=="Port")PassageCommand(p);
        if (p.IsRoad) IndexRoadOrder(entry);
        if (p.IsSignal) ArchiveSignal(entry);
    }
}
