using System.Security.Cryptography;

namespace Cosmos.Core;

public sealed partial class World
{
    private byte[] _developmentHash = new byte[32];

    // 只在真实年末调用。先按期初技术逐聚落入账，再按文明投入唯一的在研项目。
    private void CommitDevelopment(YearReport report)
    {
        long seconds = report.EndSeconds;
        // 项目年初冻结。年末才完成的轨道工程不能在同一年兼做建站决策。
        bool[] ready=Developments.Select(d=>d.OrbitalEngineering).ToArray();
        foreach (var civ in report.Civilizations)
        {
            var locations = report.Rows.Where(r => r.CivId == civ.Id).OrderBy(r => r.RegionId).ToArray();
            if (locations.Length == 0) continue;
            var state = Development(civ.Id);
            int materials = state.Materials;
            long RecordChange(SettlementReport row, string kind, string text,
                int produced = 0, int spent = 0, int? progress = null, DiplomacyEvent? exchange = null)
            {
                int before = materials;
                if(HasTrade && spent>0)TakeSupplies(civ.Id,Place(civ.Id,row.RegionId)?.Id??0,spent,
                    kind=="Equip"?"拓荒领用":"科技投入",seconds);
                if(HasTrade && kind=="Salvage" && produced>0)
                    MoveGoods(_places.Last(p=>p.CivId==civ.Id && p.RegionId==row.RegionId).Id,Goods.Tools,produced,"拓荒余料",at:seconds);
                materials = checked(before + produced - spent);
                var entry = new DevelopmentEvent(_developmentHistory.Count + 1L, seconds, report.Year,
                    civ.Id, row.PlanetId, row.RegionId, kind, text, state.ProjectId,
                    before, produced, spent, materials, state.Progress, progress ?? state.Progress, row.EventId)
                    { CivName = civ.Name, Knowledge = exchange?.Amount ?? 0, DiplomacyEventId = exchange?.Id };
                _developmentHistory.Add(entry);
                RememberDevelopment(entry);
                return entry.Id;
            }

            foreach (var row in locations)
            {
                var place = Regions(row.PlanetId)[row.RegionId].Name;
                if(HasTrade)RegisterHarvest(row,seconds);
                if (row.Population == 0 && row.FinalPopulation > 0)
                {
                    RecordChange(row, "Expand", $"{civ.Name}接纳 {row.Incoming} 人在{place}定居，次年开始生产");
                    continue;
                }
                if (row.Population > 0 && row.FinalPopulation == 0)
                {
                    string reason = row.Deaths == row.Population
                        ? $"连续十年绝收断粮，末户 {row.Deaths} 人消亡" : "居民全部迁出";
                    long eventId = RecordChange(row, "Ruin",
                        $"{civ.Name} · {place}{reason}，留下遗址。最后的选择为{row.Choice.Name}");
                    _ruins.Add(new(civ.Id, row.PlanetId, row.RegionId, report.Year, seconds, eventId, place)
                        { CivName = civ.Name });
                    continue;
                }
                // 旧库存和援粮能用于维生，但不算本地生产盈余。新工坊的增产从下一年生效。
                int produced = LegacyReplay ? LocalSupply.Production(row.Harvest,row.Demand,state.Workshop) :
                    _currentWork[DistrictKey(row.CivId,row.RegionId)].Material;
                if (produced == 0) continue;
                if(HasTrade)
                {
                    var actual=_currentWork[DistrictKey(row.CivId,row.RegionId)];
                    RecordChange(row,"Receipt",$"{place}入库 {actual.Received(0)} 木材、{actual.Received(2)} 矿石，待加工");
                    continue;
                }
                RecordChange(row, "Material",
                    $"{place}收 {row.Harvest} 粮，需 {row.Demand}，产出 {produced} 材料，"
                    + $"库存 {materials} → {materials + produced}", produced: produced);
            }

            bool pioneering=Frontier && _equipped[civ.Id]>0;
            if(pioneering)
            {
                var source=locations.Single(r=>r.Choice.Kind=="Pioneer");
                int tools=_equipped[civ.Id];
                RecordChange(source,"Equip",$"{civ.Name}为拓荒队领取 {tools} 份材料制作工具，本年暂停其他工程",spent:tools);
                ready[civ.Id]=false;
            }
            if(Frontier && _refunded[civ.Id]>0)
                RecordChange(locations.Single(r=>r.RegionId==_refundAt[civ.Id]),"Salvage",
                    $"折返队伍交回 {_refunded[civ.Id]} 份工具",produced:_refunded[civ.Id]);
            bool hungry = locations.Any(r => r.Shortage > 0);
            if(HasPaths && hungry)
                hungry=!locations.Any(r=>r.Population>=100 && r.Shortage==0 && r.Remaining>0 &&
                    _currentWork.TryGetValue(DistrictKey(civ.Id,r.RegionId),out var site) &&
                    site.Food>0 && (!state.Workshop || site.Power>0));
            bool surplus = !hungry && locations.Sum(r => r.Harvest - r.Demand) > 0;
            state = state with
            {
                Materials = materials, SurplusYears = surplus ? state.SurplusYears + 1 : 0,
                FedYears = hungry || !civ.Alive ? 0 : state.FedYears + 1
            };
            if (civ.Alive && !state.OrbitalEngineering && !pioneering)
            {
                // 人口变化来自本次生存结算。新生人口下一年才贡献劳力，饥荒时整条队列暂停。
                var primary = locations.Where(r => r.Population > 0)
                    .OrderByDescending(r => r.Population).ThenBy(r => r.RegionId).First();
                int openingPopulation = locations.Sum(r => r.Population);
                state = DescribeDevelopment(state, openingPopulation, hungry);
                if(!LegacyReplay)
                    state=ResearchStaff(state,locations.Where(r=>r.Population>0)
                        .Select(row=>_currentWork[DistrictKey(row.CivId,row.RegionId)]));
                bool qualified = state.ProjectId >= WorkshopProject || state.Progress > 0 || state.SurplusYears >= 3;
                int contribution=HasPaths?Practice(state,locations):state.Labor;
                if(HasPaths && !hungry && contribution==0 && !FrozenEra(civ.Id))
                    state=state with {Missing=PracticeReason(civ.Id)};
                if(HasPaths && (contribution==0 || FrozenEra(civ.Id)))qualified=false;
                if (!hungry && qualified && materials >= state.MaterialCost && state.Labor > 0)
                {
                    var exchange = report.Diplomacy.FirstOrDefault(e => e.Kind == "Knowledge" &&
                        e.ToCivId == civ.Id && e.ProjectId == state.ProjectId);
                    int points = Math.Min(10, contribution + (exchange?.Amount ?? 0));
                    int progress = Math.Min(state.Required, state.Progress + points);
                    string title = $"{civ.Name} · {state.Project}";
                    string help = exchange == null ? "" : $"，含交流 {exchange.Amount} 点";
                    if (progress < state.Required)
                    {
                        RecordChange(primary, "Research",
                            $"{title}投入 {progress - state.Progress} 点{help}，进度 {progress}/{state.Required}",
                            progress: progress, exchange: exchange);
                        state = state with { Progress = progress };
                    }
                    else
                    {
                        long completion = RecordChange(primary, "Complete",
                            $"{title}完成 {progress}/{state.Required}{help}，耗材 {state.MaterialCost}，"
                            + $"余 {materials - state.MaterialCost}。{state.Next}",
                            spent: state.MaterialCost, progress: progress, exchange: exchange);
                        bool astronomy = state.ProjectId == AstronomyProject;
                        state = state with
                        {
                            ProjectId = HasPaths ? state.ProjectId switch
                            {
                                StorageProject or IrrigationProject=>MarketProject,
                                MarketProject=>GuildProject,GuildProject=>WorkshopProject,_=>state.ProjectId
                            } : state.ProjectId,
                            Storage = state.Storage || state.ProjectId == StorageProject,
                            Irrigation = state.Irrigation || state.ProjectId == IrrigationProject,
                            Workshop = state.Workshop || state.ProjectId == WorkshopProject,
                            Observatory = state.Observatory || astronomy,
                            ObservatoryYear = astronomy ? report.Year : state.ObservatoryYear,
                            ObservatoryRegion = astronomy ? primary.RegionId : state.ObservatoryRegion,
                            Communication = state.Communication || state.ProjectId == CommunicationProject,
                            OrbitalEngineering = state.OrbitalEngineering || state.ProjectId == EngineeringProject,
                            Materials = materials, Progress = 0
                        };
                        if (astronomy) OpenObservatory(report, primary, completion);
                    }
                }
                else if (state.Progress > 0 || hungry && qualified)
                {
                    RecordChange(primary, "Pause",
                        $"{civ.Name} · {state.Project}保留 {state.Progress}/{state.Required} 点，{state.Missing}");
                }
            }
            int citizens=Frontier?locations.Sum(r=>r.FinalPopulation):civ.Population;
            _developments[civ.Id] = DescribeDevelopment(state, citizens, hungry);
            if(HasPaths && FrozenEra(civ.Id))ready[civ.Id]=false;
        }
        SurveySky(report);
        CommitOrbit(report, ready);
        CommitSky(report);
    }

