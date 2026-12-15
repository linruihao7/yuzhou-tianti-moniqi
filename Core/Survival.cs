namespace Cosmos.Core;

public sealed partial class World
{
    private readonly List<YearReport> _reports = [];
    private long _nextHistory = 1;
    public CivSettings Settings { get; private set; }
    public IReadOnlyList<Settlement> Settlements { get; private set; }
    public IReadOnlyList<CivStatus> Civilizations { get; private set; }
    public IReadOnlyList<YearReport> Reports { get; }

    /// <summary>预演与实际结算走同一条规则路径。所有中间账本只活在本次调用中。</summary>
    public YearReport Forecast(Preview? preview = null)
    {
        if (preview is not null && !IsCurrent(preview))
            throw new ArgumentException("预览已过期，请重新选择参数。", nameof(preview));
        if(preview!=null && !LegacyReplay && (_workAt!=SocialEpoch+(Year-1)*YearSeconds || _workCommand!=NextCommandId))
            PlanYear(null,false);
        return PlanYear(preview, false);
    }

    public YearReport FinishYear()
    {
        if (Geological) throw new InvalidOperationException("地质时期没有活跃聚落可结算。");
        Step(SocialEpoch + Year * YearSeconds - Seconds);
        return _reports[^1];
    }

    private void SettleYear()
    {
        var report = PlanYear(null, true);
        if(Frontier)
            foreach(var row in report.Rows)
                if(row.Population>0)CloseTrade(row,report.EndSeconds);
        if(Ecological)CloseEcology();
        var survivors = new List<Settlement>(report.Rows.Count);
        foreach (var row in report.Rows)
        {
            if (row.FinalPopulation <= 0) continue;
            var hunger = 0;
            if (row.Shortage > 0 && row.Deaths < row.Population)
                hunger = Settlements.First(s => s.CivId == row.CivId && s.RegionId == row.RegionId).HungryYears + 1;
            survivors.Add(new Settlement(row.CivId, row.RegionId, row.FinalPopulation, row.Remaining, hunger)
                { LastAction = row.Choice.Kind, PlanetId = row.PlanetId });
        }
        Settlements = survivors.AsReadOnly();
        Civilizations = report.Civilizations;
        _reports.Add(report);
        _nextHistory += report.Events.Count;
        RememberReport(report);
        CommitDiplomacy(report);
        CommitDevelopment(report);
        if(HasFamilies)CloseHouseholds(report);
        if(!LegacyReplay)StoreYear();
        _surfaceActions.Clear();
        Array.Clear(_received);
        if(HasCouncil) AfterChapterYear(report);
    }

    private sealed class Account(Settlement start, Climate climate)
    {
        public readonly Settlement Start = start;
        public Climate Weather = climate;
        public int BaseShare,Grown,Seafood,CropPercent=100;
        public int PlanetId => Start.PlanetId;
        public int CivId => Start.CivId;
        public int RegionId => Start.RegionId;
        public int Population => Start.Population;
        public int FinalPopulation => Population + Births - Deaths + Incoming - Outgoing;
        public int Harvest, Aid, Demand, Used, Remaining, Shortage;
        public int FoodReceived, FoodSent;
        public int SafetyReserve => (FinalPopulation + 9) / 10;
        public int Births, Deaths, Incoming, Outgoing, Request;
        public int Target = -1;
        public Works? Plan;
        public PioneerBid? Scout;
        public Trail? CampIn;
        public int Rations;
        public DecisionOption Choice = null!;
        public DecisionOption Alternative = null!;

        public SettlementReport ToRow(long eventId) =>
            new(CivId, RegionId, Population, Start.Stock, Harvest, Aid, Demand, Used, Remaining,
                Shortage, Births, Deaths, Incoming, Outgoing, FinalPopulation, Target, Weather,
                Choice, Alternative, eventId) { PlanetId = Start.PlanetId, FoodReceived = FoodReceived,
                    FoodSent = FoodSent, SafetyReserve = SafetyReserve };
    }

