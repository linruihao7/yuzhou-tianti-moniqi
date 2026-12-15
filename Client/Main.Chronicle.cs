using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core;
using Godot;
using Entry = Chronicle.Entry;
using Link = Chronicle.Link;

public partial class Main
{
    private const int RowsPerPage = 7, LinksPerPage = 3;
    private static readonly string[] Categories = ["大事", "全部", "玩家干涉", "文明口述"];
    private static readonly string[] Connections = ["前因", "后续", "同期"];
    private Chronicle? _index;
    private int _indexInputs, _indexYears, _indexLife, _indexRadio;
    private int _category, _bodyFilter = -1, _areaFilter = -1, _civFilter = -1;
    private int _listPage, _relation, _linkPage;
    private bool _newest = true;
    private string? _returnEntry;
    private Entry? _entry;
    private Entry[] _results = [];
    private Link[] _links = [];
    private readonly Stack<(Entry Record, int Side, int Page)> _trail = new();

    private void ClearChronicle()
    {
        _index = null;
        _returnEntry = null;
        _entry = null;
        _results = [];
        _links = [];
        _trail.Clear();
    }

    private void OpenChronicle(string? key = null)
    {
        if (Locked) return;
        if (_index == null || _indexRadio != _world.RadioHistory.Count || _indexInputs != _world.Events.Count || _indexYears != _world.Reports.Count || _indexLife != _world.EvolutionLog.Count)
        {
            _index = new Chronicle(_world);
            _indexRadio = _world.RadioHistory.Count;
            _indexYears = _world.Reports.Count;
            _indexLife = _world.EvolutionLog.Count;
            _indexInputs = _world.Events.Count;
        }
        _trail.Clear();
        _newest = true;
        _bodyFilter = _areaFilter = _civFilter = -1;
        _category = key == null ? 0 : key.StartsWith('M') ? 3 : 1;
        FilterEntries(key);
        OpenBoard(Board.Chronicle);
    }

    private void FilterEntries(string? focus = null)
    {
        IEnumerable<Entry> query = _index!.Entries;
        if (_newest) query = query.Reverse();
        _results = query.Where(e =>
            (_bodyFilter == -1 || e.Body == _bodyFilter) &&
            (_civFilter == -1 || e.Civ == _civFilter || e.Exchange?.ToCivId == _civFilter || e.Orbit?.PartnerId == _civFilter) &&
            (_areaFilter == -1 || e.Area == _areaFilter) &&
            _category switch
            {
                0 => e.Major, 2 => e.Input?.CommandId != null, 3 => e.Oral != null, _ => true
            }).ToArray();
        int pos = focus == null ? 0 : Math.Max(0, Array.FindIndex(_results, e => e.Key == focus));
        _listPage = pos / RowsPerPage;
        SelectEntry(_results.ElementAtOrDefault(pos));
    }

    private void SelectEntry(Entry? item, bool follow = false, int? side = null, int page = 0)
    {
        if (!follow) _trail.Clear();
        else if (_entry != null && side == null) _trail.Push((_entry, _relation, _linkPage));
        _entry = item;
        FindRewind(item);
        ShowLinks(side ?? (item?.Before.Count > 0 ? 0 : 1), page);
    }

    private void ShowLinks(int side, int page = 0)
    {
        _relation = side;
        _linkPage = page;
        _links = _entry == null ? [] : side switch
        {
            0 => _entry.Before.ToArray(),
            1 => _entry.After.ToArray(),
            _ => _index!.Years[_entry.Year].Where(other => other != _entry && other.Ancient == _entry.Ancient &&
                !_entry.Before.Any(r => r.Target == other) && !_entry.After.Any(r => r.Target == other))
                .Select(other => new Link("同年发生", other)).ToArray()
        };
        Refresh();
    }

    private void BackOrClose()
    {
        if (_board == Board.Chronicle && _trail.TryPop(out var back))
            SelectEntry(back.Record, true, back.Side, back.Page);
        else CloseBoard();
    }

    private Entry? LocatedSignal => Council && _returnEntry == _entry?.Key && _entry is { Kind: "Signal" } e &&
        e.Area == Area && e.Year == Shown.Year ? e : null;

