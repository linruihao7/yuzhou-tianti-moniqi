namespace Cosmos.Core;

public sealed partial class World
{
    private const int RelayCost = 100;
    private const int AnnualInvestment = 20;
    private const int MaintenanceCost = 2;

    private bool RelayResident(int id, int planet) =>
        id >= 0 && Civilizations[id].Alive && HomePlanet(id) == planet;

    private void CommitOrbit(YearReport report, bool[] ready)
    {
        for (int planet = 1; planet <= 3; planet++)
        {
            var station = Station(planet);
            if(HasPaths && station.Status is "Building" or "Ready" or "Paused" &&
                (FrozenEra(station.OwnerId)||FrozenEra(station.PartnerId))) continue;
            if(Frontier && station.Status is "Building" or "Paused" or "Ready" &&
                (station.OwnerId>=0 && _equipped[station.OwnerId]>0 ||
                 station.PartnerId>=0 && _equipped[station.PartnerId]>0))
            {
                _stations[planet-1]=station with {Reason="本年派出拓荒队，保留原有建站进度"};
                continue;
            }
            _stations[planet - 1] = station.Status switch
            {
                "None" => ProposeRelay(report, station, ready),
                "Building" or "Paused" => BuildRelay(report, station),
                "Ready" => LaunchRelay(report, station),
                _ => MaintainRelay(report, station)
            };
        }
    }

    private RelayProposal ScoreRelay(int id, bool[] ready, int year)
    {
        int planet = HomePlanet(id), other = RelayAlly(id,ready);
        RelationState relationship=Mutual(id,other);
        var own = Development(id);
        var partner = Development(other);
        bool Eligible(int civ, DevelopmentState tech) => ready[civ] && tech.Workshop &&
            tech.Observatory && tech.Communication && tech.OrbitalEngineering && tech.FedYears >= 2;
        bool qualified = Eligible(id, own);
        bool both = RelayResident(other, planet) && relationship.Contacted && relationship.PlanetId == planet &&
            relationship.Cooperative && Eligible(other, partner);
        bool solo = qualified && own.Materials >= AnnualInvestment;
        bool joint = qualified && both && own.Materials >= AnnualInvestment / 2 && partner.Materials >= AnnualInvestment / 2;
        string missing = !ready[id] ? "待下个年末评估轨道研究成果"
            : $"连续足粮 {own.FedYears}/2 年";
        string soloReason = !qualified ? missing : !solo ? "首期需 20 材料" : "独自承担每期 20 材料";
        string jointReason = !qualified ? missing : !both ? "缺少同星球、具备条件的合作方"
            : !joint ? "首期双方各需 10 材料" : $"双方各承担 10 材料，信任 {relationship.Trust}";
        string waitReason = !qualified ? missing : !solo && !joint ? "等待材料或合作方" : "保留材料，推迟通信";
        var single = Option("Solo", "独建", solo, soloReason, .6, .7, .55, 1);
        var pair = Option("Joint", "合建", joint, jointReason, .76, both ? .9 : .35,
            .5 + relationship.Trust / 200d, .5);
        var wait = Option("Wait", "暂缓", true, waitReason, solo || joint ? .25 : .85, .35, .3, 0);
        string prior = _proposals[id].Choice;
        var choice = new[] { single, pair, wait }.Where(o => o.Available)
            .OrderByDescending(o => o.Score).ThenByDescending(o => o.Kind == prior).First();
        DecisionOption Explain(DecisionOption option) => !option.Available || option.Kind == choice.Kind ? option :
            option with { Reason = option.Reason + (option.Score == choice.Score ? "，同分沿用原方案" : "，综合评分较低") };
        return new(id, year, Explain(single), Explain(pair), Explain(wait), choice.Kind, choice.Reason);
    }

    private RelayState ProposeRelay(YearReport report, RelayState vacant, bool[] ready)
    {
        int planet = vacant.PlanetId, owner = -1;
        double best = -1;
        // 先按相同的期末账本评估双方，再为同一行星的工程选出发起者。
        for (int id = 0; id < Civilizations.Count; id++)
        {
            if (!RelayResident(id, planet) || !Development(id).OrbitalEngineering) continue;
            var proposal = _proposals[id] = ScoreRelay(id, ready, report.Year);
            if (proposal.Choice == "Wait") continue;
            double score = proposal.Choice == "Joint" ? proposal.Joint.Score : proposal.Solo.Score;
            if (score <= best) continue;
            best = score;
            owner = id;
        }
        if (owner < 0) return vacant;
        int partner = _proposals[owner].Choice == "Joint" ? RelayAlly(owner,ready) : -1;
        for(int i=0;i<Civilizations.Count;i++)
            if(i!=owner && i!=partner && RelayResident(i,planet) && _proposals[i].Choice == "Solo")
                _proposals[i] = _proposals[i] with
                    { Choice = "Wait", Reason = "本星球已有同分在先的中继提案" };
        string name = Civilizations[owner].Name;
        string ally = partner < 0 ? "" : Civilizations[partner].Name;
        var state = vacant with
        {
            Status = "Building", OwnerId = owner, PartnerId = partner, OwnerName = name, PartnerName = ally,
            ProposedYear = report.Year, RegionId = Development(owner).ObservatoryRegion,
            Reason = "提案通过，下次年结开始筹资"
        };
        var tech = _developmentHistory.LastOrDefault(e => e.PlanetId == planet && e.CivId == owner &&
            e.ProjectId == EngineeringProject && e.Kind == "Complete");
        string method = partner < 0 ? $"{name}独建" : $"{name}与{ally}合建";
        RecordOrbit(report, state, "Proposal", $"{method}中继站，计划投入 100 材料",
            development: tech, proposal: _proposals[owner]);
        return state;
    }