    // 增量摘要保留位置、顺序、来源和每笔材料收支。每次年结无须重扫整段发展史。
    private void RememberDevelopment(DevelopmentEvent e)
    {
        using var buffer = new MemoryStream(256);
        using var w = new BinaryWriter(buffer);
        w.Write(_developmentHash);
        w.Write(e.Id);
        w.Write(e.Seconds);
        w.Write(e.Year);
        w.Write(e.CivId);
        w.Write(e.CivName);
        w.Write(e.PlanetId);
        w.Write(e.RegionId);
        w.Write(e.Kind);
        w.Write(e.ProjectId);
        w.Write(e.MaterialsBefore);
        w.Write(e.Produced);
        w.Write(e.Spent);
        w.Write(e.MaterialsAfter);
        w.Write(e.OldProgress);
        w.Write(e.Progress);
        w.Write(e.SourceEventId ?? 0);
        w.Write(e.DiplomacyEventId ?? 0);
        w.Write(e.Knowledge);
        _developmentHash = SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    private void WriteDevelopment(BinaryWriter w)
    {
        w.Write(_developmentHash);
        w.Write(_developmentHistory.Count);
        w.Write(_ruins.Count);
        foreach (var state in _developments)
        {
            w.Write(state.CivId);
            w.Write(state.Stage);
            w.Write(state.ProjectId);
            w.Write(state.Progress);
            w.Write(state.Required);
            w.Write(state.Materials);
            w.Write(state.MaterialCost);
            w.Write(state.SurplusYears);
            w.Write(state.Labor);
            w.Write(state.Storage);
            w.Write(state.Irrigation);
            w.Write(state.Workshop);
            w.Write(state.Observatory);
            w.Write(state.ObservatoryYear);
            w.Write(state.ObservatoryRegion);
            w.Write(state.Communication);
            w.Write(state.OrbitalEngineering);
            w.Write(state.FedYears);
            w.Write(state.CanInspire);
        }
    }
}
