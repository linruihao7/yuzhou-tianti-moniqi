using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private bool _people = true;
    private int _focus, _yearView, _returnYear;
    private long _trace;
    private bool Council => !MultiWorld && !_lifeView && _people && _surface && _body == 2 && !Editing;
    private bool Settled => _yearView > 0;
    private YearReport Shown => Settled ? _world.Reports[_yearView - 1] : Estimate();
    private World? _lastWorld;
    private int _lastInputs;
    private YearReport? _forecast, _edited;
    private Preview? _lastEdit;
    private SettlementReport? Selected => Shown.Rows.FirstOrDefault(r => r.CivId == _focus && r.RegionId == Area);

    // Conditions for a harvest stay constant between yearly boundaries and new commands.
    private YearReport Estimate(Preview? edit = null)
    {
        if (_lastWorld != _world || _forecast?.Year != _world.Year || _lastInputs != _world.Events.Count)
        {
            _lastWorld = _world;
            _lastInputs = _world.Events.Count;
            _forecast = _world.Forecast();
            _lastEdit = null;
        }
        if (edit == null) return _forecast;
        if (_lastEdit != edit)
        {
            _edited = _world.Forecast(edit);
            _lastEdit = edit;
        }
        return _edited!;
    }

    private FarmEstimate Food(int id, Preview? edit)
    {
        var row = Estimate(edit).Rows.FirstOrDefault(r => r.CivId == id && r.RegionId == id);
        return row == null ? default : new(row.Population, row.Initial, row.Harvest,
            row.Aid, row.Demand, row.Used, row.Remaining, row.Shortage);
    }

    private void LiveYear()
    {
        _trace = 0;
        _returnEntry = null;
        _yearView = 0;
    }

    private void OpenCouncil()
    {
        if (Locked) return;
        if (MultiWorld) { OpenLife(true); return; }
        _lifeView = false;
        _people = _surface = true;
        _resources = false;
        _body = 2;
        if (Selected == null) FocusHome(_focus);
        else Refresh();
    }

    private void FocusHome(int id)
    {
        if (Locked) return;
        _focus = id;
        _returnEntry = null;
        _trace = 0;
        var row = Shown.Rows.Where(r => r.CivId == id)
            .OrderByDescending(r => r.RegionId == id).ThenByDescending(r => r.FinalPopulation).FirstOrDefault();
        _region[2] = row?.RegionId ?? id;
        Refresh();
    }

    private void FocusDecision(long id)
    {
        if (!Council || Locked) return;
        var row = Shown.Rows.FirstOrDefault(r => r.EventId == id);
        if (row == null) return;
        _world.Paused = true;
        _returnEntry = null;
        _focus = row.CivId;
        _region[2] = row.RegionId;
        _trace = 0;
        Refresh();
    }

    private void ShowYear(int year)
    {
        if (Locked) return;
        _world.Paused = true;
        _trace = 0;
        _returnEntry = null;
        _yearView = Math.Clamp(year, 0, _world.Reports.Count);
        Refresh();
    }

    private void ResolveYear()
    {
        if (Locked) return;
        if (Settled) { ShowYear(0); return; }
        _world.Paused = true;
        _returnEntry = null;
        _yearView = _world.FinishYear().Year;
        _trace = 0;
        _fraction = 0;
        Refresh();
    }

    private static string EventLabel(HistoryEvent e) => e.Kind switch
    {
        "Natural" => "自然波动", "Orbit" => "玩家调轨", "Light" => "玩家调光",
        "Cold" => "寒潮", "Thaw" => "回暖", "Climate" => "气候", "Harvest" => e.Value < e.OldValue ? "减产" : "收成",
        "Shortage" => "缺粮", "Balance" => "收支", "Migrate" => "迁徙", "Open" => "开仓",
        "Signal" => "光序", "Witness" => "目击", "Anomaly" => "光序重现",
        "Arrive" => "迁入", "Stay" => "留守", "Extinct" => "消亡", "Aid" => "援粮", _ => EraName(e.Kind)
    };

    private static string Code(long id) => $"E{id:00}";

    private HistoryEvent[] DecisionChain()
    {
        if (Selected is not {} row) return [];
        return Shown.Events.Where(e => e.CivId == row.CivId && e.RegionId == row.RegionId
                && (e.Kind is "Cold" or "Thaw" or "Climate" or "Harvest" or "Shortage" or "Balance" || e.Id == row.EventId))
            .TakeLast(4).ToArray();
    }

    private void Trace(long id)
    {
        _world.Paused = true;
        _returnEntry = null;
        _trace = id;
        Refresh();
    }

    private void AddCouncilButtons(Action<string,Action,string> add)
    {
        add("people", OpenCouncil, "查看岬海两地的过冬决策与年报");
        add("home0", () => FocusHome(0), "定位白湾文明");
        add("home1", () => FocusHome(1), "定位石脊文明");
        add("backYear", () => ShowYear(Shown.Year - 1), "上年已结算的历史");
        add("forwardYear", () => ShowYear(Shown.Year == _world.Reports.Count ? 0 : Shown.Year + 1), "下一年度");
        add("live", () => ShowYear(0), "返回当前决策");
        add("resolve", ResolveYear, "按当前环境结清当年，或从历史返回本年预演");
        add("trace", () =>
        {
            var chain = DecisionChain();
            if (_trace != 0 || chain.Length == 0) Trace(0);
            else Trace((chain.FirstOrDefault(e => e.Kind == "Shortage") ?? chain[^1]).Id);
        }, "从本次行动回查粮食、气候与共同影响");
        for (int n = 0; n < 4; n++)
        {
            int slot = n;
            add($"chain{n}", () => Trace(DecisionChain()[slot].Id), "查看当年证据");
        }
    }

    private void CouncilKeys()
    {
        float x = Inspector + 22;
        foreach (var civ in Shown.Civilizations)
        {
            var current = Settled ? civ : _world.Civilizations[civ.Id];
            int demand = Settled
                ? Shown.Rows.Where(r => r.CivId == civ.Id).Sum(r => (r.FinalPopulation + 9) / 10)
                : _world.Settlements.Where(r => r.CivId == civ.Id).Sum(r => (r.Population + 9) / 10);
            string supply = demand == 0 ? "无人定居" : $"可供 {(double)current.Stock / demand:0.00} 年";
            KeyAt($"home{civ.Id}", $"{civ.Name}  ·  {supply}", 13, Top + 68 + 76 * civ.Id, Left - 26,
                66, civ.Id == _focus ? 1 : 3, !Locked, $"{current.Population:N0} 人    {current.Stock:N0} 粮");
            _keys[$"home{civ.Id}"].TooltipText = $"定位{civ.Name}  ·  {current.SettlementCount} 处聚落，按总库存和年需求估算，各地不自动调粮";
        }
        KeyAt("relay", "互助与航天", 13, End - 113, Left - 26, 40, 1, !Locked);
        KeyAt("lab", "寒潮复现", 13, End - 62, 84, 40, 3, !Locked);
        KeyAt("report", "文明报告", 101, End - 62, 84, 40, 3, !Locked);
        KeyAt("backYear", "上年", Inspector - 364, Top + 7, 62, 34, 3, !Locked && Shown.Year > 1);
        KeyAt("forwardYear", "下年", Inspector - 153, Top + 7, 62, 34, 3, !Locked && Settled);
        KeyAt("live", "本年", Inspector - 84, Top + 7, 65, 34, 0, !Locked && Settled);
        if (Locked) return;
        if (LatestMemory != null && LocatedSignal == null)
            KeyAt("oral", "当地口述    →", 17, Top + 414, Left - 34, 34, 1);
        if (Selected is {} row)
        {
            var chain = DecisionChain();
            for (int i = 0; i < chain.Length; i++)
            {
                var e = chain[i];
                float w = (Size.X - 651) / 4;
                KeyAt($"chain{i}", $"{Code(e.Id)}    {EventLabel(e)}", 470 + w * i, End + 19, w - 12, 40,
                    _trace == e.Id || (_trace == 0 && row.EventId == e.Id) ? 1 : 3);
            }
            KeyAt("trace", _trace > 0 ? "决策详情" : row.Shortage > 0 ? "追溯缺粮" : "追溯原因", x, End - 64, 119, 42, 3);
        }
        KeyAt("resolve", Settled ? "返回本年" : "执行年结", x + 129, End - 64, 145, 42, 2);
    }

    private void DrawCouncilDirectory()
    {
        var current = Shown;
        Words($"第 {current.Year} 年  ·  {(Settled ? "历史" : "预演")}", Inspector - 285, Top + 24, 14, Settled ? Gold : Aqua);
        Words("岬海星", 21, Top + 29, 19, White);
        Words(_opening.Label, Left - 18, Top + 29, 13, Aqua, true);
        Words(Settled ? "期末人口与库存" : "储备按年需求估算", 21, Top + 53, 12, Faint);
        Rule(20, Top + 232, Left - 20);
        var obs = current.Rows.FirstOrDefault(r => r.RegionId == 0);
        Words(obs?.Climate.Cold == true ? "北岸寒潮" : "北岸观测", 21, Top + 259, 17, Blue);
        if (obs != null)
        {
            Words($"受光  {obs.Climate.Flux:F3}", 21, Top + 292, 14, White);
            Words($"温标  {obs.Climate.Temperature:F2}", 21, Top + 318, 14, White);
        }
        else Words("白湾本部已无人居住", 21, Top + 302, 14, Faint);
        Rule(20, Top + 346, Left - 20);
        if (_jumpNotice.Length > 0 && _remaining > 0 && _notice == "事件已定位")
        {
            Words("已定位   ·   自动暂停", 21, Top + 369, 14, Aqua);
            Wrap(_jumpNotice, 21, Top + 393, 158, 13, White, LatestMemory == null ? 3 : 1);
        }
        else if (LocatedSignal is { Input: {} light } eventAt)
        {
            Words(eventAt.Date + "  发光", 21, Top + 370, 14, Aqua);
            Words(light.WitnessCount == 0 ? "当时没有目击者" : $"当时 {light.WitnessCount} 个文明目击", 21, Top + 396, 14, Gold);
            Words(Settled ? "地图显示该年年末" : "地图显示当前状态", 21, Top + 425, 14, Faint);
        }
        else if (LatestMemory is {} memory)
        {
            Words($"第 {memory.Year} 年   ·   {(memory.Anomaly ? "光序重现" : "夜空闪光")}", 21, Top + 369, 14, Gold);
            if (_previousWinter is {} last)
                Words($"上局迁 {last.Moved}   余 {last.Bay} / {last.Ridge}", 21, Top + 394, 13, Faint, false, 160);
        }
        else if (_previousWinter is {} past)
        {
            Words("上局首年   /   同种子", 21, Top + 373, 14, Aqua);
            Words($"白湾迁出 {past.Moved} 人", 21, Top + 400, 14, White);
            Words($"余粮   湾 {past.Bay}  脊 {past.Ridge}", 21, Top + 427, 13, Gold, false, 161);
        }
        else
        {
            Words(_world.Settings.NaturalPopulation ? "自然人口变化开启" : "仅迁移改变人口", 21, Top + 374, 13, Faint);
            Words(current.Year <= 2 ? "岁灯自然变暗 6%" : "岁灯已恢复常亮", 21, Top + 407, 14, Gold);
            Words(current.Year <= 2 ? "第 3 年恢复正常" : Settled ? "已结算的记录" : "按年末环境预演", 21, Top + 431, 14, Faint);
        }
    }

    private SignalMemory? LatestMemory => _world.Memories.LastOrDefault(m => m.PlanetId == 2 &&
        m.RegionId == Area && m.CivId == _focus && (!Settled || m.Year <= _yearView));

    private void Wrap(string text, float x, float y, float width, int size, Color color, int limit)
    {
        string line = "";
        int row = 0;
        // Keep decimal values and event numbers together on a single line.
        foreach (System.Text.RegularExpressions.Match match in
            System.Text.RegularExpressions.Regex.Matches(text, @"(?:[ELMDW]?\d+(?:[.,]\d+)*%?|.)[、，。！？：）」]*"))
        {
            string part = match.Value;
            if (line.Length > 0 && GetThemeDefaultFont().GetStringSize(line + part, fontSize: AccessSize(size)).X > width)
            {
                if (++row >= limit) { Words(line.TrimEnd()[..^1] + "…", x, y, size, color); return; }
                Words(line, x, y, size, color);
                y += Math.Max(size + 6, AccessSize(size) + 2);
                line = "";
            }
            line += part;
        }
        Words(line, x, y, size, color);
    }

    private void DrawDecision()
    {
        float x = Inspector + 22, right = Size.X - 22;
        Words(_world.Regions(2)[Area].Name, x, Top + 36, 23, White);
        if (Selected is not {} row)
        {
            Words("本区没有聚落", x, Top + 100, 17, Faint);
            Words("点击地图标记或选择左侧文明。", x, Top + 146, 14, White);
            return;
        }
        Words($"{Shown.Civilizations[_focus].Name}   /   {(Settled ? "已结算" : "年末预演")}", right, Top + 37, 13, Aqua, true);
        Rule(x, Top + 66, right);
        if (_trace > 0 && Shown.Events.FirstOrDefault(e => e.Id == _trace) is {} detail)
        {
            DrawCauses(row, detail);
            return;
        }
        Pair("人口变化", $"{row.Population:N0}  →  {row.FinalPopulation:N0} 人", 92);
        Pair("生 / 死     迁入 / 迁出", $"{row.Births} / {row.Deaths}     {row.Incoming} / {row.Outgoing}", 121);
        Rule(x, Top + 145, right);
        Pair("期初存粮   /   当年收成", $"{row.Initial}   /   {row.Harvest}", 170);
        if (row.FoodReceived + row.FoodSent > 0)
            Pair("赐粮 / 互助 / 需求", $"{row.Aid}  /  {row.FoodReceived - row.FoodSent:+0;-0;0}  /  {row.Demand}", 198, Aqua);
        else Pair("当年援粮   /   口粮需求", $"{row.Aid}   /   {row.Demand}", 198);
        Pair("开仓用粮   /   剩余库存", $"{row.Used}   /   {row.Remaining}", 226, Gold);
        string reserve = row.Demand == 0 ? "次年开始生产" : $"余粮可供 {(double)row.Remaining / row.Demand:0.0} 年";
        Pair(reserve, row.Shortage == 0 ? "口粮充足" : $"缺 {row.Shortage} 粮", 254, row.Shortage > 0 ? Rose : Aqua);
        Rule(x, Top + 279, right);
        string choice = row.Outgoing > 0 ? $"{row.Outgoing} 人迁往{_world.Regions(2)[row.TargetId].Name}" : row.Choice.Name;
        Words(choice, x, Top + 309, 19, Gold);
        Words($"{row.Choice.Score:0.#} 分", right, Top + 309, 14, White, true);
        Wrap(row.Choice.Reason, x, Top + 341, 274, 14, White, 2);
        Words($"备选   {row.Alternative.Name}", x, Top + 401, 15, Faint);
        Words(row.Alternative.Available ? $"{row.Alternative.Score:0.#} 分" : "条件不符", right, Top + 401, 14, Faint, true);
        Wrap(row.Alternative.Reason, x, Top + 431, 274, 14, Faint, 3);
    }

    private void DrawCauses(SettlementReport row, HistoryEvent detail)
    {
        float x = Inspector + 22;
        Words($"{Code(detail.Id)}   {EventLabel(detail)}", x, Top + 94, 18, Gold);
        Wrap(detail.Text, x, Top + 125, 274, 14, White, 3);
        var events = Shown.Events.ToDictionary(e => e.Id);
        var visited = new HashSet<long>();
        var inputs = new SortedSet<long>();
        void Collect(HistoryEvent e)
        {
            if (!visited.Add(e.Id)) return;
            foreach (long id in e.Influences) inputs.Add(id);
            foreach (long id in e.Causes) Collect(events[id]);
        }
        Collect(detail);
        Rule(x, Top + 190, Size.X - 22);
        Words(detail.Kind is "Balance" or "Shortage" ? "收支输入" : "直接触发", x, Top + 216, 14, Aqua);
        var causes = detail.Causes.Select(id => $"{Code(id)}  {events[id].Text}");
        Wrap(detail.Causes.Count == 0 ? "基础环境读数，见下方输入。" : string.Join("  ", causes),
            x, Top + 246, 274, 14, White, 3);
        Words("共同影响", x, Top + 322, 14, Aqua);
        float line = 350;
        foreach (var id in inputs.Take(4))
        {
            var input = events[id];
            string t = input.Kind == "Natural" ? $"{Code(id)}  岁灯自然系数  {input.OldValue:F2} → {input.Value:F2}"
                : $"{Code(id)}  {input.Text}";
            float px = GetThemeDefaultFont().GetStringSize(t, fontSize: AccessSize(14)).X;
            Words(t, x, Top + line, px <= 274 ? 14 : 12, White, false, 274);
            line += 26;
        }
        if (inputs.Count == 0) Words("无已确认的共同输入", x, Top + line, 14, Faint);
        Words($"受光 {row.Climate.Flux:F3}   ·   温标 {row.Climate.Temperature:F2}   ·   收成 {row.Harvest}", x, Top + 473, 13, Blue);
    }
}
