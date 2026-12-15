using System.Security.Cryptography;

namespace Cosmos.Core;

public sealed partial class World
{
    // 每次追加事件或年报只哈希一次。单步、加速和查询都无需重扫历年记录。
    private byte[] _historyHash = new byte[32];

    private void RememberInput(WorldEvent entry)
    {
        if (entry.Kind == "Natural") _natural = entry;
        if (entry.Kind == "Light") _light = entry;
        if (entry.Kind == "Orbit") _orbits[entry.TargetId] = entry;
        using var buffer = new MemoryStream(128);
        using var w = new BinaryWriter(buffer);
        w.Write(_historyHash);
        w.Write((byte)1);
        w.Write(entry.Id);
        w.Write(entry.Seconds);
        w.Write(entry.CommandId ?? 0);
        w.Write(entry.TargetId);
        w.Write(entry.Kind);
        w.Write(entry.OldValue);
        w.Write(entry.Value);
        w.Write(entry.CivId);
        w.Write(entry.RegionId);
        w.Write(entry.Amount);
        w.Write(entry.Pattern);
        w.Write(entry.ProjectId);
        w.Write(entry.WitnessCount);
        if (entry.Facility is int kind) w.Write(kind);
        w.Write(entry.Observations.Count);
        foreach (var memory in entry.Observations)
        {
            w.Write(memory.CivId);
            w.Write(memory.PlanetId);
            w.Write(memory.RegionId);
            w.Write(memory.Pattern);
            w.Write(memory.Year);
            w.Write(memory.Seconds);
            w.Write(memory.Anomaly);
            w.Write(memory.PreviousYear);
        }
        _historyHash = SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    private static void WriteOption(BinaryWriter w, DecisionOption option)
    {
        w.Write(option.Kind);
        w.Write(option.Available);
        w.Write(option.Survival);
        w.Write(option.Preference);
        w.Write(option.Experience);
        w.Write(option.Cost);
        w.Write(option.Score);
    }

    private void RememberReport(YearReport report)
    {
        using var buffer = new MemoryStream(2048);
        using var w = new BinaryWriter(buffer);
        w.Write(_historyHash);
        w.Write((byte)2);
        w.Write(report.Year);
        w.Write(report.Rows.Count);
        foreach (var r in report.Rows)
        {
            w.Write(r.CivId);
            w.Write(r.RegionId);
            w.Write(r.Population);
            w.Write(r.Initial);
            w.Write(r.Harvest);
            w.Write(r.Aid);
            w.Write(r.Demand);
            w.Write(r.Used);
            w.Write(r.Remaining);
            w.Write(r.Shortage);
            w.Write(r.Births);
            w.Write(r.Deaths);
            w.Write(r.Incoming);
            w.Write(r.Outgoing);
            w.Write(r.FinalPopulation);
            w.Write(r.TargetId);
            w.Write(r.Climate.Flux);
            w.Write(r.Climate.Temperature);
            w.Write(r.Climate.Cold);
            WriteOption(w, r.Choice);
            WriteOption(w, r.Alternative);
            w.Write(r.EventId);
        }
        w.Write(report.Events.Count);
        foreach (var e in report.Events)
        {
            w.Write(e.Id);
            w.Write(e.CivId);
            w.Write(e.PlanetId);
            w.Write(e.RegionId);
            w.Write(e.Pattern);
            w.Write(e.Kind);
            w.Write(e.SourceEventId ?? 0);
            w.Write(e.OldValue);
            w.Write(e.Value);
            w.Write(e.Causes.Count);
            foreach (var cause in e.Causes) w.Write(cause);
            w.Write(e.Influences.Count);
            foreach (var influence in e.Influences) w.Write(influence);
        }
        _historyHash = SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    private void WriteCivilizationState(BinaryWriter w)
    {
        w.Write(_historyHash);
        w.Write(_nextHistory);
        w.Write(_memories.Count);
        w.Write(_surfaceActions.Count);
        w.Write(Settings.NaturalPopulation);
        w.Write(Settings.BayStock);
        w.Write(Settings.RidgeStock);
        w.Write(Settings.BayPreference);
        w.Write(Settings.RidgePreference);
        w.Write(Settings.ValleyCapacity);
        w.Write(Settings.BayAid);
        w.Write(Settings.RidgeAid);
        w.Write(Settlements.Count);
        foreach (var s in Settlements)
        {
            w.Write(s.CivId);
            w.Write(s.RegionId);
            w.Write(s.Population);
            w.Write(s.Stock);
            w.Write(s.HungryYears);
            w.Write(s.LastAction);
        }
        w.Write(Civilizations.Count);
        foreach (var civ in Civilizations)
        {
            w.Write(civ.Id);
            w.Write(civ.Name);
            w.Write(civ.Population);
            w.Write(civ.Stock);
            w.Write(civ.Migrated);
            w.Write(civ.ShortageYears);
            w.Write(civ.SettlementCount);
            w.Write(civ.Alive);
        }
    }
}