    private void LocateEntry()
    {
        if (_entry is not {} e) return;
        _world.Paused = true;
        _board = Board.None;
        if (e.Orbit is {} relay && _world.Station(relay.PlanetId).Visible)
        {
            SelectStation(relay.PlanetId);
            _returnEntry = e.Key;
            Refresh();
            return;
        }
        _body = e.Body;
        _lifeView = (MultiWorld || e.Radio != null || e.Sky != null || e.Record != null || e.Orbit != null || e.Life != null || e.Study != null || e.Kind is "Seed" or "Inspire") && IsPlanet;
        _surface = e.Area >= 0 || _lifeView;
        _people = !_lifeView && _surface && _body == 2;
        _resources = false;
        LiveYear();
        if (_surface)
        {
            _region[Planet] = Math.Max(0, e.Area);
            if (_lifeView && e.Civ >= 0) _focus = e.Civ;
            if (_people)
            {
                _yearView = e.Year <= _world.Reports.Count ? e.Year : 0;
                _focus = e.Civ >= 0 ? e.Civ : Shown.Rows.FirstOrDefault(r => r.RegionId == Area)?.CivId ?? 0;
                if (e.Annual != null) _trace = e.Annual.Id;
            }
        }
        else if (AutoCamera) _atlas.ResetView();
        else _atlas.SetFollowing(false);
        _returnEntry = e.Key;
        Refresh();
    }

    private void AddChronicleButtons(Action<string,Action,string> add)
    {
        add("oral", () =>
        {
            if (LatestMemory is not {} memory) return;
            var source = _world.Events.Last(e => e.Observations.Contains(memory));
            OpenChronicle(Chronicle.MemoryKey(source.Id, memory.CivId));
        }, "打开该聚落的最近一条夜空口述");
        for (int i = 0; i < Categories.Length; i++)
        {
            int slot = i;
            add($"category{i}", () => { _category = slot; FilterEntries(); }, Categories[i]);
        }
        for (int i = 0; i < Connections.Length; i++)
        {
            int slot = i;
            add($"relation{i}", () => ShowLinks(slot), Connections[i]);
        }
        for (int i = 0; i < RowsPerPage; i++)
        {
            int slot = i;
            add($"event{i}", () => SelectEntry(_results[_listPage * RowsPerPage + slot]), "查看当时的记录与现场位置");
        }
        for (int i = 0; i < LinksPerPage; i++)
        {
            int slot = i;
            add($"link{i}", () => SelectEntry(_links[_linkPage * LinksPerPage + slot].Target, true), "打开这条记录，Esc 返回上一条");
        }
        add("cycleBody", () =>
        {
            _bodyFilter = _bodyFilter == 4 ? -1 : _bodyFilter + 1;
            _areaFilter = -1;
            FilterEntries();
        }, "依次查看岁灯、烬砂、岬海、远汐、碎银和全部天体");
        add("cycleCiv", () => { _civFilter = _civFilter == 1 ? -1 : _civFilter + 1; FilterEntries(); }, "按文明席位筛选，包括同席位的历史文明");
        add("cycleArea", () =>
        {
            if (_bodyFilter == -1) _bodyFilter = Planet;
            _areaFilter = _areaFilter == 11 ? -1 : _areaFilter + 1;
            FilterEntries();
        }, "依次选择本行星的区域，未选天体时使用当前行星");
        add("clearFilters", () => { _bodyFilter = _civFilter = _areaFilter = -1; FilterEntries(); }, "清除天体、文明和区域筛选");
        add("order", () => { _newest = !_newest; FilterEntries(); }, "切换时间顺序");
        add("prev", () => { _listPage--; SelectEntry(_results[_listPage * RowsPerPage]); }, "上一页");
        add("next", () => { _listPage++; SelectEntry(_results[_listPage * RowsPerPage]); }, "下一页");
        add("beforeLinks", () => { _linkPage--; Refresh(); }, "上一组关联");
        add("afterLinks", () => { _linkPage++; Refresh(); }, "下一组关联");
        add("backLink", BackOrClose, "返回上一条记录");
        add("locate", LocateEntry, "暂停并查看事件位置，星图显示当前位置，已结算聚落回到当年地表");
    }

