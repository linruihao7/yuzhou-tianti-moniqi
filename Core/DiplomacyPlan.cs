namespace Cosmos.Core;

public sealed partial class World
{
    // 每对文明每年只有一个结算槽。先兑现上一年的条件承诺，再看新求助，双方均温饱才交流知识。
    private sealed record DiplomacyPlan(RelationState State, DiplomacyEvent? Entry = null)
    {
        public DiplomacyEvent[]? Exchanges {get;init;}
        public Dictionary<(int,int),RelationState>? Treaties {get;init;}
    }

    private DiplomacyPlan PlanDiplomacy(List<Account> accounts, Preview? preview, bool settled)
    {
        if(HasCouncil)return Negotiate(accounts,preview,settled);
        if (!Relations.Contacted || Relations.LastYear == Year) return new(Relations);
        if (!Civilizations.All(c => c.Alive && HomePlanet(c.Id) == Relations.PlanetId))
            return new(new RelationState());

        var state = Relations with
        {
            PledgeYear = 0, PledgedBy = -1, PledgedTo = -1, PledgedAmount = 0, PledgeEventId = null
        };
        bool pledged = Relations.PledgeYear == Year &&
            accounts.Any(a => a.CivId == Relations.PledgedTo && a.Shortage > 0);
        var receiver = accounts.Where(a => a.Shortage > 0 && (!pledged || a.CivId == Relations.PledgedTo))
            .OrderByDescending(a => a.Shortage).ThenBy(a => a.CivId).ThenBy(a => a.RegionId).FirstOrDefault();
        if (receiver is null) return ShareKnowledge(accounts, state, preview, settled);

        var donors = accounts.Where(a => a.CivId != receiver.CivId).ToArray();
        // 本文明仍有人挨饿时，其他聚落也要优先留粮。禁止一边饥荒一边对外输送。
        var donor = donors.OrderByDescending(a => a.Remaining - a.SafetyReserve).ThenBy(a => a.RegionId).First();
        int available = donors.Any(a => a.Shortage > 0) ? 0 : Math.Max(0, donor.Remaining - donor.SafetyReserve);
        int requested = receiver.Shortage;
        int guarantee = pledged ? Math.Min(requested, Relations.PledgedAmount) : 0;
        if (available == 0 && !pledged) return new(state);

        // 生存已由下一年口粮保障。迁徙倾向低的文明更重视额外储备，履约及共同意愿加强援助动机。
        double mobility = donor.CivId == 0 ? Settings.BayPreference : Settings.RidgePreference;
        double attitude = pledged || Settings.Cooperation ? 1 : .57 + .43 * mobility;
        var offer = Option("Share", "送出援粮", available > 0 && available >= guarantee,
            $"本地保留 {donor.SafetyReserve} 粮，可转让 {available} 粮", 1, attitude,
            (100 + state.Trust) / 200d, .3);
        var retain = Option("Retain", "增加本地储备", true, "转运需要人力，储备可抵御未来短收", 1, .5, .5, 0);
        bool breach = guarantee > available;
        bool refuse = !pledged && offer.Score <= retain.Score;
        string kind = breach ? "Breach" : refuse ? "Refuse" : "Food";
        int amount = kind == "Food" ? Math.Min(requested, available) : 0;
        int trust = kind == "Refuse" ? state.Trust : RelationState.AdjustTrust(state.Trust, kind == "Food");
        var regions = Regions(donor.PlanetId);
        string from = Civilizations[donor.CivId].Name, to = Civilizations[receiver.CivId].Name;
        string route = $"{from}（{regions[donor.RegionId].Name}）→ {to}（{regions[receiver.RegionId].Name}）";
        string detail = kind switch
        {
            "Breach" => $"约定保供 {guarantee} 粮，保留本地口粮后仅能转让 {available}，未履约",
            "Refuse" => "议会决定增加本地储备，拒绝本次求助，没有违约",
            _ => $"缺口 {requested}，送粮 {amount}，留足下年口粮 {donor.SafetyReserve}。次年仍缺时承诺补足至多 {amount} 粮"
        };
        string text = $"{(settled ? "" : "预演 · ")}{route} · {detail}，信任 {state.Trust} → {trust}";
        var item = new DiplomacyEvent(_diplomacyHistory.Count + 1L, SocialEpoch + Year * YearSeconds,
            Year, kind, donor.PlanetId, donor.CivId, donor.RegionId, receiver.CivId, receiver.RegionId,
            amount, state.Trust, trust, text)
        {
            FromName = from, ToName = to, Reserve = donor.SafetyReserve, Requested = requested,
            Available = available, Offer = offer, Retain = retain,
            PledgeEventId = pledged ? Relations.PledgeEventId : null
        };
        state = state with { Trust = trust, LastYear = Year, Cooperative = JointIntent(trust) };
        if (amount > 0)
        {
            donor.FoodSent = receiver.FoodReceived = amount;
            CalculateBalance(donor);
            CalculateBalance(receiver);
            state = state with
            {
                FoodTotal = checked(state.FoodTotal + amount), PledgeYear = Year + 1,
                PledgedBy = donor.CivId, PledgedTo = receiver.CivId, PledgedAmount = amount,
                PledgeEventId = item.Id
            };
        }
        return new(state, item);
    }