    // An estimate uses the current stock and scheduled deliveries. Actual
    // transfers are still booked only after the year-end ledgers close.
    public (int Owner, int Partner, string Reason) RelayEstimate(int planet)
    {
        var state = Station(planet);
        if (Geological || state.Status is not ("Building" or "Paused"))
            return (0, 0, state.Reason);
        if (HasPaths && (FrozenEra(state.OwnerId) || FrozenEra(state.PartnerId)))
            return (0, 0, "保持本时代，暂停装配");
        var report = Forecast();
        if (Frontier && report.Rows.Any(r => (r.CivId == state.OwnerId || r.CivId == state.PartnerId) &&
            r.Outgoing > 0 && r.Choice.Kind == "Pioneer"))
            return (0, 0, "预计派出拓荒队，暂停装配");
        return RelayBudget(report, state);
    }

    private (int Owner, int Partner, string Reason) RelayBudget(YearReport report, RelayState state)
    {
        int owner = state.OwnerId, partner = state.PartnerId;
        int throughput=AnnualInvestment;
        if(HasPaths)
        {
            // Precision workshops must have power, actual science deliveries
            // and available transport. Settlements with shortages cannot bid.
            throughput=report.Rows.Where(r=>r.CivId==owner && r.Population>0 && r.Shortage==0)
                .Select(r=>_currentWork.GetValueOrDefault(DistrictKey(owner,r.RegionId)))
                .Where(w=>w!=null && w.Power>0 && w.Received(7)>0)
                .Select(w=>Math.Min(3,1+(w!.Received(4)>0?1:0)+(w.Received(7)>=6?1:0)))
                .DefaultIfEmpty(0).Max();
        }
        int target = Math.Min(throughput, RelayCost - state.Invested);
        int share = state.Joint ? target / 2 : 0;
        string reason = !RelayResident(owner, state.PlanetId) ? "发起方已无在住聚落" :
            state.Joint && (!RelayResident(partner, state.PlanetId) || !Mutual(state.OwnerId,partner).Cooperative) ? "合作方退出承诺" :
            Development(owner).FedYears == 0 || state.Joint && Development(partner).FedYears == 0 ? "出现饥荒，优先维生" :
            throughput==0 ? "等待供电和科研班组实际交货" :
            Development(owner).Materials < target - share || state.Joint && Development(partner).Materials < share
                ? HasPaths ? $"材料不足，本期共需 {target}" : state.Joint ? "材料不足，本期双方各需 10" : "材料不足，本期需要 20" : "";
        return reason.Length == 0 ? (target - share, share, "") : (0, 0, reason);
    }

    private RelayState BuildRelay(YearReport report, RelayState state)
    {
        var (own, share, reason) = RelayBudget(report, state);
        if (reason.Length != 0)
        {
            if (state.Status != "Paused" || state.Reason != reason)
                RecordOrbit(report, state, "Pause", $"工程暂停，{reason}。已投入 {state.Invested}，尚缺 {RelayCost - state.Invested}");
            return state with { Status = "Paused", Reason = reason };
        }
        if (state.Status == "Paused")
            RecordOrbit(report, state, "Resume", $"恢复筹建，保留已投入的 {state.Invested} 材料");
        state = state with { Status = "Building", Reason = "按年度预算筹建" };
        state = PayRelay(report, state, state.OwnerId, own, false);
        if (share > 0) state = PayRelay(report, state, state.PartnerId, share, false);
        if (state.Invested < RelayCost) return state;
        state = state with { Status = "Ready", ReadyYear = report.Year, Reason = "材料齐备，下次年结激活" };
        RecordOrbit(report, state, "Ready", "100 材料已齐备，中继站将在下次年结入轨");
        return state;
    }