    private string PlaceOf(Entry e) => _world.Bodies[e.Body].Name +
        (e.Area >= 0 ? "  /  " + _world.Regions(e.Body)[e.Area].Name : "");

    private static string What(Entry e) => e.Annual != null ? EventLabel(e.Annual) :
        e.Radio != null || e.Sky != null ? RadioKind(e.Kind) :
        e.Exchange != null || e.Orbit != null || e.Record != null ? SpaceKind(e.Kind) : e.Kind switch
    {
        "Natural" => "自然天象", "Orbit" => "玩家调轨", "Light" => "玩家调光", "Signal" => "发光信号",
        "Seed" => "播种", "Inspire" => "启迪", "Aid" => "玩家赐粮", "Witness" => "目击闪光", "Anomaly" => "异常线索", _ => EraName(e.Kind)
    };

    private void ChronicleKeys(float x, float y)
    {
        for (int i = 0; i < Categories.Length; i++)
            KeyAt($"category{i}", Categories[i], x + i * 104, y + 106, 96, 37, _category == i ? 1 : 3);
        KeyAt("order", _newest ? "新 → 旧" : "旧 → 新", x + 416, y + 106, 90, 37, 3);
        KeyAt("cycleBody", _bodyFilter < 0 ? "全部天体" : _world.Bodies[_bodyFilter].Name, x + 555, y + 106, 140, 37, _bodyFilter < 0 ? 3 : 1);
        KeyAt("cycleArea", _areaFilter < 0 ? "全部区域" : _world.Regions(_bodyFilter)[_areaFilter].Name,
            x + 706, y + 106, 140, 37, _areaFilter < 0 ? 3 : 1, _bodyFilter is not (0 or 4));
        KeyAt("cycleCiv", _civFilter < 0 ? "全部文明" : _world.Primordial ? $"席位 {_civFilter + 1}" : _world.Civilizations[_civFilter].Name, x + 857, y + 106, 140, 37, _civFilter < 0 ? 3 : 1);
        KeyAt("clearFilters", "清除筛选", x + 1008, y + 106, 132, 37, 0);
        foreach (var (e, i) in _results.Skip(_listPage * RowsPerPage).Take(RowsPerPage).Select((e, i) => (e, i)))
        {
            string where = PlaceOf(e);
            string who = e.Civ < 0 ? "" : $"   ·   {(e.CivName.Length > 0 ? e.CivName : _world.Civilizations[e.Civ].Name)}人";
            KeyAt($"event{i}", $"{e.Date}     /     {where}{who}     ·     {e.Key}",
                x, y + 169 + 63 * i, 506, 57, _entry == e ? 1 : 3, true, What(e) + "    " + e.Text);
            _keys[$"event{i}"].TooltipText = e.Text;
            _keys[$"event{i}"].MarkEvent(SymbolOf(e));
        }
        KeyAt("prev", "上一页", x, y + 631, 94, 40, 3, _listPage > 0);
        KeyAt("next", "下一页", x + 412, y + 631, 94, 40, 3, (_listPage + 1) * RowsPerPage < _results.Length);
        if (_entry == null) return;
        if (_trail.Count != 0) KeyAt("exitBoard", "关闭", x + 1010, y + 35, 130, 40, 3);
        for (int i = 0; i < Connections.Length; i++)
            KeyAt($"relation{i}", Connections[i], x + 555 + i * 89, y + 397, 81, 35, _relation == i ? 1 : 3);
        KeyAt("beforeLinks", "‹", x + 1032, y + 397, 38, 35, 3, _linkPage > 0);
        KeyAt("afterLinks", "›", x + 1077, y + 397, 38, 35, 3, (_linkPage + 1) * LinksPerPage < _links.Length);
        for (int i = 0; i < LinksPerPage && _linkPage * LinksPerPage + i < _links.Length; i++)
        {
            var link = _links[_linkPage * LinksPerPage + i];
            var e = link.Target;
            KeyAt($"link{i}", $"{link.Role}    /    {e.Date}    ·    {e.Key}    {What(e)}",
                x + 555, y + 446 + i * 56, 560, 51, 3, true, e.Text);
            _keys[$"link{i}"].TooltipText = e.Text;
            _keys[$"link{i}"].MarkEvent(SymbolOf(e));
        }
        KeyAt("backLink", "←  上一条", x + 555, y + 631, 130, 40, 3, _trail.Count != 0);
        if (_entry.Input?.CommandId != null)
        {
            KeyAt("rewind", _rewindSlot == null ? "没有匹配快照" : "回到干涉前", x + 700, y + 631, 210, 40, 1, _rewindSlot != null);
        }
        KeyAt("locate", "定位现场    →", x + 931, y + 631, 184, 40, 2);
    }

