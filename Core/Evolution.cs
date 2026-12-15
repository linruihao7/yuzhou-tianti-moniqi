using System.Security.Cryptography;

namespace Cosmos.Core;

public sealed partial class World
{
    private byte[] _evolutionHash = new byte[32];

    private void PreparePrimordialBodies()
    {
        // 原初远汐以较弱温室维持冰缘。烬砂仅回音盆地有足够水分，初始轨道仍然过热。
        _bodies[3] = _bodies[3] with { Atmosphere = _bodies[3].Atmosphere - 5 };
        var desert = Regions(1).ToArray();
        desert[4] = desert[4] with { Water = .42 };
        _regions[0] = Array.AsReadOnly(desert);
    }

    private void InitializeEvolution()
    {
        for (int planet = 1; planet <= 3; planet++)
        {
            var resident = Settlements.FirstOrDefault(s => s.PlanetId == planet);
            ulong stream = unchecked((ulong)Seed ^ (0xD1B54A32D192ED03UL * (ulong)planet));
            _biospheres[planet - 1] = new LifeState(planet, resident != null ? LifeStage.Settled : LifeStage.Barren,
                resident?.RegionId ?? -1, ViableRegion(planet) >= 0, false, 0, 0, false, resident?.CivId ?? -1, stream);
        }
        Biospheres = Array.AsReadOnly(_biospheres);
        EvolutionLog = _evolutionLog.AsReadOnly();
        SocialPeriods = _socialPeriods.AsReadOnly();
        if (!Geological) _socialPeriods.Add(new SocialPeriod(0, -1, 1));
    }

    // 演化在行星层面累计。原生境仍可用便保持位置，否则选收成最高的宜居区，平手按区域号。
    private int ViableRegion(int planet, int preferred = -1)
    {
        if (preferred >= 0 && Climate(planet, preferred).Habitable) return preferred;
        int best = -1, harvest = -1;
        foreach (var region in Regions(planet))
        {
            var climate = Climate(planet, region.Id);
            if (!climate.Habitable || climate.Harvest <= harvest) continue;
            best = region.Id;
            harvest = climate.Harvest;
        }
        return best;
    }

    // 同秒多次调光或调轨也要逐条切断稳定期，不能只比较操作前后的最终环境。
    private void RefreshHabitats(long? commandId = null)
    {
        foreach (var life in _biospheres)
        {
            int region = ViableRegion(life.PlanetId, life.RegionId);
            bool habitable = region >= 0;
            bool ecology = life.Stage is LifeStage.Microbes or LifeStage.Complex;
            int place = habitable && (ecology || life.Stage == LifeStage.Intelligent) ? region : life.RegionId;
            var updated = life with { Habitable = habitable, RegionId = place, Dormant = ecology && !habitable };
            if (habitable == life.Habitable || life.Stage == LifeStage.Settled)
            {
                _biospheres[life.PlanetId - 1] = updated;
                continue;
            }
            updated = updated with { StableSeconds = 0, HostileSeconds = 0 };
            if (habitable)
                Evolve(life, updated, "Resume", ecology ? "宜居恢复，生态苏醒并重新累计" : "出现宜居区，开始累计稳定期", commandId);
            else if (ecology)
                Evolve(life, updated, "Dormant", "最后一处宜居区消失，生态休眠，宽限期 100 万年", commandId);
            else
                Evolve(life, updated, "Interrupt", "最后一处宜居区消失，连续稳定期清零", commandId);
        }
    }

    private void ResolveWindows()
    {
        foreach (var life in _biospheres)
        {
            if (EvolutionClock.Remaining(life) != 0) continue;
            var next = life with { StableSeconds = 0, HostileSeconds = 0 };
            if (!life.Habitable)
            {
                if (life.Stage == LifeStage.Complex)
                    Evolve(life, next with { Stage = LifeStage.Microbes }, "Regress",
                        "持续失宜 100 万年，复杂生态退化为休眠微生物");
                else
                    Evolve(life, next with { Stage = LifeStage.Barren, RegionId = -1, Dormant = false },
                        "Extinct", "持续失宜 100 万年，微生物灭绝");
                continue;
            }
            if (life.Stage == LifeStage.Microbes)
            {
                Evolve(life, next with { Stage = LifeStage.Complex }, "Complex", "微生物连续宜居 300 万年，形成复杂生态");
                continue;
            }

            bool origin = life.Stage == LifeStage.Barren;
            int chance = origin ? 30 : 20;
            var random = new SeedStream(life.RandomState);
            int draw = random.Next(1, 100);
            next = next with { RandomState = random.State };
            if (draw > chance)
            {
                Evolve(life, next, "Fail", $"宜居满 100 万年，{(origin ? "生命" : "智慧")}尚未出现（概率 {chance}%，抽取 {draw}）");
                continue;
            }
            int region = ViableRegion(life.PlanetId, life.RegionId);
            next = next with { RegionId = region, Stage = origin ? LifeStage.Microbes : LifeStage.Intelligent };
            string text = origin ? "自然起源，出现微生物" : "复杂生态中出现智慧种群";
            Evolve(life, next, origin ? "Origin" : "Intelligent", $"{text}（概率 {chance}%，抽取 {draw}）");
            if (!origin) SettleLife(next);
        }
    }