    private YearReport PlanYear(Preview? preview, bool settled)
    {
        if(Frontier)RegisterSettlements();
        if(preview==null)InvalidateIndustry();
        var ecological=Ecological && !Geological?Seasons():null;
        var climates = new Climate[4][];
        var spaces = new int[4][];
        foreach (int planet in Settlements.Select(s => s.PlanetId).Distinct())
        {
            climates[planet] = new Climate[12];
            spaces[planet] = new int[12];
            foreach (var region in Regions(planet))
            {
                climates[planet][region.Id] = Climate(planet, region.Id, preview);
                if(ecological!=null)
                {
                    var local=climates[planet][region.Id];
                    int ratio=ecological.CropPercent[Patch(planet,region.Id)];
                    climates[planet][region.Id]=local with { Harvest=(local.Harvest*ratio+50)/100 };
                }
                // 同号区域分属不同星球，只有岬海南谷采用容量实验参数。
                spaces[planet][region.Id] = planet == 2 && region.Id == 4
                    ? Settings.ValleyCapacity : region.Capacity * 10;
            }
        }
        int nextHire=_nextEmployeeId;
        var accounts = new List<Account>(Settlements.Count);
        foreach (var s in Settlements)
        {
            int received = _received[s.CivId, s.RegionId];
            var opening = received == 0 ? s : s with { Stock = s.Stock - received };
            int projected = preview is { IsAid: true } && preview.CivId == s.CivId
                && preview.RegionId == s.RegionId ? preview.Amount : 0;
            int preset = !Primordial && Year == 1 && s.CivId<2 ? (s.CivId == 0 ? Settings.BayAid : Settings.RidgeAid) : 0;
            accounts.Add(new(opening, climates[s.PlanetId][s.RegionId]) { Aid = received + projected + preset });
            var localSpace = spaces[s.PlanetId];
            localSpace[s.RegionId] = Math.Max(0, localSpace[s.RegionId] - s.Population);
        }

        // 同区的两支文明分摊同一片农地。先分产量，再看各自库存，不允许重复收割。
        foreach (var local in accounts.GroupBy(a => (a.PlanetId, a.RegionId)))
        {
            var farms = local.ToArray();
            int planet = local.Key.PlanetId;
            int patch=Patch(planet,local.Key.RegionId);
            Works[]? yards=ecological!=null?new Works[farms.Length]:null;
            var yields = Split(climates[planet][local.Key.RegionId].Harvest, farms.Select(a => a.Population).ToArray());
            for (int i = 0; i < farms.Length; i++)
            {
                farms[i].BaseShare = yields[i];
                var account=farms[i];
                account.Grown=ModifiedHarvest(account.CivId,yields[i]);
                if(HasService(account.CivId,account.RegionId,PathKind.Living))
                {
                    int bonus=HasService(account.CivId,account.RegionId,PathKind.Living,1)?12:
                        account.Weather.Temperature<10 || ecological!.CropPercent[patch]<85?18:3;
                    account.Grown+=account.Grown*bonus/100;
                }
                if(LegacyReplay){account.Harvest=account.Grown;continue;}
                if(ecological!=null)
                {
                    account.CropPercent=ecological.CropPercent[patch];
                    account.Seafood=ecological.Seafood[DistrictKey(account.CivId,account.RegionId)];
                }
                var work=Dispatch(account,preview,ref nextHire);
                if(Frontier)account.Plan=work;
                account.Harvest=work.Food+account.Seafood;
                if(yards!=null)yards[i]=work;
                if(preview==null)KeepSchedule(work);
            }
            if(ecological!=null && yards!=null)
            {
                var land=Landscape().Land[patch];
                Reserve(yards,0,land.Trees+ecological.Mature[patch]);
                Reserve(yards,2,land.Ore);
            }
            int localTotal = farms.Sum(a => a.Harvest);
            foreach (var account in farms)
            {
                account.Weather = account.Weather with { Harvest = localTotal };
                CalculateBalance(account);
            }
        }

        // 只按双方真实可用的口粮结算一次跨文明互助，再按最终缺口评估迁徙。
        var diplomacy = PlanDiplomacy(accounts, preview, settled);
        if(Frontier)
            for(int p=1;p<=3;p++)
                if(spaces[p]!=null)ReserveCamps(p,spaces[p]);
        foreach (var account in accounts)
            Decide(account, climates[account.PlanetId], spaces[account.PlanetId]);
        if(HasHazards)ProposeResettlement(accounts,climates,spaces);
        if(Frontier)ConsiderExpansion(accounts,spaces,preview);

        // 在任何落点入账前，冻结全部申请。来源始终按文明号、区域号排序。
        var requests = accounts.Where(a => a.Target >= 0).GroupBy(a => (a.PlanetId, a.Target)).ToArray();
        foreach (var group in requests)
        {
            var movers = group.ToArray();
            var awards = Allocate(spaces[group.Key.PlanetId][group.Key.Target], movers.Select(a => a.Request).ToArray());
            for (int i = 0; i < movers.Length; i++)
            {
                var origin = movers[i];
                if (awards[i] == 0)
                {
                    origin.Target = -1;
                    (origin.Choice, origin.Alternative) = (
                        origin.Alternative with { Reason = "接纳名额已分完，留守原地" },
                        origin.Choice with { Available = false, Reason = "按申请比例分配后没有剩余名额" });
                    continue;
                }
                origin.Outgoing = awards[i];
                if(Frontier && origin.Choice.Kind=="Pioneer")
                {
                    origin.Rations=Provisions(origin.Outgoing);
                    origin.Remaining-=origin.Rations;
                    if(origin.Remaining<0)throw new InvalidOperationException("拓荒口粮超过母城结余。");
                    continue;
                }
                var destination = accounts.Find(a => a.CivId == origin.CivId && a.RegionId == origin.Target);
                if (destination is null)
                {
                    destination = new Account(new(origin.CivId, origin.Target, 0, 0, 0)
                        { PlanetId = origin.PlanetId }, climates[origin.PlanetId][origin.Target])
                    {
                        Choice = Option("Arrive", "迁入定居", true, "年末迁入，下一年开始生产与消耗", 1, 0, 0, 0),
                        Alternative = Option("Stay", "原地留守", false, "新落点尚无期初居民", 0, 0, 0, 0)
                    };
                    accounts.Add(destination);
                }
                destination.Incoming += awards[i];
            }
        }

        if(Frontier)SettleCamps(accounts,climates,preview);
        var totals = new List<CivStatus>(Civilizations.Count);
        foreach (var civ in Civilizations)
        {
            var rows = accounts.Where(a => a.CivId == civ.Id).ToArray();
            int population = rows.Sum(a => a.FinalPopulation);
            if(Frontier)population+=rows.Where(a=>a.Choice.Kind=="Pioneer").Sum(a=>a.Outgoing);
            totals.Add(new(civ.Id, civ.Name, population, rows.Sum(a => a.Remaining),
                civ.Migrated + rows.Sum(a => a.Outgoing),
                civ.ShortageYears + (rows.Any(a => a.Shortage > 0) ? 1 : 0),
                rows.Count(a => a.FinalPopulation > 0), population > 0));
        }
        // 迁入相邻区域形成的新接触在年末登记，下一年才可互助。
        if (HasCouncil) diplomacy=ContactsAtClose(diplomacy,accounts,totals,preview,settled);
        else if (!totals.All(c => c.Alive))
            diplomacy = diplomacy with { State = new() };
        else if (!diplomacy.State.Contacted && HomePlanet(0) == HomePlanet(1))
        {
            var locations = accounts.Select(a => new Settlement(a.CivId, a.RegionId, a.FinalPopulation,
                a.Remaining, 0) { PlanetId = a.PlanetId }).ToArray();
            var contact = FirstContact(locations, SocialEpoch + Year * YearSeconds, Year);
            if (contact is not null)
                diplomacy = new(new(true, Year, contact.PlanetId, Cooperative: JointIntent(0)), contact);
        }
        var result=DescribeYear(accounts, totals.AsReadOnly(), preview, settled, diplomacy);
        if(settled && diplomacy.Treaties!=null){_relations=diplomacy.Treaties;_nextEmployeeId=nextHire;}
        if(Frontier && settled)CommitExpansion(accounts,result.EndSeconds);
        return result;
    }