    private DiplomacyPlan ShareKnowledge(List<Account> accounts, RelationState state, Preview? preview, bool settled)
    {
        // 只传递已掌握的内容。双方项目同时具备交流条件时按接收方编号决胜。
        int Progress(DevelopmentState d) => preview is { IsInspire: true } && preview.CivId == d.CivId
            ? (int)preview.Value : d.Progress;

        foreach (var civ in Civilizations)
        {
            var learner = Development(civ.Id);
            if ((!learner.CanInspire && !HasPaths) || learner.ProjectId < 0 || learner.Labor <= 0 ||
                learner.Materials < learner.MaterialCost) continue;
            var teacher = Development(1 - civ.Id);
            bool completed = learner.ProjectId switch
            {
                StorageProject => teacher.Storage,
                IrrigationProject => teacher.Irrigation,
                MarketProject => CityAges.At(this,teacher.CivId)>=2,
                GuildProject => CityAges.At(this,teacher.CivId)>=3,
                WorkshopProject => teacher.Workshop,
                AstronomyProject => teacher.Observatory,
                CommunicationProject => teacher.Communication,
                EngineeringProject => teacher.OrbitalEngineering,
                _ => false
            };
            int known = completed ? learner.Required :
                teacher.ProjectId == learner.ProjectId ? Progress(teacher) : 0;
            int points = Math.Min(3, Math.Min(known, learner.Required) - Progress(learner));
            if (points <= 0) continue;

            Account Primary(int id) => accounts.Where(a => a.CivId == id)
                .OrderByDescending(a => a.Population).ThenBy(a => a.RegionId).First();
            var from = Primary(teacher.CivId);
            var to = Primary(learner.CivId);
            int trust = RelationState.AdjustTrust(state.Trust, true);
            string fromName = Civilizations[teacher.CivId].Name;
            string text = $"{(settled ? "" : "预演 · ")}{fromName}向{civ.Name}分享{learner.Project}研究 {points} 点，" +
                $"计入年度 10 点上限，信任 {state.Trust} → {trust}";
            var item = new DiplomacyEvent(_diplomacyHistory.Count + 1L, SocialEpoch + Year * YearSeconds,
                Year, "Knowledge", from.PlanetId, from.CivId, from.RegionId, to.CivId, to.RegionId,
                points, state.Trust, trust, text)
            {
                FromName = fromName, ToName = civ.Name, ProjectId = learner.ProjectId
            };
            return new(state with { Trust = trust, LastYear = Year, Cooperative = JointIntent(trust),
                KnowledgeTotal = checked(state.KnowledgeTotal + points) }, item);
        }
        return new(state);
    }
}
