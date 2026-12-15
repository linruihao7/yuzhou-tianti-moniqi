using static System.FormattableString;

namespace Cosmos.Core;

public sealed partial class World
{
    private WorldEvent? _natural, _light;
    private readonly WorldEvent?[] _orbits = new WorldEvent?[4];

    private YearReport DescribeYear(List<Account> accounts, IReadOnlyList<CivStatus> totals,
        Preview? preview, bool settled, DiplomacyPlan diplomacy)
    {
        var events = new List<HistoryEvent>();
        var rows = new List<SettlementReport>(accounts.Count);
        long Add(int civ, int region, string kind, string text, double before, double after,
            long[]? causes = null, long[]? influences = null, long? source = null,
            int planetId = -1, int pattern = -1)
        {
            if (planetId == -1) planetId = HomePlanet(civ);
            long id = _nextHistory + events.Count;
            events.Add(new HistoryEvent(id, Year, civ, region, kind, text,
                Array.AsReadOnly(causes ?? []), Array.AsReadOnly(influences ?? []))
                { OldValue = before, Value = after, SourceEventId = source, PlanetId = planetId, Pattern = pattern,
                    CivName = civ < 0 ? "" : Civilizations[civ].Name });
            return id;
        }

        // 每年独立保存当年仍有效的输入，不把同一条旧指令重新计为一次干涉。
        // 来源指回原天象记录。其他行星的调轨不能作为岬海的成因。
        var inputs = new List<(long Id, int Target)>(4);
        if (accounts.Count > 0)
        {
            void Track(string kind, string name, WorldEvent? entry, int target)
            {
                bool changed = preview?.Kind == kind && preview.TargetId == target && preview.Value != preview.OldValue;
                if (!changed && entry is null) return;
                double oldValue = changed ? preview!.OldValue : entry!.OldValue;
                double value = changed ? preview!.Value : entry!.Value;
                var text = changed ? Invariant($"预览 · {name} {oldValue:0.00} → {value:0.00}")
                    : entry!.Text;
                long id = Add(-1, -1, kind, text, oldValue, value, source: changed ? null : entry!.Id,
                    planetId: Math.Max(0, target));
                inputs.Add((id, target));
            }
            Track("Natural", "自然系数", _natural, -1);
            foreach (int planet in accounts.Select(a => a.PlanetId).Distinct().Order())
                Track("Orbit", "轨道半径", _orbits[planet], planet);
            Track("Light", "基础光度", _light, 0);
        }

        // 赠粮、道路与目击分列，不能把封路计为新的异常目击或赠粮。
        var gifts = new Dictionary<(int Civ, int Place), List<long>>();
        void Include(WorldEvent entry, bool pending)
        {
            long? source = pending ? null : entry.Id;
            string message = pending ? $"预览 · {entry.Text}" : entry.Text;
            if (entry.Kind is "Road" or "Guard" or "Rain" or "Port" or "Influence")
            {
                Add(entry.CivId, entry.RegionId, entry.Kind, message, entry.OldValue, entry.Value,
                    source: source, planetId: entry.TargetId);
                return;
            }
            if (entry.Kind == "Aid")
            {
                var key = (entry.CivId, entry.RegionId);
                if (!gifts.TryGetValue(key, out var ids)) gifts[key] = ids = [];
                ids.Add(Add(entry.CivId, entry.RegionId, "Aid", message, 0, entry.Amount, source: source));
                return;
            }
            long signal = Add(-1, entry.RegionId, "Signal", message, entry.OldValue, entry.Value,
                source: source, planetId: entry.TargetId, pattern: entry.Pattern);
            foreach (var memory in entry.Observations)
                Add(memory.CivId, memory.RegionId, memory.Anomaly ? "Anomaly" : "Witness", memory.Text,
                    memory.PreviousYear, memory.Year, [signal], planetId: memory.PlanetId, pattern: memory.Pattern);
        }
        foreach (var entry in _surfaceActions) Include(entry, false);
        if(HasOrbital && _weatherHistory.Count>0)
        {
            long jan=SocialEpoch+(Year-1)*YearSeconds;
            foreach(var e in _weatherHistory)
                if(e.At>=jan && e.At<=Seconds)
                    Add(e.Issuer,e.Port.Region,"WeatherSatellite",$"气象星 {e.Batch} · "+e.Text,0,0,planetId:e.Port.Planet);
        }
        if(HasPassage && _logbook.Count>0)
        {
            long jan=SocialEpoch+(Year-1)*YearSeconds;
            int n=_logbook.Count;
            while(n>0 && _logbook[n-1].At>=jan)n--;
            for(;n<_logbook.Count;n++)
            {
                var e=_logbook[n];
                if(e.At>Seconds || e.AtPlace.System!=SystemNumber ||
                    e.Stage is not (FlightStage.Building or FlightStage.Ascent or FlightStage.Docked or FlightStage.Camp or FlightStage.Received))continue;
                var task=Mission(e.Task)!;
                int civ=ResolvePort(e.AtPlace)?.CivId??task.Leader;
                Add(civ,e.AtPlace.Region,"Voyage",task.CallSign+" · "+e.Text,0,e.People,planetId:e.AtPlace.Planet);
            }
        }
        if(HasHazards)
        {
            long jan=SocialEpoch+(Year-1)*YearSeconds;
            int i=_impacts.Count;
            while(i>0 && _impacts[i-1].At>=jan)i--;
            for(;i<_impacts.Count;i++)
            {
                var hit=_impacts[i];
                if(hit.What is not ("洪水" or "山火" or "防线失守" or "安置" or "口粮到营" or "消退" or "申请迁址" or "复建" or "恢复生活"))continue;
                if(TradePlace(hit.Place) is not {} town)continue;
                string area=Regions(town.PlanetId)[town.RegionId].Name;
                Add(town.CivId,town.RegionId,"Disaster",$"{area} · {hit.What} · {hit.Reason}",0,
                    hit.What=="口粮到营"?hit.Goods:hit.People,planetId:town.PlanetId);
            }
        }
        if (preview is { IsSignal: true } or { IsAid: true } or { IsRoad: true } or {Kind:"Rain" or "Guard" or "Port"}) Include(SurfaceEvent(preview), true);
        if (!Primordial && Year == 1)
        {
            foreach (var a in accounts.Where(a => a.Population > 0))
            {
                int preset = a.CivId switch {0=>Settings.BayAid,1=>Settings.RidgeAid,_=>0};
                if (preset == 0) continue;
                var key = (a.CivId, a.RegionId);
                if (!gifts.TryGetValue(key, out var ids)) gifts[key] = ids = [];
                string name = Regions(a.PlanetId)[a.RegionId].Name;
                ids.Add(Add(a.CivId, a.RegionId, "Aid", $"{name} · 首年援粮 {preset}", 0, preset));
            }
        }

        // 两侧分别记账，收粮引用送粮。玩家赠粮和跨文明互助的来源不会混记。
        DiplomacyEvent[] exchanges = diplomacy.Exchanges ?? (diplomacy.Entry is {} one ? [one] : []);
        var running=new Dictionary<(int,int),int>();
        foreach(var x in exchanges)
        {
            if(x.Kind!="Food")continue;
            var key=(x.FromCivId,x.FromRegionId);
            running[key]=running.GetValueOrDefault(key)+x.Amount;
        }
        for(int i=0;i<exchanges.Length;i++)
        {
            var exchange=exchanges[i];
            long source;
            if (exchange.Kind == "Food")
            {
                int from = exchange.FromCivId, to = exchange.ToCivId;
                int origin = exchange.FromRegionId, target = exchange.ToRegionId;
                var donor = accounts.Single(a => a.CivId == from && a.RegionId == origin);
                var receiver = accounts.Single(a => a.CivId == to && a.RegionId == target);
                if (!gifts.TryGetValue((from, origin), out var debits)) gifts[(from, origin)] = debits = [];
                if (!gifts.TryGetValue((to, target), out var credits)) gifts[(to, target)] = credits = [];
                int stockBefore=donor.Remaining+running[(from,origin)];
                running[(from,origin)]-=exchange.Amount;
                long sent = Add(from, origin, "FoodSent",
                    $"{exchange.FromName}{(settled ? "送出" : "拟送出")} {exchange.Amount} 粮，保留安全口粮 {exchange.Reserve}",
                    stockBefore, stockBefore-exchange.Amount, influences: debits.ToArray());
                source = Add(to, target, "FoodReceived",
                    $"{exchange.ToName}{(settled ? "收到" : "将收到")} {exchange.Amount} 粮，缺口 {exchange.Requested} → {receiver.Shortage}",
                    exchange.Requested, receiver.Shortage, [sent]);
                debits.Add(sent);
                credits.Add(source);
            }
            else
                source = Add(exchange.ToCivId, exchange.ToRegionId, exchange.Kind, exchange.Text,
                    exchange.TrustBefore, exchange.TrustAfter);
            exchanges[i] = exchange with { SourceEventId = source };
        }

        foreach (var a in accounts.Where(a => a.Population > 0))
        {
            var names = Regions(a.PlanetId);
            int civ = a.CivId, place = a.RegionId;
            var region = names[place];
            string name = region.Name;
            var old = _reports.LastOrDefault()?.Rows.FirstOrDefault(r =>
                r.CivId == civ && r.PlanetId == a.PlanetId && r.RegionId == place);
            var weather = a.Weather;
            double previous = old?.Climate.Temperature ??
                (Primordial || Settings.Interstellar ? weather.Temperature : 15 + _bodies[a.PlanetId].Atmosphere + region.Offset);
            bool wasCold = old?.Climate.Cold ?? false;
            string condition = weather.Cold ? (wasCold ? "寒潮持续" : "进入寒潮") :
                wasCold ? "寒潮解除" : "气候记录";
            long climate = Add(civ, place, weather.Cold ? "Cold" : wasCold ? "Thaw" : "Climate",
                Invariant($"{name}{condition} · 受光 {weather.Flux:0.000}，温标 {previous:0.00} → {weather.Temperature:0.00}"),
                previous, weather.Temperature, influences: inputs.Where(i => i.Target <= 0 || i.Target == a.PlanetId)
                    .Select(i => i.Id).ToArray());
            // 只在应收粮确有缺口且农庄路线仍封闭时列为共同影响。跨年引用
            // 原指令，不新增世界操作。同一年度的封路直接指向已有的年报行。
            long[]? transport = null;
            int farmed=a.Harvest-a.Seafood;
            if (a.Grown > farmed && ClosureAt(civ, place, 1, Seconds) is { } closure)
            {
                long road = events.FirstOrDefault(e => e.SourceEventId == closure.Id)?.Id ??
                    Add(civ, place, "Road", $"{name} · 农庄道路仍封闭", 1, 1,
                        source: closure.Id, planetId: a.PlanetId);
                transport = [road];
            }
            long harvest = Add(civ, place, "Harvest",
                Invariant($"{name}收成 {a.Harvest} · 产能 {region.Capacity}，适温 {weather.Comfort:0.000}，水分 {region.Water:0.00}") +
                (weather.Harvest != a.Harvest ? $"，按人口分摊区域总收成 {weather.Harvest}" : "") +
                (a.BaseShare > a.Grown ? $"，晾晒损耗 {a.BaseShare - a.Grown}" :
                 a.BaseShare < a.Grown ? $"，灌溉增收 {a.Grown - a.BaseShare}" : "") +
                (a.CropPercent<100 ? $"，水草条件保留 {a.CropPercent}% 产能" : "") +
                (a.Grown > farmed ? $"，应收 {a.Grown}，未送达 {a.Grown - farmed}" : "") +
                (a.Seafood>0 ? $"，其中靠岸渔获 {a.Seafood} 份" : ""),
                old?.Harvest ?? region.Capacity, a.Harvest, [climate], transport);
            var foodInputs = new List<long> { harvest };
            if (gifts.TryGetValue((civ, place), out var donations)) foodInputs.AddRange(donations);
            bool hungry = a.Shortage > 0;
            string balance = hungry ? $"缺粮 {a.Shortage}" : $"余粮 {a.Remaining}";
            long food = Add(civ, place, hungry ? "Shortage" : "Balance",
                $"{name} · 期初 {a.Start.Stock}、收成 {a.Harvest}、援粮 {a.Aid}" +
                (a.FoodSent > 0 ? $"、送出 {a.FoodSent}" : a.FoodReceived > 0 ? $"、互助收到 {a.FoodReceived}" : "") +
                (a.Rations>0?$"、拓荒领粮 {a.Rations}":"")+
                (a.CampIn is {} arrived?$"、队伍带回 {arrived.Crew.Food} 粮":"")+
                $"、需求 {a.Demand}，开仓 {a.Used}，{balance}",
                hungry ? 0 : a.Start.Stock, hungry ? a.Shortage : a.Remaining,
                foodInputs.ToArray());
            string decision = a.Choice.Kind switch
            {
                "Migrate" => settled ? $"{name}有 {a.Outgoing} 人迁往{names[a.Target].Name}"
                    : $"{name}议会批准 {a.Outgoing} 人迁往{names[a.Target].Name}",
                "Pioneer" => $"{name}{(settled?"已":"拟")}派 {a.Outgoing} 人前往{names[a.Target].Name}，携粮 {a.Rations}，途中暂不在两地任职",
                "Open" => $"{name}{(settled ? "已" : "拟")}开仓 {a.Used} 粮，留守原地",
                _ => $"{name}{(settled ? "居民留守" : "决定留守")}"
            };
            long action = Add(civ, place, a.Choice.Kind, decision, 0,
                a.Outgoing > 0 ? a.Outgoing : a.Used, [food]);
            rows.Add(a.ToRow(action));
        }

        // 所有来源都已有事件号，落点记录可以完整引用多条迁徙。
        foreach (var a in accounts.Where(a => a.Incoming > 0))
        {
            var names = Regions(a.PlanetId);
            var origins = rows.Where(r => r.CivId == a.CivId && r.TargetId == a.RegionId && r.Choice.Kind!="Pioneer")
                .Select(r => r.EventId).ToArray();
            string text = $"{names[a.RegionId].Name}{(settled ? "接纳" : "将接纳")}{totals[a.CivId].Name} {a.Incoming} 人";
            if(a.CampIn is {} trip)
                text+=$"，含拓荒队 {trip.Crew.Id} 的 {trip.Crew.People} 人与 {trip.Crew.Food} 份余粮";
            long arrive = Add(a.CivId, a.RegionId, "Arrive", text, 0, a.Incoming, origins);
            if (a.Population == 0) rows.Add(a.ToRow(arrive));
        }
        foreach (var civ in totals.Where(c => !c.Alive && Civilizations[c.Id].Alive))
        {
            var losses = rows.Where(r => r.CivId == civ.Id).ToArray();
            Add(civ.Id, losses[0].RegionId, "Extinct", $"{civ.Name}最后一处聚落{(settled ? "已" : "将")}消失",
                Civilizations[civ.Id].Population, 0, losses.Select(r => r.EventId).ToArray());
        }
        rows.Sort((a, b) => a.CivId != b.CivId ? a.CivId.CompareTo(b.CivId) : a.RegionId.CompareTo(b.RegionId));
        return new(Year, rows.AsReadOnly(), events.AsReadOnly(), totals)
        {
            EndSeconds = Geological ? -1 : SocialEpoch + Year * YearSeconds,
            Relations = diplomacy.State, Diplomacy = Array.AsReadOnly(exchanges)
        };
    }
}
