using System.Security.Cryptography;

namespace Cosmos.Core;

/// <summary>
/// 时间和已确认指令决定状态，读取和预览不推进任何时钟。
/// </summary>
public sealed partial class World
{
    public const long DaySeconds = 86_400;
    public const long YearSeconds = 365 * DaySeconds;
    public const string RuleVersion = "M7.2";
    public const string EcologyRules = "E1.0";
    // SettleYear and its annual digest both belong to the ending year.
    // An imported history starts using the new economy only after that digest.
    public bool Ecological => Settings.Ecological && _annualDigests.Count >= Settings.LegacyYears;
    public const string FrontierRules = "F1.0";
    public bool Frontier => Settings.Frontier && _annualDigests.Count >= Settings.FrontierYears;
    public string Rules => LegacyReplay ? PreviousRules : HasCouncil ? Chapter.Rules(Phase) : Frontier ? FrontierRules : Ecological ? EcologyRules : RuleVersion;
    internal const string PreviousRules = "M7.1";
    // Only the read-only verification pass uses the old economy.
    internal bool LegacyReplay { get; init; }

    private readonly object _identity = new();
    private readonly Body[] _bodies;
    private readonly IReadOnlyList<Region>[] _regions;
    private readonly bool[,] _cold = new bool[3, 12];
    private readonly List<WorldEvent> _events = [];
    private readonly List<string> _annualDigests = [];
    private readonly ulong _geographyState;
    private long _nextCommand = 1;

    public World(int seed = 20261212, CivSettings? settings = null):this(seed,settings,0) { }
    private World(int seed,CivSettings? settings,int system)
    {
        SystemNumber=system;
        Seed = seed;
        var geography = new SeedStream(unchecked((ulong)seed));
        _bodies = WhiteBay.Bodies(ref geography);
        _regions = new IReadOnlyList<Region>[3];
        for (int planet = 1; planet <= 3; planet++)
            _regions[planet - 1] = WhiteBay.Regions(planet, ref geography);
        _geographyState = geography.State;
        Bodies = Array.AsReadOnly(_bodies);
        Events = _events.AsReadOnly();
        AnnualDigests = _annualDigests.AsReadOnly();
        Settings = settings ?? new();
        Settings.Validate();
        Reports = _reports.AsReadOnly();
        Memories = _memories.AsReadOnly();
        SocietyStart = SocialEpoch = Primordial ? -1 : 0;
        if (Primordial) PreparePrimordialBodies();
        if (Settings.Interstellar) PrepareFarTide();
        int secondSite = Settings.Interstellar ? 4 : 1;
        Settlements = Primordial ? Array.Empty<Settlement>() : Array.AsReadOnly<Settlement>([
            new(0, 0, 1000, Settings.BayStock, 0),
            new(1, secondSite, 1000, Settings.RidgeStock, 0) { PlanetId = HomePlanet(1) }
        ]);
        Civilizations = Primordial ? Array.AsReadOnly<CivStatus>([
            new(0, "待定居", 0, 0, 0, 0, 0, false), new(1, "待定居", 0, 0, 0, 0, 0, false)
        ]) : Array.AsReadOnly<CivStatus>([
            new(0, Regions(2)[0].Name, 1000, Settings.BayStock, 0, 0, 1, true),
            new(1, Regions(HomePlanet(1))[secondSite].Name, 1000, Settings.RidgeStock, 0, 0, 1, true)
        ]);
        PrepareChapterOpening();
        Record(0, "Natural", Primordial ? "原初星海，岁灯以基准光度照亮荒芜行星" :
            Settings.Interstellar ? "岁灯照亮岬海和远汐，两地的中继站均已在轨" :
            "岁灯自然变暗，前两年光度降至 94%", 1, NaturalFactor);
        RefreshCold();
        InitializeEvolution();
        InitializeDevelopment();
        InitializeDiplomacy();
        InitializeOrbit();
        InitializeSky();
        InitializeRadio();
        StartChapter(0);
    }

    public int Seed { get; }
    public long NextCommandId => _nextCommand;
    public long Seconds { get; private set; }
    private long CalendarSeconds => Seconds - Math.Max(0, SocialEpoch);
    public int Year => (int)(CalendarSeconds / YearSeconds) + 1;
    public int Day => (int)(CalendarSeconds / DaySeconds % 365) + 1;
    private bool _paused = true;
    public bool Paused
    {
        get => _paused;
        set { RequireRootTimeline(); _paused = value; }
    }
    public double Luminosity { get; private set; } = 1;
    public double NaturalFactor => Primordial || Settings.Interstellar ? _epochFactor : Year <= 2 ? .94 : 1;
    public double EffectiveLuminosity => Luminosity * NaturalFactor;
    public IReadOnlyList<Body> Bodies { get; }
    public IReadOnlyList<WorldEvent> Events { get; }
    /// <summary>按顺序记录每次跨年、处理完当刻自然事件后的摘要。</summary>
    public IReadOnlyList<string> AnnualDigests { get; }

