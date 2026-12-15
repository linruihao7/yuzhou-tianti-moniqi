namespace Cosmos.Core;

public enum LifeStage { Barren, Microbes, Complex, Intelligent, Settled }

/// <summary>有活跃文明的连续区间，包含起点，不含终点。-1 表示尚未结束。</summary>
public sealed record SocialPeriod(long StartSeconds, long EndSeconds, int FirstYear);

/// <summary>稳定时间只记录尚未结算的连续窗口。RegionId 为生命所在区，无生命时为 -1。</summary>
public sealed record LifeState(int PlanetId, LifeStage Stage, int RegionId, bool Habitable,
    bool Dormant, long StableSeconds, long HostileSeconds, bool Waiting, int CivId, ulong RandomState);

public sealed record EvolutionEvent(long Id, long Seconds, int PlanetId, int RegionId, string Kind,
    string Text, LifeStage Before, LifeStage After, int CivId, long? CommandId)
{
    public string CivName { get; init; } = "";
}

/// <summary>同刻按行星号申请名额。失败保留智慧种群，待有名额时可再次申请。</summary>
public static class EvolutionClock
{
    public static (LifeState State, string Message) TrySettle(LifeState life, int regionId, int freeCivId)
    {
        ArgumentNullException.ThrowIfNull(life);
        if (life.Stage != LifeStage.Intelligent)
            throw new ArgumentException("只有智慧种群可以申请定居。", nameof(life));
        if (regionId is < -1 or >= 12) throw new ArgumentOutOfRangeException(nameof(regionId));
        if (freeCivId < -1) throw new ArgumentOutOfRangeException(nameof(freeCivId));
        if (!life.Habitable || regionId == -1 || freeCivId == -1)
            return (life with { Waiting = true, CivId = -1 },
                freeCivId == -1 ? "两个活跃文明名额已满，智慧种群等待空缺" : "缺少宜居地，智慧种群等待环境恢复");
        return (life with { Stage = LifeStage.Settled, RegionId = regionId, CivId = freeCivId,
            Waiting = false, Dormant = false, StableSeconds = 0, HostileSeconds = 0 }, "智慧种群建立首个聚落");
    }

    internal static long Remaining(LifeState life)
    {
        if (life.Stage is LifeStage.Settled or LifeStage.Intelligent) return long.MaxValue;
        if (!life.Habitable)
            return life.Stage == LifeStage.Barren ? long.MaxValue : World.MillionYears - life.HostileSeconds;
        return (life.Stage == LifeStage.Microbes ? 3 : 1) * World.MillionYears - life.StableSeconds;
    }
}

public sealed partial class World
{
    public const long MillionYears = 1_000_000 * YearSeconds;
    private const long EpochSeconds = 5 * MillionYears;
    private double _epochFactor = 1;
    private int[] _homePlanets = [2, 2];
    private readonly LifeState[] _biospheres = new LifeState[3];
    private readonly List<EvolutionEvent> _evolutionLog = [];
    private readonly List<SocialPeriod> _socialPeriods = [];

    public bool Primordial => Settings.Primordial;
    public bool Geological => SocialEpoch < 0;
    /// <summary>历史上首次定居的绝对秒，尚未定居为 -1。</summary>
    public long SocietyStart { get; private set; }
    /// <summary>当前社会的纪年偏移。地质期间为 -1，再定居时跳过无人年代，延续原年报编号。</summary>
    public long SocialEpoch { get; private set; }
    public IReadOnlyList<SocialPeriod> SocialPeriods { get; private set; } = [];
    public IReadOnlyList<LifeState> Biospheres { get; private set; } = [];
    public IReadOnlyList<EvolutionEvent> EvolutionLog { get; private set; } = [];

    /// <summary>查询已经历的时刻。地质时期和历史范围外返回 0，年界本身归下一年。</summary>
    public int SocietyYearAt(long seconds)
    {
        if (seconds < 0 || seconds > Seconds) return 0;
        for (int i = _socialPeriods.Count - 1; i >= 0; i--)
        {
            var period = _socialPeriods[i];
            if (seconds < period.StartSeconds) continue;
            return period.EndSeconds >= 0 && seconds >= period.EndSeconds ? 0
                : period.FirstYear + (int)((seconds - period.StartSeconds) / YearSeconds);
        }
        return 0;
    }

    private void BeginSociety()
    {
        if (SocietyStart < 0) SocietyStart = Seconds;
        SocialEpoch = Seconds - _reports.Count * YearSeconds;
        if(HasTrade)_reviewAt=Seconds+10*DaySeconds;
        if(HasHazards)BeginHazards();
        if(HasPaths)WakePort();
        _socialPeriods.Add(new(Seconds, -1, _reports.Count + 1));
    }

    private void EndSociety()
    {
        // 年结已清空援粮和本年地表输入。无人期间的发光只进输入历史，不能带到新社会。
        _socialPeriods[^1] = _socialPeriods[^1] with { EndSeconds = Seconds };
        SocialEpoch = -1;
        if(HasTrade)_reviewAt=long.MaxValue;
        if(HasPaths)SleepPaths();
        if(HasHazards){_weatherAt=long.MaxValue;_rainfall.Clear();_shields.Clear();}
    }

    public int HomePlanet(int civId) => (uint)civId < _homePlanets.Length
        ? _homePlanets[civId] : throw new ArgumentOutOfRangeException(nameof(civId));

