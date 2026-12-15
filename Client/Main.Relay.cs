using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private bool _stationSelected;
    private int _relayTab, _relayCiv, _ledgerPage;
    private string _relayNote = "";
    private string _relayEstimate = "";
    private string ProposalReason(string reason) => !_world.HasPaths ? reason : reason
        .Replace("独自承担每期 20 材料", "独建立项储备 20 材料")
        .Replace("双方各承担 10 材料", "合建立项各备 10 材料")
        .Replace("首期需", "立项需").Replace("首期双方", "立项双方");

    private string AssemblyEstimate(RelayState state)
    {
        if (state.Status == "None") return "立项需独备 20 或合建各备 10 材料，连续两年足粮。";
        if (state.Status == "Ready") return "材料已齐，下次年结检查入轨条件。";
        var (own, partner, reason) = _world.RelayEstimate(state.PlanetId);
        if (reason.Length > 0) return "本年预计投入 0   ·   " + reason;
        string share = state.Joint ? $"   ·   发起方 {own}，合作方 {partner}" : "   ·   独建";
        return $"本年预计投入 {own + partner} 材料" + share;
    }
    private const int LedgerPageSize = 5;
    private static readonly string[] RelayTabs = ["互助与信任", "观测与科研", "中继站"];
    private int _archivePlanet, _explained = -1;
    private int LaunchPlanet => _archivePlanet > 0 ? _archivePlanet : _world.HomePlanet(_relayCiv);
    private RelayProposal ShownProposal => _archivePlanet > 0
        ? _world.OrbitHistory.LastOrDefault(e => e.PlanetId == _archivePlanet && e.Proposal != null)?.Proposal ?? _world.Proposal(_relayCiv)
        : _world.Proposal(_relayCiv);
    private RelayState Project => _world.Station(LaunchPlanet);
    private string NameOf(int id) => id < 0 ? "无" : _world.Civilizations[id].Name;
    private static string Builders(RelayState s) => s.Joint ? s.OwnerName + " · " + s.PartnerName : s.OwnerName;
    private static string RelayStatus(string status) => status switch
    {
        "Building" => "筹建中", "Ready" => "待激活", "Paused" => "已暂停",
        "Online" => "在轨", "Offline" => "离线", _ => "未立项"
    };
    private static string SpaceKind(string kind) => kind switch
    {
        "Contact" => "建立接触", "Food" => "跨城援粮", "Knowledge" => "知识交流",
        "Refuse" => "拒绝求助", "Breach" => "未能履约", "Observatory" => "观测台建成",
        "Survey" => "常规观测", "Archive" => "光序归档", "Verify" => "复测任务",
        "Proposal" => "自主立项", "Contribute" => "项目出资", "Pause" => "工程暂停",
        "Resume" => "恢复建设", "Ready" => "建设完成", "Launch" => "中继站入轨",
        "Maintenance" => "设备维护", "Miss" => "维护欠付", "Offline" => "中继站离线",
        "Restore" => "恢复通信", "Result" => "复测结果", _ => kind
    };

    private void AddRelayButtons(Action<string,Action,string> add)
    {
        add("relay", () => OpenRelay(_stationSelected ? 2 : _world.Settings.Interstellar ? 1 : 0, _focus, _stationSelected ? Planet : 0), "查看两地的互助、研究、天文观测和轨道工程");
        add("researchRelay", () => OpenRelay(1, _researchCiv), "查看观测任务、通信研究与工程进展");
        add("locateStation", () => SelectStation(Planet), "将镜头移至中继站的母星，并显示在轨设施");
        add("stationLog", () => OpenRelay(2, _world.Station(Planet).OwnerId, Planet), "查看评分、工程出资与在轨历史");
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            add($"spaceTab{i}", () => { _relayTab = n; _explained = -1; _ledgerPage = 0; Refresh(); }, RelayTabs[i]);
            add($"proposal{i}", () => { _explained = _explained == n ? -1 : n; Refresh(); }, "查看议会评分依据，再点一次返回工程状态");
            if (i < 2) add($"spaceCiv{i}", () => { _archivePlanet = 0; _relayCiv = n; _explained = -1; _ledgerPage = 0; Refresh(); }, "切换关注文明");
        }
        add("ledgerPrev", () => { _ledgerPage--; Refresh(); }, "查看较新的记录");
        add("ledgerNext", () => { _ledgerPage++; Refresh(); }, "查看更早的记录");
        for (int i = 0; i < LedgerPageSize; i++)
        {
            int n = i;
            add($"ledger{i}", () =>
            {
                string key = Ledger()[_ledgerPage * LedgerPageSize + n].Key;
                _board = Board.None;
                OpenChronicle(key);
            }, "查看这笔记录的来源与后续");
        }
        add("spaceYear", () => AdvanceProject(0), "结算一个社会年");
        add("spaceNext", () => AdvanceProject(1), "推进至下一次科研突破或工程状态改变，最多 30 年");
        add("spaceLaunch", () => AdvanceProject(2), "以当前条件自动推进，入轨或暂停时停表，最多 100 年");
        add("spaceMap", () =>
        {
            int planet = LaunchPlanet;
            var s = Project;
            _board = Board.None;
            _world.Paused = true;
            _focus = _relayCiv;
            _returnEntry = null;
            if (s.Visible && _relayTab == 2) SelectStation(planet);
            else
            {
                OpenLife(true);
                _body = planet;
                if (s.RegionId >= 0 && _relayTab == 2) _region[planet] = s.RegionId;
                Refresh();
            }
        }, "回到地表查看工地，或在星图上选中中继站");
        add("spaceTech", () =>
        {
            _researchCiv = _relayCiv;
            _board = Board.Industry;
            Refresh();
        }, "查看材料来源与主研究队列");
    }

    private void OpenRelay(int tab, int civ, int planet = 0)
    {
        _explained = -1;
        _archivePlanet = planet > 0 && (planet != _world.HomePlanet(civ) || !_world.Civilizations[civ].Alive) ? planet : 0;
        _relayCiv = _archivePlanet > 0 || _world.Civilizations[civ].Alive || _world.Station(_world.HomePlanet(civ)).Visible
            ? civ : _world.Civilizations.FirstOrDefault(c => c.Alive)?.Id ?? 0;
        _relayTab = tab;
        _ledgerPage = 0;
        _relayNote = "";
        if (_board == Board.Industry) { _board = Board.Relay; Refresh(); }
        else OpenBoard(Board.Relay);
    }

    private void SelectStation(int planet)
    {
        if (Locked || !_world.Station(planet).Visible) return;
        LiveYear();
        _notice = "";
        _focus = _world.Station(planet).OwnerId;
        _body = planet;
        _world.Paused = true;
        _surface = _lifeView = _people = _resources = false;
        _stationSelected = true;
        _returnEntry = null;
        _atlas.SetFollowing(AutoCamera);
        Refresh();
    }

    private void AdvanceProject(int mode)
    {
        _explained = -1;
        _resume = false;
        _world.Paused = true;
        _fraction = 0;
        _ledgerPage = 0;
        LiveYear();
        int start = _world.Reports.Count, limit = mode == 0 ? 1 : mode == 1 ? 30 : 100;
        var before = _world.Development(_relayCiv);
        int planet = LaunchPlanet;
        var original = Project;
        _relayNote = "";
        for (int i = 0; i < limit && !_world.Geological; i++)
        {
            _world.FinishYear();
            if (_world.Geological) { LastCityLost(); break; }
            if (!_world.Civilizations[_relayCiv].Alive || LaunchPlanet != planet) break;
            var current = Project;
            bool changed = original.Status != current.Status;
            if (mode == 1 && (changed || _world.Development(_relayCiv).ProjectId != before.ProjectId)) break;
            if (mode == 2 && (current.Active || current.Status == "Paused")) break;
        }
        int passed = _world.Reports.Count - start;
        _relayNote = $"已推进 {passed} 年，停在第 {_world.Reports.Count} 年末。";
        if (mode == 2 || Project.Status != original.Status) _relayTab = 2;
        if (_world.Geological) { _board = Board.None; Refresh(); return; }
        if (mode == 2 && !Project.Active)
            _relayNote += Project.Status == "Paused" ? "项目暂停，投入已保留。可回到地表调整条件。" : "尚未在轨，请核对前置条件。";
        Refresh();
    }

    private sealed record LedgerRow(string Key, int Year, string Kind, string Text);
    private LedgerRow[] Ledger()
    {
        IEnumerable<LedgerRow> result = _relayTab switch
        {
            0 => _world.DiplomacyHistory.Select(e => new LedgerRow($"P{e.Id:00}", e.Year, SpaceKind(e.Kind), e.Text)),
            1 => _world.ObservationLog.Where(e => e.CivId == _relayCiv && e.PlanetId == LaunchPlanet)
                .Select(e => new LedgerRow($"A{e.Id:00}", e.Year, SpaceKind(e.Kind), e.Text)),
            _ => _world.OrbitHistory.Where(e => e.PlanetId == LaunchPlanet)
                .Select(e => new LedgerRow($"R{e.Id:00}", e.Year, SpaceKind(e.Kind), e.Text))
        };
        return result.Reverse().ToArray();
    }

    private void RelayKeys(float x, float y)
    {
        KeyAt("radio", "通信", x + 646, y + 35, 75, 40, 1);
        for (int i = 0; i < 3; i++)
            KeyAt($"spaceTab{i}", RelayTabs[i], x + 225 + i * 138, y + 35, 128, 40, _relayTab == i ? 1 : 3, i == 2 || _archivePlanet == 0);
        for (int i = 0; i < 2; i++)
            KeyAt($"spaceCiv{i}", NameOf(i), x + 736 + 127 * i, y + 35, 117, 40, _relayCiv == i && _archivePlanet == 0 ? 1 : 3,
                _world.Civilizations[i].Alive || _world.Development(i).Stage == "遗址");
        if (_relayTab == 2)
        {
            _relayEstimate = _world.HasPaths && !Project.Visible ? AssemblyEstimate(Project) : "";
            var p = ShownProposal;
            DecisionOption[] options = [p.Solo, p.Joint, p.Wait];
            for (int i = 0; i < 3; i++)
            {
                var option = options[i];
                string score = p.Year > 0 && option.Available ? $"{option.Score:0.#} 分" : "—";
                KeyAt($"proposal{i}", $"{option.Name}     {score}", x + 25 + 172 * i, y + 410, 160, 49,
                    p.Choice == option.Kind ? 1 : 3, p.Year > 0);
                _keys[$"proposal{i}"].TooltipText = ProposalReason(option.Reason);
            }
        }
        var ledger = Ledger();
        int pages = Math.Max(1, (ledger.Length + LedgerPageSize - 1) / LedgerPageSize);
        _ledgerPage = Math.Clamp(_ledgerPage, 0, pages - 1);
        if (pages > 1)
        {
            KeyAt("ledgerPrev", "‹", x + 988, y + 119, 38, 34, 3, _ledgerPage > 0);
            KeyAt("ledgerNext", "›", x + 1079, y + 119, 38, 34, 3, _ledgerPage + 1 < pages);
        }
        var visible = ledger.Skip(_ledgerPage * LedgerPageSize).Take(LedgerPageSize).ToArray();
        for (int i = 0; i < visible.Length; i++)
        {
            var entry = visible[i];
            string date = entry.Year <= 0 ? "开局" : $"第 {entry.Year} 年";
            KeyAt($"ledger{i}", $"{entry.Key}     {date}     /     {entry.Kind}    →",
                x + 595, y + 175 + 79 * i, 522, 70, 3, true, Clip(entry.Text, 492, 14));
            _keys[$"ledger{i}"].TooltipText = entry.Text;
        }
        bool live = _archivePlanet == 0 && _world.Civilizations[_relayCiv].Alive;
        KeyAt("spaceTech", "科技与材料", x, y + 606, 149, 48, 3, live);
        KeyAt("spaceMap", _relayTab == 2 && Project.Visible ? "在星图定位    →" : "查看地表    →", x + 163, y + 606, 177, 48, 1);
        KeyAt("spaceYear", "结算一年", x + 528, y + 606, 146, 48, 3, _archivePlanet == 0 && !_world.Geological);
        KeyAt("spaceNext", "下一节点", x + 688, y + 606, 152, 48, 1, live && !Project.Active);
        KeyAt("spaceLaunch", Project.Status == "Offline" ? "快进至恢复通信    →" : "快进至中继站在轨    →",
            x + 854, y + 606, 286, 48, 2, live && !Project.Active);
    }
}