    // Remote clocks and arrivals are driven by the root's private simulation
    // path. There is no separate command stream for a visited star.
    internal void RequireRootTimeline()
    {
        if (SystemNumber != 0)
            throw new InvalidOperationException("远端恒星系只供查看。请从母星系操作整条时间线。");
    }

    public void Advance(long seconds)
    {
        RequireRootTimeline();
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        if (!Paused) Step(seconds);
    }

    /// <summary>手动单步可在暂停时使用。加速和单步均按同样顺序处理经过的年界。</summary>
    public void Step(long seconds)
    {
        RequireRootTimeline();
        if (seconds < 0 || seconds >= (long)int.MaxValue * YearSeconds - Seconds)
            throw new ArgumentOutOfRangeException(nameof(seconds));
        AdvanceTo(Seconds + seconds, stopAtFirst: true);
    }

    public (double X, double Y) Position(int id, Preview? preview = null)
    {
        if (id < 0 || id >= _bodies.Length) throw new ArgumentOutOfRangeException(nameof(id));
        var body = _bodies[id];
        if (body.ParentId < 0) return (0, 0);
        var parent = Position(body.ParentId, preview);
        double radius = preview is { IsOrbit: true } && preview.TargetId == id ? preview.Value : body.Radius;
        double phase = body.AngleAt(Seconds);
        return (parent.X + radius * Math.Cos(phase), parent.Y + radius * Math.Sin(phase));
    }

    private static void CheckPlanet(int planetId)
    {
        if (planetId is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(planetId));
    }

    public IReadOnlyList<Region> Regions(int planetId)
    {
        CheckPlanet(planetId);
        return _regions[planetId - 1];
    }

    public Climate Climate(int planetId, int regionId, Preview? preview = null)
    {
        var region = Regions(planetId)[regionId];
        var planet = _bodies[planetId];
        double radius = preview is { IsOrbit: true } && preview.TargetId == planetId ? preview.Value : planet.Radius;
        double light = preview is { IsLight: true } ? preview.Value : Luminosity;
        double flux = light * NaturalFactor / (radius * radius);
        if(Ember is {Dock.Built:>0,Stress:false} e)
            flux*=e.Light/1000d*(planetId==e.Source.Planet?1-e.Shade/1000d:1);
        double temperature = 15 + 40 * (flux - 1) + planet.Atmosphere + region.Offset;
        if(Scene==StoryMap.Household && planetId==2 && regionId==0)
            temperature-=Math.Clamp(Year-2,0,4)*9;
        if(HasPaths && !Geological)temperature+=LocalWeather(planetId,regionId,preview);
        double penalty = Math.Abs(temperature - Math.Clamp(temperature, 9, 24));
        double comfort = Math.Max(0, 1 - penalty / 12);
        int harvest = (int)Math.Round(region.Capacity * comfort * region.Water,
            MidpointRounding.AwayFromZero);
        bool cold = temperature < (_cold[planetId - 1, regionId] ? 8 : 7);
        bool habitable = temperature is >= 5 and <= 30 && region.Water >= .4;
        return new Climate(flux, temperature, comfort, harvest, cold, habitable);
    }

    // 温标只在调轨、调光或自然系数切换时变化。预览只读滞回标记。
    private void RefreshCold()
    {
        for (int planet = 1; planet <= 3; planet++)
            foreach (var region in Regions(planet))
                _cold[planet - 1, region.Id] = Climate(planet, region.Id).Cold;
    }

    /// <summary>M1 每次使用同一组期初样本做年末估算，不跨年累计人口和库存。</summary>
    public FarmEstimate Farm(int regionId, Preview? preview = null, int aid = 0)
    {
        if (regionId is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(regionId));
        if (aid is < 0 or > 200) throw new ArgumentOutOfRangeException(nameof(aid));
        const int population = 1000;
        const int demand = (population + 9) / 10;
        int initial = regionId == 0 ? 24 : 150;
        int harvest = Climate(2, regionId, preview).Harvest;
        int balance = harvest + aid - demand;
        int used = Math.Clamp(-balance, 0, initial);
        return new FarmEstimate(population, initial, harvest, aid, demand, used,
            Math.Max(0, initial + balance), Math.Max(0, -balance - initial));
    }

    public (double Min, double Max) OrbitLimits(int planetId)
    {
        CheckPlanet(planetId);
        double min = planetId == 1 ? .45 : _bodies[planetId - 1].Radius + .08;
        double max = planetId == 3 ? 2 : _bodies[planetId + 1].Radius - .08;
        // 相邻轨道恰好贴边时，浮点加减的末位差不能让当前轨道失效。
        return (Math.Min(min, _bodies[planetId].Radius), Math.Max(max, _bodies[planetId].Radius));
    }

    public Preview PreviewOrbit(int planetId, double radius)
    {
        if (!double.IsFinite(radius)) throw new ArgumentOutOfRangeException(nameof(radius));
        var limits = OrbitLimits(planetId);
        return new Preview(_nextCommand, Seconds, planetId, _bodies[planetId].Radius,
            Math.Clamp(radius, limits.Min, limits.Max), radius) { Owner = _identity };
    }

