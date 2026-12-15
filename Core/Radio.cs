namespace Cosmos.Core;

public sealed partial class World
{
    private RadioMessage RadioById(long id) => _messages[checked((int)id - 1)];

    // 首次联系只在两座可用的中继站之间发起。原初星海也可在两地分别发展至此后自然触发。
    private void TryFirstTransmission(int? endYear = null)
    {
        int first = HomePlanet(0), second = HomePlanet(1);
        if (first == second || !CanTransmit(0) || !CanTransmit(1)) return;
        if (_messages.Any(m => m.FromPlanetId == first && m.ToPlanetId == second && m.ReplyToId == null)) return;
        Transmit(0, null, null, endYear);
    }

    private void Transmit(int from, RadioMessage? request, long? previous, int? endYear)
    {
        // 回传时对方可能已经消亡。沿原发信地的方向发送，不能根据不可见的存活状态替议会决定。
        int to = 1 - from;
        int origin = HomePlanet(from), target = request?.FromPlanetId ?? HomePlanet(to);
        int sourceArea = Station(origin).RegionId, targetArea = request?.FromRegionId ?? Station(target).RegionId;
        string sender = Civilizations[from].Name, recipient = request?.FromName ?? Civilizations[to].Name;
        var (x1, y1) = Position(origin);
        var (x2, y2) = Position(target);
        double distance = Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
        long arrival = checked(Seconds + TravelSeconds(distance));
        int pattern = request?.Pattern ?? 0;
        var letter = new RadioMessage(_messages.Count + 1L, Seconds, arrival, from, to, origin, target,
            sourceArea, targetArea, sender, recipient, pattern, distance, x1, y1, x2, y2, request?.Id, "InFlight");
        _messages.Add(letter);
        _inFlight.Add((arrival, letter.Id));
        string action = request == null ? "发出" : "回传";
        LogRadio(letter, request == null ? "Send" : "Return",
            $"{sender}中继站向{Bodies[target].Name}{action}「{SignalPatterns[pattern]}」，预计 {letter.DelaySeconds} 秒后抵达",
            previous, endYear);
    }

    private void ProcessRadioClock()
    {
        // 先投递已经在途的信号。同秒多信按发信编号处理，成功、无人接收都只出队一次。
        while (_inFlight.Count > 0 && _inFlight.Min.Arrival == Seconds)
        {
            var next = _inFlight.Min;
            _inFlight.Remove(next);
            var message = RadioById(next.Id);
            var previous = _radioHistory.Last(e => e.MessageId == message.Id);
            int receiver = message.ToCivId;
            bool present = RelayResident(receiver, message.ToPlanetId);
            bool reachable = present && CanTransmit(receiver);
            message = message with { Status = reachable ? "Delivered" : "Unreceived" };
            _messages[(int)message.Id - 1] = message;
            if (!reachable)
            {
                string reason = present ? "中继站已离线，未能接收" : "原文明已消亡，无人接收";
                LogRadio(message, "Unreceived", $"信号抵达{Bodies[message.ToPlanetId].Name}，{reason}", previous.Id);
                continue;
            }

            bool reply = message.ReplyToId != null;
            bool wary = !reply && Settings.Cautious;
            int trust = reply ? 10 : wary ? 0 : 5, alert = wary ? 10 : 0;
            string change = wary ? $"警戒 +{alert}" : $"信任 +{trust}";
            string kind = reply ? "回信" : "信号";
            LogRadio(message, reply ? "Receive" : "Deliver",
                $"{message.ToName}观测台收到来自{Bodies[message.FromPlanetId].Name}的「{SignalPatterns[message.Pattern]}」{kind}，{change}",
                previous.Id, trust: trust, alert: alert);
            if (!reply) _awaitingDecision.Add(message.Id);
        }

        if (_nextTransmission == Seconds)
        {
            _nextTransmission = long.MaxValue;
            TryFirstTransmission();
        }
    }

    private void CommitRadioYear(YearReport report)
    {
        foreach (long id in _awaitingDecision)
        {
            var message = RadioById(id);
            int receiver = message.ToCivId;
            if (!RelayResident(receiver, message.ToPlanetId)) continue;
            var contact = _contacts[PairKey(message.FromPlanetId, message.ToPlanetId)];
            bool online = CanTransmit(receiver), fed = Development(receiver).FedYears > 0;
            bool wary = Settings.Cautious;
            string why = !online ? "中继站离线，无法发射" : !fed ? "本地缺粮，优先维生" :
                wary ? "只收到一次陌生光序，封存记录以免暴露位置" : "收到清晰光序，重复原节奏可检验对方能否接收";
            var answer = Option("Reply", "原样回传", online && fed, online && fed ? "用原节奏试探对方" : why,
                .68, wary ? .2 : .9, .5 + contact.Trust / 200d, .35);
            var silence = Option("Silence", "保持沉默", true, "保留观测记录，不主动暴露位置",
                .7, wary ? .95 : .25, .5 + contact.Alert / 200d, 0);
            bool reply = answer.Available && answer.Score > silence.Score;
            if (reply)
            {
                answer = answer with { Reason = why };
                silence = silence with { Reason = "沉默可降低暴露风险，但无法验证光序来源，评分较低" };
            }
            else
            {
                silence = silence with { Reason = why };
                if (answer.Available) answer = answer with { Reason = "回传可能暴露位置，评分较低" };
            }
            var delivery = _radioHistory.Last(e => e.MessageId == id && e.Kind == "Deliver");
            string choice = reply ? "同意回传" : "保持沉默";
            long vote = LogRadio(message, reply ? "Reply" : "Silence", $"{message.ToName}议会{choice}。{why}",
                delivery.Id, report.Year, respond: answer, keepSilent: silence);
            if (reply) Transmit(receiver, message, vote, report.Year);
        }
        _awaitingDecision.Clear();
        if (_nextTransmission == long.MaxValue && (Settings.Interstellar || Primordial))
            TryFirstTransmission(report.Year);
    }

    private long LogRadio(RadioMessage message, string kind, string text, long? previous, int? endYear = null,
        int trust = 0, int alert = 0, DecisionOption? respond = null, DecisionOption? keepSilent = null)
    {
        var key = PairKey(message.FromPlanetId, message.ToPlanetId);
        var before = _contacts.GetValueOrDefault(key, NoContact);
        var after = before;
        if (kind is "Deliver" or "Receive")
        {
            after = new(true, Math.Clamp(before.Trust + trust, -100, 100), Math.Clamp(before.Alert + alert, 0, 100));
            _contacts[key] = after;
        }
        bool sending = kind is "Send" or "Return";
        long id = _radioHistory.Count + 1L;
        _radioHistory.Add(new RadioEvent(id, Seconds, endYear ?? SocietyYearAt(Seconds), kind, message.Id,
            sending ? message.FromCivId : message.ToCivId, sending ? message.FromPlanetId : message.ToPlanetId,
            sending ? message.FromRegionId : message.ToRegionId, sending ? message.FromName : message.ToName, text,
            before.Trust, after.Trust, before.Alert, after.Alert, previous)
            { IsAnnual = endYear.HasValue, Respond = respond, KeepSilent = keepSilent });
        return id;
    }
}
