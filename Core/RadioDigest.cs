namespace Cosmos.Core;

public sealed partial class World
{
    // 每对不同母星只主动试探一次，回传不再触发回传。三颗行星的消息和记录总量有固定上限。
    private void WriteRadio(BinaryWriter w)
    {
        w.Write(Settings.Interstellar);
        w.Write(Settings.Cautious);
        w.Write(Settings.Opposite);
        w.Write(Settings.FirstTransmissionSeconds);
        w.Write(_nextTransmission);
        w.Write(NextMessageSeconds);
        w.Write(_inFlight.Count);
        foreach (var pending in _inFlight)
        {
            w.Write(pending.Arrival);
            w.Write(pending.Id);
        }
        w.Write(_awaitingDecision.Count);
        foreach (long id in _awaitingDecision) w.Write(id);
        w.Write(_contacts.Count);
        foreach (var (pair, relation) in _contacts.OrderBy(p => p.Key))
        {
            w.Write(pair.Item1);
            w.Write(pair.Item2);
            w.Write(relation.Contacted);
            w.Write(relation.Trust);
            w.Write(relation.Alert);
        }
        w.Write(_messages.Count);
        foreach (var m in _messages)
        {
            w.Write(m.Id);
            w.Write(m.SentSeconds);
            w.Write(m.ArrivalSeconds);
            w.Write(m.FromCivId);
            w.Write(m.ToCivId);
            w.Write(m.FromPlanetId);
            w.Write(m.ToPlanetId);
            w.Write(m.FromRegionId);
            w.Write(m.ToRegionId);
            w.Write(m.FromName);
            w.Write(m.ToName);
            w.Write(m.Pattern);
            w.Write(m.Distance);
            w.Write(m.FromX);
            w.Write(m.FromY);
            w.Write(m.ToX);
            w.Write(m.ToY);
            w.Write(m.ReplyToId ?? 0);
            w.Write(m.Status);
        }
        w.Write(_radioHistory.Count);
        foreach (var e in _radioHistory)
        {
            w.Write(e.Id);
            w.Write(e.Seconds);
            w.Write(e.Year);
            w.Write(e.Kind);
            w.Write(e.MessageId);
            w.Write(e.CivId);
            w.Write(e.PlanetId);
            w.Write(e.RegionId);
            w.Write(e.CivName);
            w.Write(e.TrustBefore);
            w.Write(e.TrustAfter);
            w.Write(e.AlertBefore);
            w.Write(e.AlertAfter);
            w.Write(e.PreviousId ?? 0);
            w.Write(e.IsAnnual);
            if (e.Respond != null) WriteOption(w, e.Respond);
            if (e.KeepSilent != null) WriteOption(w, e.KeepSilent);
        }
    }
}
