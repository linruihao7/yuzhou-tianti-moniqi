using System.Security.Cryptography;

namespace Cosmos.Core;

public sealed partial class World
{
    private byte[] _orbitHash = new byte[32];
    private byte[] _observationHash = new byte[32];

    private static void WriteProposal(BinaryWriter w, RelayProposal proposal)
    {
        w.Write(proposal.CivId);
        w.Write(proposal.Year);
        w.Write(proposal.Choice);
        WriteOption(w, proposal.Solo);
        WriteOption(w, proposal.Joint);
        WriteOption(w, proposal.Wait);
    }

    private void RememberOrbit(OrbitEvent entry)
    {
        using var buffer = new MemoryStream(256);
        using var w = new BinaryWriter(buffer);
        w.Write(_orbitHash);
        w.Write(entry.Id);
        w.Write(entry.Seconds);
        w.Write(entry.Year);
        w.Write(entry.PlanetId);
        w.Write(entry.RegionId);
        w.Write(entry.CivId);
        w.Write(entry.CivName);
        w.Write(entry.PartnerId);
        w.Write(entry.Kind);
        w.Write(entry.Amount);
        w.Write(entry.Before);
        w.Write(entry.After);
        w.Write(entry.Invested);
        w.Write(entry.DevelopmentId ?? 0);
        if (entry.Proposal != null) WriteProposal(w, entry.Proposal);
        _orbitHash = SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    private void RememberObservation(ObservationRecord entry)
    {
        using var buffer = new MemoryStream(256);
        using var w = new BinaryWriter(buffer);
        w.Write(_observationHash);
        w.Write(entry.Id);
        w.Write(entry.Seconds);
        w.Write(entry.Year);
        w.Write(entry.PlanetId);
        w.Write(entry.RegionId);
        w.Write(entry.CivId);
        w.Write(entry.CivName);
        w.Write(entry.Kind);
        w.Write(entry.Pattern);
        w.Write(entry.ObservedYear);
        w.Write(entry.ObservedSeconds);
        w.Write(entry.DueYear);
        w.Write(entry.IsAnnual);
        w.Write(entry.SourceObservationId ?? 0);
        w.Write(entry.PreviousObservationId ?? 0);
        w.Write(entry.DevelopmentId ?? 0);
        _observationHash = SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    // 待复测表、最近目击索引都能按编号从观测日志唯一重建，不依赖字典迭代顺序。
    private void WriteOrbit(BinaryWriter w)
    {
        w.Write(_orbitHash);
        w.Write(_observationHash);
        w.Write(_orbitHistory.Count);
        w.Write(_observationLog.Count);
        foreach (var state in _stations)
        {
            w.Write(state.PlanetId);
            w.Write(state.RegionId);
            w.Write(state.OwnerId);
            w.Write(state.OwnerName);
            w.Write(state.PartnerId);
            w.Write(state.PartnerName);
            w.Write(state.Status);
            w.Write(state.Invested);
            w.Write(state.OwnerPaid);
            w.Write(state.PartnerPaid);
            w.Write(state.ProposedYear);
            w.Write(state.ReadyYear);
            w.Write(state.LaunchYear);
            w.Write(state.MissedYears);
        }
        foreach (var proposal in _proposals) WriteProposal(w, proposal);
    }
}
