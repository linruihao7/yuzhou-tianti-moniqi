using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private void DrawRelay(float x, float y)
    {
        DrawRect(new(x, y + 34, 4, 41), Aqua);
        Words("互助与航天", x + 20, y + 54, 25, White);
        Rule(x, y + 94, x + 1140);
        DrawRect(new(x, y + 107, 556, 473), Panel);
        DrawRect(new(x + 573, y + 107, 567, 473), Panel);
        DrawRect(new(x, y + 107, 556, 3), _relayTab == 2 ? Gold : Aqua);
        float a = x + 25, edge = x + 531;
        if (_relayTab == 0) DrawTreaty(a, edge, y);
        else if (_relayTab == 1) DrawObservatory(a, edge, y);
        else DrawConstruction(a, edge, y);

        var entries = Ledger();
        string title = _relayTab switch { 0 => "往来记录", 1 => "观测档案", _ => "出资与维护记录" };
        Words(title, x + 595, y + 140, 19, White);
        Words($"共 {entries.Length} 条    ·    点击追溯", x + 797, y + 140, 14, Faint);
        if (entries.Length > LedgerPageSize)
            Words($"{_ledgerPage + 1}/{(entries.Length + LedgerPageSize - 1) / LedgerPageSize}", x + 1074, y + 137, 14, Aqua, true);
        if (entries.Length == 0)
        {
            string hint = _relayTab switch
            {
                0 => "尚未建立接触。两个文明在同一颗行星上相邻定居后，可以请求援粮或交流知识。",
                1 => "观测台建成后，常规天文记录会出现在这里。当地居民目击过的光序也可能进入长期档案。",
                _ when Project.Visible => "这座站在开局前已投入运转。结算一年后可以核对维护记录。",
                _ => "议会尚未批准工程。完成观测台、通信和轨道工程研究，连续两年没有饥荒后，文明才会评估建站。"
            };
            Wrap(hint, x + 626, y + 322, 460, 17, Faint, 5);
        }
        Words($"已结算 {_world.Reports.Count} 年", x + 497, y + 630, 16, Faint, true);
        string explanation = _relayTab switch
        {
            0 => "每对文明每年最多一次互助。先留足本地下一年的口粮，再考虑援助。信任范围为 −100 至 100。",
            1 => "常规天文研究即可建站。观测台只收录真实目击，档案长期保留，跨年重复的光序可触发复测。",
            _ when _world.HasPaths => "立项储备独建 20、合建各 10。按供电、科研交货和运力每年最多装配 3，年末结算。满 100 后下次年结入轨，每年维护 2。",
            _ => "每年最多投入 20 材料。投入满 100 后，下次年结激活。每年维护需 2 材料，连续两年欠付转为离线。"
        };
        Words(_relayNote.Length == 0 ? explanation : _relayNote, x, y + 686, 15, _relayNote.Length == 0 ? Faint : Aqua);
    }

    private void DrawTreaty(float a, float edge, float y)
    {
        var r = _world.Relations;
        var recent = _world.DiplomacyHistory.LastOrDefault();
        Words(r.Contacted ? $"{NameOf(0)}   与   {NameOf(1)}" : "尚未接触", a, y + 146, 22, White);
        Words(r.Cooperative ? "有合作意愿" : r.Contacted ? "已接触" : "等待相遇", edge, y + 146, 15, Aqua, true);
        Words("互助信任", a, y + 201, 16, Faint);
        Words($"{r.Trust:+0;-0;0}", edge, y + 197, 29, r.Trust < 0 ? Rose : Aqua, true);
        float mid = (a + edge) / 2, line = y + 237;
        DrawLine(new(a, line), new(edge, line), Line, 6);
        float point = mid + r.Trust * 2.53f;
        DrawLine(new(mid, line), new(point, line), r.Trust < 0 ? Rose : Aqua, 6);
        for (int n = -4; n <= 4; n++)
        {
            float fx = mid + 63.25f * n;
            DrawLine(new(fx, line - 6), new(fx, line + 6), n == 0 ? White : Faint);
        }
        DrawCircle(new(point, line), 6, Gold, true, -1, true);
        Words("−100", a, y + 261, 13, Faint);
        Words("履约 +10    /    违约 −15", a + 168, y + 261, 14, Faint);
        Words("+100", edge, y + 261, 13, Faint, true);
        for (int i = 0; i < 2; i++)
        {
            float p = a + i * 263;
            var civ = _world.Civilizations[i];
            DrawRect(new(p, y + 290, 243, 103), Ink);
            var outgoing = _world.DiplomacyHistory.Where(e => e.Kind == "Food" && e.FromCivId == i).Sum(e => e.Amount);
            Words(civ.Name, p + 14, y + 314, 16, i == 0 ? Gold : Blue);
            Words($"{civ.Stock:N0} 粮", p + 228, y + 314, 16, White, true);
            Words($"累计送出 {outgoing}    收到 {r.FoodTotal - outgoing}", p + 14, y + 350, 14, White);
            Words($"材料 { _world.Development(i).Materials:N0}    ·    居民 {civ.Population:N0}", p + 14, y + 376, 13, Faint);
        }
        Words($"知识交流累计 {r.KnowledgeTotal} 点", a, y + 424, 15, Aqua);
        Words($"援粮累计 {r.FoodTotal} 粮", edge, y + 424, 15, Gold, true);
        Rule(a, y + 451, edge);
        string next = r.PledgedAmount > 0 ? $"第 {r.PledgeYear} 年若仍有缺口，{NameOf(r.PledgedBy)}承诺再送最多 {r.PledgedAmount} 粮。" : "当前没有待履行的援粮约定。";
        Wrap(recent?.Text ?? "两个文明需要在同一颗行星上相邻定居。", a, y + 482, 505, 15, White, 2);
        Wrap(next, a, y + 539, 505, 14, Faint, 2);
    }

    private void DrawObservatory(float a, float edge, float y)
    {
        var d = _world.Development(_relayCiv);
        var records = _world.ObservationLog.Where(e => e.PlanetId == LaunchPlanet && e.CivId == _relayCiv).ToArray();
        var active = records.LastOrDefault(e => e.Kind == "Verify" && e.DueYear > _world.Reports.Count);
        Words($"{NameOf(_relayCiv)}  /  {_world.Bodies[LaunchPlanet].Name}", a, y + 146, 22, White);
        Words(d.Observatory ? "观测台已运转" : "等待观测台", edge, y + 146, 15, d.Observatory ? Aqua : Faint, true);
        string[] names = ["工坊", "天文", "通信", "轨道工程"];
        bool[] done = [d.Workshop, d.Observatory, d.Communication, d.OrbitalEngineering];
        for (int i = 0; i < names.Length; i++)
        {
            var p = new Vector2(a + 51 + 135 * i, y + 211);
            Color c = done[i] ? Aqua : i == Array.IndexOf(done, false) ? Gold : Faint;
            if (i < 3) DrawLine(p + Vector2.Right * 16, p + Vector2.Right * 119, done[i + 1] ? Aqua : Line, 2);
            DrawCircle(p, 11, c, false, 1.6f, true);
            if (done[i]) DrawCircle(p, 5, c);
            Words(names[i], p.X - names[i].Length * 8, y + 249, 16, c);
        }
        Rule(a, y + 284, edge);
        Words(d.Required > 0 ? $"在研项目    {d.Project}" : "研究队列", a, y + 321, 18, White);
        Words(d.Required > 0 ? $"{d.Progress} / {d.Required} 点" : d.OrbitalEngineering ? "前置研究完成" : d.Stage,
            edge, y + 321, 16, Gold, true);
        Gauge(a, y + 351, 506, d.Required > 0 ? (double)d.Progress / d.Required : d.OrbitalEngineering ? 1 : 0, Aqua, 4);
        Words($"可用材料 {d.Materials}    /    需要 {d.MaterialCost}     ·     连续足粮 {d.FedYears} 年", a, y + 389, 15, White);
        Wrap(!string.IsNullOrEmpty(d.Missing) && d.Required > 0 ? d.Missing : NextResearch(d), a, y + 427, 498, 14, Faint, 2);
        Rule(a, y + 471, edge);
        Words($"光序档案 {records.Count(e => e.Kind == "Archive")} 份", a, y + 502, 15, Aqua);
        Words(active == null ? "暂无待复测光序" : $"第 {active.DueYear} 年复测", edge, y + 502, 15, Gold, true);
        Wrap(active?.Text ?? records.LastOrDefault()?.Text ?? "未观测到光序也能通过常规研究推进。", a, y + 540, 498, 14, White, 2);
    }

    private void DrawConstruction(float a, float edge, float y)
    {
        var s = Project;
        var p = ShownProposal;
        var dev = _world.Development(_relayCiv);
        bool started = s.Status != "None";
        Words($"{_world.Bodies[LaunchPlanet].Name}中继站", a, y + 149, 22, White);
        Words(RelayStatus(s.Status), edge, y + 149, 18, s.Active ? Aqua : Gold, true);
        Words(started ? (s.Joint ? "合建    " : "独建    ") + Builders(s) : $"关注    {NameOf(_relayCiv)}", a, y + 194, 16, Faint);
        Words($"{s.Invested} / 100 材料", a, y + 244, 23, Gold);
        RelayArt.Draw(this, new Vector2(edge - 97, y + 221), .85f, s.Active, s.Invested >= 50);
        Gauge(a, y + 282, 506, s.Invested / 100d, Gold, 5);
        Words(started ? $"{s.OwnerName}出资 {s.OwnerPaid}" + (s.Joint ? $"      {s.PartnerName}出资 {s.PartnerPaid}" : "")
            : $"本地材料 {dev.Materials}   ·   连续足粮 {dev.FedYears} 年", a, y + 319, 16, White);
        Words($"缺口 {100 - s.Invested}", edge, y + 319, 15, Faint, true);
        Rule(a, y + 351, edge);
        Words(p.Year > 0 ? "议会评分    ·    点击查看依据" : "议会评分", a, y + 384, 15, Faint);
        Words(p.Year > 0 ? $"{(_archivePlanet > 0 ? s.OwnerName : NameOf(_relayCiv))}   /   第 {p.Year} 年" : s.Visible ? "开局前已建成" : "未到提案阶段", edge, y + 384, 14, Faint, true);
        DecisionOption[] options = [p.Solo, p.Joint, p.Wait];
        if (_explained >= 0)
        {
            var opt = options[_explained];
            Words(Clip($"{opt.Name}    /    {ProposalReason(opt.Reason)}", 505), a, y + 486, 15, White);
            Words($"生存 {opt.Survival:0.##}     偏好 {opt.Preference:0.##}     经验 {opt.Experience:0.##}     成本 {opt.Cost:0.##}",
                a, y + 516, 14, Gold);
        }
        else Wrap(started ? s.Reason : ProposalReason(p.Reason), a, y + 490, 505, 15, s.Status is "Paused" or "Offline" ? Rose : White, 2);
        var note = s.Visible ? (s.LaunchYear == 0 ? "开局前激活" : $"第 {s.LaunchYear} 年激活") + $"    ·    每年维护 2 材料    ·    连续欠付 {s.MissedYears} 年" :
            _world.HasPaths ? _relayEstimate :
            started ? $"第 {s.ProposedYear} 年立项    ·    每年最多投入 20 材料" : "建站前需完成观测台、通信与轨道研究，并连续两年足粮。";
        Words(Clip(note, 506, 14), a, y + 550, 14, Faint);
    }

    private void DrawStationDetails()
    {
        var s = _world.Station(Planet);
        float a = Inspector + 22, edge = Size.X - 22;
        Words($"{_world.Bodies[Planet].Name}中继站", a, Top + 39, 23, White);
        Words(RelayStatus(s.Status), edge, Top + 39, 16, s.Active ? Aqua : Rose, true);
        Rule(a, Top + 75, edge);
        RelayArt.Draw(this, new Vector2(Inspector + 159, Top + 142), 1.04f, s.Active, true);
        Pair("所属文明", Builders(s), 221, Gold);
        Pair("出资", s.Joint ? $"{s.OwnerPaid} + {s.PartnerPaid} 材料" : $"{s.OwnerPaid} 材料", 257);
        Pair("激活时间", s.LaunchYear == 0 ? "开局前" : $"第 {s.LaunchYear} 年末", 293);
        bool connected = _world.Civilizations.Any(c => c.Alive && _world.HomePlanet(c.Id) == Planet && _world.CanTransmit(c.Id));
        Pair("远程通信", connected ? "可用" : s.Active ? "无使用者" : "暂停", 329, connected ? Aqua : Rose);
        Pair("每年维护", $"2 材料   /   欠付 {s.MissedYears} 年", 365);
        Rule(a, Top + 394, edge);
        Wrap(s.Reason, a, Top + 426, 274, 15, Faint, 3);
    }
}