    private RelayState LaunchRelay(YearReport report, RelayState state)
    {
        state = state with { Status = "Online", LaunchYear = report.Year, Reason = "在轨可用，每年维护费 2 材料" };
        RecordOrbit(report, state, "Launch", $"{Bodies[state.PlanetId].Name}中继站入轨，主动远程通信可用");
        return state;
    }

    private RelayState MaintainRelay(YearReport report, RelayState state)
    {
        if(HasPassage && _stationSupply[state.PlanetId-1]>=MaintenanceCost &&
            (RelayResident(state.OwnerId,state.PlanetId) || RelayResident(state.PartnerId,state.PlanetId)))
        {
            _stationSupply[state.PlanetId-1]-=MaintenanceCost;
            RecordOrbit(report,state,"OnStation","使用靠泊飞船交付的两份材料完成维护，地面无需再付");
            return state with{Status="Online",MissedYears=0,Reason="使用在轨物资完成维护"};
        }
        int Stock(int id) => RelayResident(id, state.PlanetId) ? Development(id).Materials : 0;
        int available = Stock(state.OwnerId), pooled = Stock(state.PartnerId);
        if (available + pooled < MaintenanceCost)
        {
            int missed = checked(state.MissedYears + 1);
            string reason = missed < 2 ? "本年未缴维护费，连续两年将离线" : "缺少维护费，补齐当年 2 材料即可恢复";
            if (missed <= 2)
                RecordOrbit(report, state, missed == 1 ? "Miss" : "Offline",
                    missed == 1 ? reason : "连续两年未能维护，中继站离线，主动通信暂停");
            return state with { Status = missed == 1 ? "Online" : "Offline", MissedYears = missed, Reason = reason };
        }
        // 维护期只需付清当年费用。共同持有者平摊，一方缺料时允许另一方补足。
        int first = Math.Clamp(state.Joint ? 1 : 2, Math.Max(0, MaintenanceCost - pooled), Math.Min(2, available));
        if (first > 0) PayRelay(report, state, state.OwnerId, first, true);
        if (first < MaintenanceCost) PayRelay(report, state, state.PartnerId, MaintenanceCost - first, true);
        if (!state.Active) RecordOrbit(report, state, "Restore", "本年维护费已付清，中继站恢复通信");
        return state with { Status = "Online", MissedYears = 0, Reason = "在轨可用，本年维护费已付清" };
    }

    private RelayState PayRelay(YearReport report, RelayState state, int civ, int amount, bool maintenance)
    {
        var tech = Development(civ);
        int remaining = tech.Materials - amount;
        if (remaining < 0 || amount <= 0) throw new InvalidOperationException("中继站支出超出可用材料。");
        if (!maintenance)
            state = state with
            {
                Invested = state.Invested + amount,
                OwnerPaid = state.OwnerPaid + (civ == state.OwnerId ? amount : 0),
                PartnerPaid = state.PartnerPaid + (civ == state.PartnerId ? amount : 0)
            };
        string kind = maintenance ? "Maintenance" : "Contribute";
        string name = Civilizations[civ].Name;
        string text = maintenance ? $"{name}支付中继站维护费 {amount} 材料，余 {remaining}" :
            $"{name}出资 {amount} 材料，余 {remaining}，工程累计 {state.Invested}/{RelayCost}";
        var site = report.Rows.First(r => r.CivId == civ && r.FinalPopulation > 0);
        var entry = new DevelopmentEvent(_developmentHistory.Count + 1L, report.EndSeconds, report.Year,
            civ, state.PlanetId, site.RegionId, kind, text, -1, tech.Materials, 0, amount,
            remaining, 0, 0, site.EventId) { CivName = name };
        _developmentHistory.Add(entry);
        RememberDevelopment(entry);
        if(HasTrade)TakeSupplies(civ,Place(civ,site.RegionId)?.Id??0,amount,maintenance?"轨道维护":"中继站建设",report.EndSeconds);
        _developments[civ] = tech with { Materials = remaining };
        RecordOrbit(report, state, kind, text, amount, entry);
        return state;
    }

    private void RecordOrbit(YearReport report, RelayState state, string kind, string text,
        int amount = 0, DevelopmentEvent? development = null, RelayProposal? proposal = null)
    {
        int civ = development?.CivId ?? state.OwnerId;
        bool leader = civ == state.OwnerId;
        int stock = RelayResident(civ, state.PlanetId) ? Development(civ).Materials : 0;
        var entry = new OrbitEvent(_orbitHistory.Count + 1L, report.EndSeconds, report.Year,
            state.PlanetId, development?.RegionId ?? state.RegionId, civ,
            leader ? state.PartnerId : state.OwnerId, kind, text, leader ? state.OwnerName : state.PartnerName,
            amount, stock + amount, stock, state.Invested, development?.Id) { Proposal = proposal };
        _orbitHistory.Add(entry);
        RememberOrbit(entry);
    }
}