    public LifeState Life(int planetId)
    {
        CheckPlanet(planetId);
        return _biospheres[planetId - 1];
    }

    /// <summary>下个生命窗口或地质光度改变的绝对秒。没有待处理的演化时为 long.MaxValue。</summary>
    public long NextEvolutionSeconds
    {
        get
        {
            long next = Geological ? (Seconds / EpochSeconds + 1) * EpochSeconds : long.MaxValue;
            foreach (var life in _biospheres)
            {
                long delay = EvolutionClock.Remaining(life);
                if (delay != long.MaxValue) next = Math.Min(next, Seconds + delay);
            }
            return next;
        }
    }

    /// <summary>回算专用。跨越每次首城停表点，继续处理社会年结。</summary>
    public void RunTo(long absoluteSeconds) => RunToChecked(absoluteSeconds, int.MaxValue);

    /// <summary>读档验证时将已有年报数量作为上限，阻止损坏的时钟触发上百万次年结。</summary>
    internal void RunToChecked(long absoluteSeconds, int maxReports)
    {
        RequireRootTimeline();
        if (absoluteSeconds < Seconds || absoluteSeconds >= (long)int.MaxValue * YearSeconds)
            throw new ArgumentOutOfRangeException(nameof(absoluteSeconds));
        if (_reports.Count > maxReports) throw new InvalidDataException("实际年报数量已超出档案记录。");
        AdvanceTo(absoluteSeconds, stopAtFirst: false, maxReports);
    }

    private void AdvanceTo(long target, bool stopAtFirst, int maxReports = int.MaxValue)
    {
        while (Seconds < target)
        {
            bool geological = Geological;
            long annual = geological ? long.MaxValue : SocialEpoch + Year * YearSeconds;
            long evolution = NextEvolutionSeconds;
            long end = Math.Min(Math.Min(target, NextMessageSeconds), Math.Min(annual, evolution));
            if(Frontier)end=Math.Min(end,NextTrailSeconds);
            if(HasCouncil)end=Math.Min(end,NextChapterTime);
            if (end == annual && _reports.Count >= maxReports)
                throw new InvalidDataException("社会年结次数将超出档案记录，已停止重演。");
            // Every remote system runs every intervening boundary. A letter
            // changes its recipient only after that system reaches the same second.
            foreach(var sector in _distant)sector.AdvanceTo(end,false,maxReports);
            long elapsed = end - Seconds;
            for (int i = 0; i < _biospheres.Length; i++)
            {
                var life = _biospheres[i];
                if (EvolutionClock.Remaining(life) == long.MaxValue) continue;
                _biospheres[i] = life.Habitable
                    ? life with { StableSeconds = life.StableSeconds + elapsed }
                    : life with { HostileSeconds = life.HostileSeconds + elapsed };
            }

            // 先用刚结束的连续环境结账。固定结算时刻使单步、快进及读档重演完全相同。
            if (end == annual)
            {
                Seconds = end - 1;
                SettleYear();
            }
            else if(HasCorrections && HasPaths && !Geological && _landEdits.Count>0 && ExpiresAt(end))
            {
                // Seal shipments through the boundary with the outgoing weather.
                // An earlier UI forecast is never the source of the settlement.
                Seconds=end-1;
                InvalidateIndustry();
                FreezeWork(end);
            }
            Seconds = end;
            if(Frontier && NextTrailSeconds==end)StepTrailClock();
            if(HasCouncil && end==NextChapterTime)AdvanceChapterClock();
            if (end == annual && Settlements.Count == 0) EndSociety();
            // 上一社会年度先收尾，再投递年界同秒的信。回信按发射当秒的天体位置重新估距。
            if (end == annual) CommitRadioYear(_reports[^1]);
            if (end == NextMessageSeconds) ProcessRadioClock();
            bool empty = Geological;
            // 年末先释放已消亡文明的名额，再按行星号优先安置已经等待的智慧种群。
            if (end == annual) AdmitWaiting();
            if (end == evolution) ResolveWindows();
            // 与窗口同秒时，旧周期先收尾，随后新光度生效。定居后冻结当时的地质光度。
            if (Geological && end % EpochSeconds == 0) ChangeEpoch();
            if (end == annual)
            {
                if (!Primordial && !Settings.Interstellar && Year == 3)
                {
                    Record(0, "Natural", "岁灯恢复，光度回到基础值", .94, 1);
                    RefreshCold();
                    RefreshHabitats();
                }
                int prior=Phase;
                _annualDigests.Add(Digest());
                StartChapter(prior);
            }
            if (empty && !Geological && stopAtFirst)
            {
                Paused = true;
                return;
            }
        }
    }

    private void ChangeEpoch()
    {
        // 周期号直接寻址，不消耗任一行星的生命随机流。相同光度也保留该周期的天象记录。
        var random = new SeedStream(unchecked((ulong)Seed ^ 0xD1B54A32D192ED03UL ^ (ulong)(Seconds / EpochSeconds)));
        double old = _epochFactor;
        _epochFactor = random.Next(98, 102) / 100d;
        Record(0, "Natural", FormattableString.Invariant(
            $"地质时期更替，岁灯自然系数 {old:0.00} → {_epochFactor:0.00}"), old, _epochFactor);
        RefreshCold();
        RefreshHabitats();
        AdmitWaiting();
    }
}