    private void CalculateBalance(Account a)
    {
        a.Births = a.Deaths = 0;
        a.Demand = (a.Population + 9) / 10;
        int net = a.Harvest + a.Aid + a.FoodReceived - a.Demand;
        a.Used = Math.Clamp(-net, 0, a.Start.Stock);
        a.Remaining = Math.Max(0, a.Start.Stock + net) - a.FoodSent;
        a.Shortage = Math.Max(0, -net - a.Used);
        if (!Settings.NaturalPopulation) return;
        if (a.Shortage == 0) a.Births = (a.Population + 50) / 100;
        else if (a.Start.HungryYears >= 1)
            // 按 5% 四舍五入。白湾实验保留 9 人下限，原初另按长期绝收规则判断弃置。
            a.Deaths = (a.Population + 10) / 20;
        if(HasFamilies)Demography(a);
        if (ShouldAbandon(a.Start, a.Shortage, a.Harvest)) a.Deaths = a.Population;
    }

    private static DecisionOption Option(string kind, string name, bool available, string reason,
        double survival, double preference, double experience, double cost)
    {
        double score = 10 + 50 * survival + 25 * preference + 15 * experience - 10 * cost;
        return new(kind, name, Math.Clamp(score, 0, 100), available, reason,
            survival, preference, experience, cost);
    }