    private void DrawChronicle(float x, float y)
    {
        DrawRect(new Rect2(x, y + 34, 4, 44), Aqua);
        Words("宇宙编年史", x + 21, y + 53, 27, White);
        Words("只收录已经发生的事   /   追溯时世界暂停", x + 238, y + 56, 15, Faint);
        Words($"岁灯恒星系   ·   {EpochLabel}", x + 976, y + 55, 14, Aqua, true);
        int pages = Math.Max(1, (_results.Length + RowsPerPage - 1) / RowsPerPage);
        Words($"共 {_results.Length} 条      /      {_listPage + 1}  页，共 {pages} 页", x + 139, y + 651, 14, Faint);
        float left = x + 555, right = x + 1115;
        DrawRect(new Rect2(x + 531, y + 169, 609, 518), Panel);
        if (_entry is not {} e)
        {
            Words("没有符合条件的记录", left, y + 224, 22, White);
            Words("试试「全部」或清除筛选。聚落的决定在年末写入。", left, y + 274, 15, Faint);
            return;
        }
        Words($"{e.Key}    {What(e)}", left, y + 203, 21, e.Oral != null ? Gold : Aqua);
        Words($"{e.Date}     /     {PlaceOf(e)}", right, y + 204, 14, Faint, true);
        Rule(left, y + 232, right);
        var action = e.Input ?? e.Before.Select(l => l.Target.Input).FirstOrDefault(a => a?.Kind == "Signal");
        string fact = action?.Text ?? e.Text;
        string note = "";
        string heading = "当年依据";
        if (action?.Kind == "Signal")
        {
            heading = "居民口述";
            var m = e.Oral ?? action.Observations.FirstOrDefault();
            note = m == null ? action.WitnessCount == 0 ? "这里已经没有目击者。" : "同地同年已有同样记述，没有新增口述。"
                : $"{m.CivName}人  ·  {m.Text}" + (_world.IsFaded(m) ? "  这段记忆现已淡去。" : "");
        }
        else if (e.Radio is {} radio)
        {
            var m = _world.Messages.First(item => item.Id == radio.MessageId);
            heading = "跨星通信";
            note = $"信号 {m.Id:00}    {m.FromName} → {m.ToName}    {World.SignalPatterns[m.Pattern]}。发射于 {m.SentSeconds:N0} 秒，光程 {m.ArrivalSeconds - m.SentSeconds:N0} 秒。" +
                $"信任 {radio.TrustBefore} → {radio.TrustAfter}，警戒 {radio.AlertBefore} → {radio.AlertAfter}。";
        }
        else if (e.Sky is {} sky)
        {
            heading = "地表约定";
            int due = _world.SkyHistory.First(q => q.Id == sky.RequestId).DueYear;
            note = $"原始光序为{World.SignalPatterns[sky.Pattern]}，约定第 {due} 年等待{World.SignalPatterns[sky.ExpectedPattern]}。" +
                (sky.ReceivedPattern >= 0 ? $"当地记录到{World.SignalPatterns[sky.ReceivedPattern]}。" : "只有真实目击可以成为新证据。");
        }
        else if (e.Exchange is {} transfer)
        {
            heading = "互助信任";
            note = $"信任 {transfer.TrustBefore} → {transfer.TrustAfter}。";
            if (transfer.Kind is "Food" or "Refuse" or "Breach")
                note += $"请求 {transfer.Requested} 粮，预留 {transfer.Reserve}，可送 {transfer.Available}。";
            if (transfer.Offer is {} give && transfer.Retain is {} keep)
                note += $"援助 {give.Score:0.#} 分，留存 {keep.Score:0.#} 分。";
        }
        else if (e.Orbit is {} orbit)
        {
            heading = orbit.Amount > 0 ? "材料收支" : "建设记录";
            note = orbit.Amount > 0 ? $"{orbit.CivName}库存 {orbit.Before} − {orbit.Amount} = {orbit.After}。建站已投 {orbit.Invested}/100。" :
                orbit.Proposal?.Reason ?? $"本次记录时已投入 {orbit.Invested} 材料。激活次年起每年维护需要 2 材料。";
        }
        else if (e.Record is {} record)
        {
            heading = "观测证据";
            note = record.Kind == "Archive" ? $"目击于第 {record.ObservedYear} 年，收录于第 {record.Year} 年。观测档案长期保留。" :
                record.DueYear > 0 ? $"下次复测安排在第 {record.DueYear} 年。记录只包含当地观测结果。" : "观测台保留历史测量，无法据此确认发光者身份。";
        }
        else if (e.Study is {} d)
        {
            heading = "当年收支";
            note = $"材料 {d.MaterialsBefore} + {d.Produced} − {d.Spent} = {d.MaterialsAfter}。研究进度 {d.OldProgress} → {d.Progress} 点。";
        }
        else if (e.Life is {} l)
        {
            heading = "阶段变化";
            note = $"{Stages[(int)l.Before]} → {Stages[(int)l.After]}。至少一处温标在 5 至 30、水分不低于 0.4 的区域才可持续演化。";
        }
        else if (e.Annual is {} h)
        {
            var row = _world.Reports[e.Year - 1].Rows.FirstOrDefault(r => r.CivId == e.Civ && r.RegionId == e.Area);
            if (row != null)
                note = h.Kind is "Migrate" or "Stay" or "Open" ? row.Choice.Reason + "。备选为" + row.Alternative.Name + "，" + row.Alternative.Reason :
                    $"温标 {row.Climate.Temperature:0.00}，收成 {row.Harvest}，需求 {row.Demand}，缺口 {row.Shortage}，余粮 {row.Remaining}。";
        }
        else if (action != null)
            note = action.Kind switch
            {
                "Seed" => "跳过起源判定。复杂生态仍要连续宜居 300 万年。",
                "Inspire" => "只补充当前项目的研究进度，年末再核对所需的材料和劳力。",
                "Natural" => $"自然系数 {action.OldValue:0.00} → {action.Value:0.00}。这次变化来自岁灯自身。",
                "Aid" => "投放时即入库，年末只计入一次。结算后可查看当年的收支。",
                _ => "环境在操作后立即更新，收成按年末条件结算。当地居民看不到指令。"
            };
        Words("世界记录", left, y + 259, 14, Aqua);
        Wrap(fact, left + 89, y + 259, 470, 15, White, 3);
        Words(heading, left, y + 327, 14, Gold);
        Wrap(note, left + 89, y + 327, 470, 14, White, 3);
        Rule(left, y + 381, right);
        string status = _relation == 2 ? "同期不代表因果" : _relation == 1 ? "已记录的后续" : "按规则关联";
        Words($"{status}   ·   {_links.Length} 条", x + 1015, y + 414, 13, Faint, true);
        if (_links.Length == 0) Words("暂无对应记录", left, y + 485, 15, Faint);
        if (e.Input?.CommandId == null) Words(e.Area < 0 || e.Orbit != null && _world.Station(e.Body).Visible ? "定位至当前星图" : !MultiWorld && e.Radio == null && e.Sky == null && e.Life == null && e.Study == null && e.Record == null && e.Year < _world.Year && e.Body == 2 ? "查看该年年末地表" : "定位至当前地表",
            x + 721, y + 651, 14, Faint);
    }
}