    private void SettleLife(LifeState life, long? commandId = null)
    {
        // 优先分配从未使用的名额。旧名额仅在文明消亡且没有新名额时才可重用。
        int free = Civilizations.Where(c => !c.Alive).Select(c => c.Id)
            .OrderBy(id => _biospheres.Any(l => l.CivId == id)).ThenBy(id => id).FirstOrDefault(-1);
        int site=ViableRegion(life.PlanetId,life.RegionId);
        if(HasCouncil && site>=0 && life.Habitable)
        {
            free=Civilizations.FirstOrDefault(c=>!c.Alive && !_nations.ContainsKey(c.Id))?.Id
                ?? NewOffice(life.PlanetId,"待定居");
        }
        var (state, message) = EvolutionClock.TrySettle(life, site, free);
        if (state.Waiting)
        {
            if (!life.Waiting) Evolve(life, state, "Wait", message, commandId);
            return;
        }

        if (Geological) BeginSociety();
        int planet = state.PlanetId;
        // 复用时去掉旧星球到活动槽的引用。旧聚落、口述及遗址记录保留当时的行星、原名。
        int previous = _homePlanets[free];
        if (previous != planet && Life(previous).CivId == free)
            _biospheres[previous - 1] = Life(previous) with { CivId = -1 };
        _homePlanets[free] = planet;
        const int people = 300, food = 24;
        var city = new Settlement(free, state.RegionId, people, food, 0) { PlanetId = planet };
        if(Frontier)
        {
            RegisterSettlements();
            RegisterTown(city,0,Year,"新的智慧种群在此定居");
        }
        Settlements = Array.AsReadOnly(Settlements.Append(city).OrderBy(s => s.CivId).ThenBy(s => s.RegionId).ToArray());
        var civs = Civilizations.ToArray();
        civs[free] = new(free, Regions(planet)[state.RegionId].Name, people, food, 0, 0, 1, true);
        Civilizations = Array.AsReadOnly(civs);
        EstablishDevelopment(free);
        if(HasCouncil)Enrol(free);
        if(HasTrade){RegisterStores();InvalidateIndustry();}
        Evolve(life, state, "Settle", $"{message}，{people} 人，储粮 {food}", commandId);
    }

    private void AdmitWaiting(long? commandId = null)
    {
        foreach (var life in _biospheres)
            if (life.Waiting && life.Habitable) SettleLife(life, commandId);
    }

    public Preview PreviewSeed(int planetId, int regionId)
    {
        CheckPlanet(planetId);
        if (regionId is < 0 or >= 12) throw new ArgumentOutOfRangeException(nameof(regionId));
        if (Life(planetId).Stage != LifeStage.Barren)
            throw new ArgumentOutOfRangeException(nameof(planetId), "这颗行星已有生命。");
        if (!Climate(planetId, regionId).Habitable)
            throw new ArgumentOutOfRangeException(nameof(regionId), "目标区域须满足温标 5 至 30 且水分不低于 0.4。");
        return new Preview(_nextCommand, Seconds, planetId, 0, 1, 1)
            { Kind = "Seed", Owner = _identity, RegionId = regionId };
    }

    private void CommitSeed(Preview p)
    {
        var life = Life(p.TargetId);
        var next = life with { Stage = LifeStage.Microbes, RegionId = p.RegionId,
            StableSeconds = 0, HostileSeconds = 0, Dormant = false };
        Evolve(life, next, "Seed", "播种成功，微生物开始生长", p.Id);
        var entry = new WorldEvent(_events.Count + 1L, Seconds, p.TargetId, p.Kind, _evolutionLog[^1].Text)
            { CommandId = _nextCommand++, RegionId = p.RegionId, OldValue = p.OldValue, Value = p.Value };
        _events.Add(entry);
        RememberInput(entry);
    }

    private void Evolve(LifeState before, LifeState after, string kind, string description, long? commandId = null)
    {
        int planet = after.PlanetId;
        int region = after.RegionId >= 0 ? after.RegionId : before.RegionId;
        _biospheres[planet - 1] = after;
        string place = _bodies[planet].Name + (region >= 0 ? $"·{Regions(planet)[region].Name}" : "");
        var item = new EvolutionEvent(_evolutionLog.Count + 1L, Seconds, planet, region, kind,
            $"{place} · {description}", before.Stage, after.Stage, after.CivId, commandId)
            { CivName = after.CivId < 0 ? "" : Civilizations[after.CivId].Name };
        _evolutionLog.Add(item);
        using var stream = new MemoryStream(128);
        using var w = new BinaryWriter(stream);
        w.Write(_evolutionHash);
        w.Write(item.Id);
        w.Write(item.Seconds);
        w.Write(item.PlanetId);
        w.Write(item.RegionId);
        w.Write(item.Kind);
        w.Write((int)item.Before);
        w.Write((int)item.After);
        w.Write(item.CivId);
        w.Write(item.CommandId ?? 0);
        _evolutionHash = SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    private void WriteEvolution(BinaryWriter w)
    {
        w.Write(Primordial);
        w.Write(SocietyStart);
        w.Write(SocialEpoch);
        w.Write(_socialPeriods.Count);
        foreach (var period in _socialPeriods)
        {
            w.Write(period.StartSeconds);
            w.Write(period.EndSeconds);
            w.Write(period.FirstYear);
        }
        w.Write(_evolutionHash);
        foreach (int planet in _homePlanets) w.Write(planet);
        foreach (var life in _biospheres)
        {
            w.Write(life.PlanetId);
            w.Write((int)life.Stage);
            w.Write(life.RegionId);
            w.Write(life.Habitable);
            w.Write(life.Dormant);
            w.Write(life.StableSeconds);
            w.Write(life.HostileSeconds);
            w.Write(life.Waiting);
            w.Write(life.CivId);
            w.Write(life.RandomState);
        }
    }
}