    private void Decide(Account a, Climate[] climates, int[] spaces)
    {
        // 通过门槛后申请迁出期初人口的 30%，评分时生存改善幅度不超过缺口比例。
        // 入选目标要求宜居、没有寒潮且有空位，先看可供养人数，其次看当年收成和区域号。
        var candidates = Regions(a.PlanetId)[a.RegionId].Neighbors
            .Where(i => climates[i].Habitable && !climates[i].Cold && spaces[i] > 0 &&
                (!Frontier || _trails[a.CivId]?.Crew.Target!=i))
            .OrderByDescending(i => Math.Min(spaces[i], climates[i].Harvest * 10))
            .ThenByDescending(i => climates[i].Harvest).ThenBy(i => i);
        int target = candidates.FirstOrDefault(-1);
        int count = Math.Min(a.Population - a.Deaths, a.Population * 3 / 10);
        int places = target < 0 ? 0 : Math.Min(count, spaces[target]);
        double preference = MigrationPreference(a.CivId);
        double security = 1 - (double)a.Shortage / a.Demand;
        double relief = Math.Min(1, security + (double)places / a.Population);
        // 无经验时两项各 0.5。连续缺粮后倾向尝试离开，迁徙执行成本暂定 0.4。
        double experience = a.Start.HungryYears > 0 ? .75 : .5;
        string reason = a.Shortage * 5 < a.Demand ? "缺口未达到需求的 20%"
            : count == 0 ? "按期初人口的 30% 计算，迁出名额不足 1 人"
            : target < 0 ? "邻区无可接纳人口的安全宜居地"
            : $"缺口达到需求的 20%，{Regions(a.PlanetId)[target].Name}可接纳 {spaces[target]} 人";
        var move = Option("Migrate", "迁往邻区", a.Shortage * 5 >= a.Demand && places > 0,
            reason, relief, preference, experience, .4);
        var hold = Option(a.Used > 0 ? "Open" : "Stay", a.Used > 0 ? "开仓留守" : "原地留守", true,
            a.Shortage > 0 ? $"口粮仍缺 {a.Shortage}，留守能避免迁徙成本" :
            a.Used > 0 ? $"开仓 {a.Used} 后足以维持全年" : "当年收入足以维持全年",
            security, 1 - preference, 1 - experience, 0);
        bool tied = Math.Abs(move.Score - hold.Score) < 1e-10;
        bool leave = move.Available && (tied ? a.Start.LastAction == "Migrate" : move.Score > hold.Score);
        string losingReason = tied
            ? (a.Start.LastAction is "Migrate" or "Stay" or "Open" ? "同分，沿用上年方案" : "同分，留守编号优先")
            : "综合评分较低";
        if (leave)
        {
            a.Target = target;
            a.Request = count;
            a.Choice = move;
            a.Alternative = hold with { Reason = $"留守仍缺 {a.Shortage} 粮，{losingReason}" };
        }
        else
        {
            a.Choice = hold;
            a.Alternative = move.Available ? move with { Reason = $"需要承担迁徙成本，{losingReason}" } : move;
        }
    }

    /// <summary>请求按固定编号排列。名额不足时按请求比例取整，余数依次分给非零申请。</summary>
    public static int[] Allocate(int capacity, params int[] requests)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        ArgumentNullException.ThrowIfNull(requests);
        if (requests.Any(r => r < 0)) throw new ArgumentOutOfRangeException(nameof(requests));
        if (requests.Sum(r => (long)r) <= capacity) return (int[])requests.Clone();
        return Split(capacity, requests);
    }

    private static int[] Split(int amount, int[] weights)
    {
        if (weights.Length == 1) return [amount];
        long total = weights.Sum(w => (long)w);
        var allocation = new int[weights.Length];
        int remaining = amount;
        for (int i = 0; i < weights.Length; i++)
        {
            allocation[i] = (int)((long)amount * weights[i] / total);
            remaining -= allocation[i];
        }
        for (int i = 0; remaining > 0; i++)
        {
            if (weights[i] == 0) continue;
            allocation[i]++;
            remaining--;
        }
        return allocation;
    }
}