    public Preview PreviewLight(double luminosity)
    {
        if (!double.IsFinite(luminosity)) throw new ArgumentOutOfRangeException(nameof(luminosity));
        return new Preview(_nextCommand, Seconds, 0, Luminosity,
            Math.Clamp(luminosity, .6, 1.4), luminosity) { Owner = _identity };
    }

    /// <summary>客户端拍摄干涉前快照之前先做无副作用预检，实际提交时仍重新检查。</summary>
    public bool CanConfirm(Preview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return SystemNumber == 0 && IsCurrent(preview) &&
            (preview.IsAid || preview.IsSignal || preview.Value != preview.OldValue);
    }

    /// <summary>重复、过期、来自另一世界或无变化的预览均拒绝。调用者可重新预览。</summary>
    public bool Confirm(Preview preview)
    {
        if (!CanConfirm(preview)) return false;
        if(!preview.IsSignal)FreezeWork();
        if (preview.IsSeed)
        {
            CommitSeed(preview);
            return true;
        }
        if (preview.IsInspire)
        {
            CommitInspire(preview);
            return true;
        }
        if (preview.IsAid || preview.IsSignal || preview.IsRoad || preview.Kind is "Rain" or "Guard" or "Port" or "Influence")
        {
            CommitSurfaceAction(preview);
            return true;
        }

        int id = preview.TargetId;
        var body = _bodies[id];
        if(HasLake && Lake is {} before && (preview.IsLight||id==before.Body))AccrueLake(before);
        if (preview.IsLight)
            Luminosity = preview.Value;
        else
            _bodies[id] = body with
            {
                Phase = body.AngleAt(Seconds),
                EpochSeconds = Seconds,
                Radius = preview.Value,
                PeriodDays = WhiteBay.Period(preview.Value)
            };

        if (preview.IsOrbit && HasCorrections) RecheckLaunchWindows(id);
        if(HasLake && Lake is {} after && (preview.IsLight||id==after.Body))RefreshLake(after);
        RefreshCold();
        string label = preview.IsLight ? "基础光度" : "轨道半径";
        string text = FormattableString.Invariant(
            $"{body.Name}{label}  {preview.OldValue:0.00##} → {preview.Value:0.00##}");
        Record(id, preview.IsLight ? "Light" : "Orbit", text,
            preview.OldValue, preview.Value, _nextCommand++);
        bool wasGeological = Geological;
        RefreshHabitats(preview.Id);
        AdmitWaiting(preview.Id);
        if (wasGeological && !Geological) Paused = true;
        return true;
    }

    private void Record(int target, string kind, string text, double oldValue, double value,
        long? commandId = null, int? facility = null)
    {
        var entry = new WorldEvent(_events.Count + 1L, Seconds, target, kind, text)
            { OldValue = oldValue, Value = value, CommandId = commandId, Facility = facility };
        _events.Add(entry);
        RememberInput(entry);
    }

    /// <summary>固定顺序的二进制摘要，不受区域格式、界面状态或读取次数影响。</summary>
    public string Digest()
    {
        using var buffer = new MemoryStream(4096);
        using var writer = new BinaryWriter(buffer);
        writer.Write(Rules);
        if (Ecological) writer.Write(Settings.LegacyYears);
        writer.Write(Seed);
        writer.Write(_geographyState);
        writer.Write(Seconds);
        writer.Write(_nextCommand);
        writer.Write(Luminosity);
        writer.Write(NaturalFactor);
        foreach (var body in _bodies)
        {
            writer.Write(body.Id);
            writer.Write(body.ParentId);
            writer.Write(body.Name);
            writer.Write(body.Radius);
            writer.Write(body.PeriodDays);
            writer.Write(body.Phase);
            writer.Write(body.EpochSeconds);
            writer.Write(body.Atmosphere);
            if (body.ParentId != 0) continue;
            foreach (var region in Regions(body.Id))
            {
                writer.Write(region.Id);
                writer.Write(region.Name);
                writer.Write(region.Offset);
                writer.Write(region.Water);
                writer.Write(region.Capacity);
                writer.Write(region.Neighbors.Count);
                foreach (int neighbor in region.Neighbors) writer.Write(neighbor);
                writer.Write(_cold[body.Id - 1, region.Id]);
            }
        }
        WriteCivilizationState(writer);
        WriteEvolution(writer);
        WriteDevelopment(writer);
        writer.Write(Settings.Cooperation);
        WriteDiplomacy(writer);
        WriteOrbit(writer);
        WriteSky(writer);
        WriteRadio(writer);
        if (!LegacyReplay) WriteIndustry(writer);
        if (Frontier)
        {
            writer.Write(Settings.FrontierYears);
            WriteFrontier(writer);
        }
        if(HasCouncil)WriteChapters(writer);
        return Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
    }
}
