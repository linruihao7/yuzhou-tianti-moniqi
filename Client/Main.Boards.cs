using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private enum Board { None, Lab, Report, Chronicle, Archive, SnapshotError, Origins, Industry, JumpLife, Relay, Radio, Access }
    private sealed record Opening(string Label, double Radius, CivSettings Rules);
    private static readonly Opening[] Winters =
    [
        new("白湾寒潮", 1, new()),
        new("实验 A", 1, new(false)),
        new("实验 B", 1.08, new(false)),
        new("实验 C", 1.08, new(false, BayAid: 60))
    ];
    private Opening _opening = Winters[0], _draft = Winters[0];
    private Board _board;
    private bool _resume;
    private string _replayNote = "";
    private int _reportIndex;
    private bool _plotStocks;
    private float Margin => (Size.X - 1140) * .5f;
    private float Offset => (Size.Y - 720) * .5f;
    private static readonly string[] Knobs = ["轨道半径", "南谷人口上限", "白湾初始库存", "石脊初始库存",
        "白湾迁徙倾向", "石脊迁徙倾向", "白湾首年援粮", "石脊首年援粮"];
    private static readonly string[] Trials = ["白湾寒潮", "A   自然变暗", "B   调远岬海", "C   调远并援粮"];

    private World CreateWinter(Opening opening)
    {
        var copy = new World(_world.Seed, opening.Rules) { OpeningRadius = opening.Radius };
        if (Math.Abs(opening.Radius - 1) > 1e-8 && !copy.Confirm(copy.PreviewOrbit(2, opening.Radius)))
            throw new InvalidOperationException("开局轨道无效");
        return copy;
    }

    private sealed record FirstWinter(int Moved, int Bay, int Ridge);
    private FirstWinter? _previousWinter;

    private void BeginWinter(Opening opening)
    {
        if (UseEcology && opening.Rules.NaturalPopulation)
            opening = opening with { Rules = opening.Rules with { Ecological = true, LegacyYears = 0, Frontier = UseFrontier, FrontierYears = 0 } };
        if(UseChapters && opening.Rules.NaturalPopulation)
            opening=opening with {Rules=opening.Rules.Extend(World.ReleaseChapter,opening.Rules.Scene)};
        _previousWinter = null;
        if (_opening == opening && _world.Reports.FirstOrDefault() is {} first)
        {
            var bay = first.Rows.First(r => r.CivId == 0 && r.RegionId == 0);
            var ridge = first.Rows.First(r => r.CivId == 1 && r.RegionId == 1);
            _previousWinter = new(bay.Outgoing, bay.Remaining, ridge.Remaining);
        }
        ClearChronicle();
        _lifeView = opening.Rules.Cooperation;
        _world = CreateWinter(opening);
        _activeSlot = null;
        _rewindSlot = null;
        _jumpNotice = "";
        _opening = opening;
        _body = 2;
        _focus = _speed = 0;
        _surface = true;
        _people = !_lifeView;
        _resources = _restart = false;
        _board = Board.None;
        _notice = "";
        _fraction = 0;
        _preview = null;
        LiveYear();
        Array.Clear(_region);
        _atlas.ResetView();
        Refresh();
    }

    private void OpenBoard(Board board)
    {
        if (Locked) return;
        _board = board;
        _resume = !_world.Paused;
        _world.Paused = true;
        _draft = board == Board.Lab && _opening.Rules.Cooperation ? Winters[0] : _opening;
        _replayNote = "";
        _reportIndex = Council && Settled ? _yearView : _world.Reports.Count;
        _plotStocks = !_world.Settings.NaturalPopulation;
        Refresh();
    }

    private void CloseBoard()
    {
        _world.Paused = !_resume;
        ReleaseViews();
        ClearPending();
        if (_board == Board.Chronicle) _returnEntry = null;
        _board = Board.None;
        Refresh();
    }

    private void SetTrial(Opening trial)
    {
        _draft = Winters.FirstOrDefault(w => w.Rules == trial.Rules && w.Radius == trial.Radius)
            ?? trial with { Label = "自定" };
        _replayNote = "";
        Refresh();
    }

    private void Tune(int number, int direction)
    {
        CivSettings c = _draft.Rules;
        int Delta(int value, int step, int max) => Math.Clamp(value + direction * step, 0, max);
        double Shift(double value, double increment, double min, double max) =>
            Math.Clamp(Math.Round(value + direction * increment, 2), min, max);
        var updated = number switch
        {
            1 => c with { ValleyCapacity = Delta(c.ValleyCapacity, 60, 1200) },
            2 => c with { BayStock = Delta(c.BayStock, 6, 600) },
            3 => c with { RidgeStock = Delta(c.RidgeStock, 6, 600) },
            4 => c with { BayPreference = Shift(c.BayPreference, .05, 0, 1) },
            5 => c with { RidgePreference = Shift(c.RidgePreference, .05, 0, 1) },
            6 => c with { BayAid = Delta(c.BayAid, 10, 200) },
            7 => c with { RidgeAid = Delta(c.RidgeAid, 10, 200) },
            _ => c
        };
        SetTrial(_draft with { Rules = updated, Radius = number == 0 ? Shift(_draft.Radius, .01, .70, 1.47) : _draft.Radius });
    }

    private void RepeatTrial()
    {
        // Deliberately use independent worlds. Never advance the run visible behind this page.
        var copies = Enumerable.Range(0, 3).Select(_ => CreateWinter(_draft)).ToArray();
        foreach (var copy in copies) copy.Step(10 * World.YearSeconds);
        var reference = copies[0];
        if (!copies.All(w => w.AnnualDigests.SequenceEqual(reference.AnnualDigests)))
            _replayNote = "重演结果不同，请核对年度摘要";
        else
        {
            var first = reference.Reports[0];
            var bay = first.Rows.First(r => r.CivId == 0 && r.RegionId == 0);
            var ridge = first.Rows.First(r => r.CivId == 1 && r.RegionId == 1);
            _replayNote = $"三次重演逐年一致   ·   首年白湾迁出 {bay.Outgoing} 人，余 {bay.Remaining} 粮，石脊余 {ridge.Remaining} 粮   ·   十年摘要 {reference.Digest()[..12]}";
        }
        Refresh();
    }

    private void AddBoardButtons(Action<string,Action,string> add)
    {
        add("lab", () => OpenBoard(Board.Lab), "设置对照实验或复核同一种子的 10 年重演");
        add("report", () => OpenBoard(Board.Report), "对比两文明的存续情况与已结算人口曲线");
        add("exitBoard", CloseBoard, "返回原局，保持此前速度");
        add("startTrial", () => BeginWinter(_draft), "清空本局，从同一颗种子开始新实验");
        add("repeat", RepeatTrial, "在三个副本各模拟 10 年，逐年比较状态摘要");
        add("births", () => SetTrial(_draft with { Rules = _draft.Rules with { NaturalPopulation = !_draft.Rules.NaturalPopulation } }),
            "关闭后只计算迁入迁出，方便核对固定样例");
        add("exchange", () =>
        {
            var c = _draft.Rules;
            SetTrial(_draft with { Rules = c with { BayStock = c.RidgeStock, RidgeStock = c.BayStock,
                BayPreference = c.RidgePreference, RidgePreference = c.BayPreference } });
        }, "仅交换储备与迁徙偏好，检验决定是否随条件变化");
        for (int i = 0; i < Winters.Length; i++)
        {
            int index = i;
            add($"trial{index}", () => SetTrial(Winters[index]), Trials[index]);
        }
        for (int i = 0; i < Knobs.Length; i++)
        {
            int k = i;
            add($"less{k}", () => Tune(k, -1), "减少" + Knobs[k]);
            add($"more{k}", () => Tune(k, 1), "增加" + Knobs[k]);
        }
        add("earlier", () => { _reportIndex--; Refresh(); }, "上一份年报");
        add("later", () => { _reportIndex++; Refresh(); }, "下一份年报");
        add("firstYear", () => { _reportIndex = 1; Refresh(); }, "第一年");
        add("latest", () => { _reportIndex = _world.Reports.Count; Refresh(); }, "最近一年");
        add("chartPeople", () => { _plotStocks = false; Refresh(); }, "查看两文明的人口曲线");
        add("chartStocks", () => { _plotStocks = true; Refresh(); }, "各文明全部聚落的期末库存");
        add("reportMap", () =>
        {
            _board = Board.None;
            _world.Paused = true;
            _trace = 0;
            _yearView = _reportIndex;
            if (MultiWorld) { LiveYear(); OpenLife(true); }
            else OpenCouncil();
        }, "在原地表查看当年迁徙与开仓，世界时间不变");
    }

    private void BoardKeys()
    {
        float x = Margin, y = Offset;
        if (_board == Board.SnapshotError) { ErrorKeys(x, y); return; }
        if (_board == Board.Archive) { ArchiveKeys(x, y); return; }
        KeyAt("exitBoard", "返回    Esc", x + 1010, y + 35, 130, 40, 3);
        if (_board == Board.Access) { AccessKeys(x, y); return; }
        if (_board == Board.Radio) { RadioKeys(x, y); return; }
        if (_board == Board.Relay) { RelayKeys(x, y); return; }
        if (_board is Board.Origins or Board.Industry or Board.JumpLife) { EraKeys(x, y); return; }
        if (_board == Board.Chronicle) { ChronicleKeys(x, y); return; }
        if (_board == Board.Lab)
        {
            for (int i = 0; i < Winters.Length; i++)
                KeyAt($"trial{i}", Trials[i], x + i * 289, y + 120, 273, 48, _draft == Winters[i] ? 1 : 3);
            for (int i = 0; i < Knobs.Length; i++)
            {
                float a = x + i % 2 * 581, b = y + 212 + i / 2 * 62;
                KeyAt($"less{i}", "−", a + 313, b, 39, 36, 3);
                KeyAt($"more{i}", "+", a + 490, b, 39, 36, 3);
            }
            KeyAt("births", _draft.Rules.NaturalPopulation ? "自然人口变化   开" : "自然人口变化   关",
                x + 23, y + 469, 202, 40, _draft.Rules.NaturalPopulation ? 1 : 3);
            KeyAt("exchange", "交换储粮与迁徙倾向", x + 596, y + 469, 212, 40, 3);
            KeyAt("repeat", "三次重演  ·  各十年", x + 645, y + 619, 231, 51, 3);
            KeyAt("startTrial", "按参数重新开局    →", x + 892, y + 619, 248, 51, 2);
        }
        else
        {
            int last = _world.Reports.Count;
            KeyAt("chartPeople", "人口", x + 608, y + 36, 80, 38, _plotStocks ? 3 : 1);
            KeyAt("chartStocks", "库存", x + 696, y + 36, 80, 38, _plotStocks ? 1 : 3);
            KeyAt("firstYear", "首年", x, y + 618, 85, 44, 3, _reportIndex > 1);
            KeyAt("earlier", "上一年", x + 98, y + 618, 100, 44, 3, _reportIndex > 1);
            KeyAt("later", "下一年", x + 212, y + 618, 100, 44, 3, _reportIndex < last);
            KeyAt("latest", "最近", x + 325, y + 618, 85, 44, 3, _reportIndex < last);
            KeyAt("reportMap", MultiWorld ? "回到当前聚落   →" : last == 0 ? "查看年末预演   →" : "回看当年地表   →", x + 910, y + 618, 230, 44, 2);
        }
    }

    private void DrawBoard()
    {
        float x = Margin, y = Offset;
        if (_board == Board.SnapshotError) { DrawSnapshotError(x, y); return; }
        if (_board == Board.Archive) { DrawArchive(x, y); return; }
        if (_board == Board.Access) { DrawAccess(x, y); return; }
        if (_board == Board.Radio) { DrawRadio(x, y); return; }
        if (_board == Board.Relay) { DrawRelay(x, y); return; }
        if (_board is Board.Origins or Board.Industry or Board.JumpLife) { DrawEra(x, y); return; }
        if (_board == Board.Chronicle) { DrawChronicle(x, y); return; }
        bool lab = _board == Board.Lab;
        DrawRect(new Rect2(x, y + 34, 4, 44), Aqua);
        Words(lab ? "寒潮复现" : "文明生存报告", x + 21, y + 53, 27, White);
        Words(lab ? "在同一场寒潮中改变条件，比较两地的选择。" :
            _reportIndex == 0 ? "开局数据   ·   首次年结后生成趋势" : $"第 {_reportIndex} 年末   /   已结算 {_world.Reports.Count} 年",
            x + 263, y + 56, 16, Faint);
        Words($"种子  {_world.Seed}", x + 976, y + 55, 14, Aqua, true);
        if (lab) DrawLab(x, y);
        else DrawReport(x, y);
    }

    private void DrawLab(float x, float y)
    {
        CivSettings c = _draft.Rules;
        string[] values = [$"{_draft.Radius:F2}", $"{c.ValleyCapacity} 人", $"{c.BayStock} 粮",
            $"{c.RidgeStock} 粮", $"{c.BayPreference:P0}", $"{c.RidgePreference:P0}", $"{c.BayAid} 粮", $"{c.RidgeAid} 粮"];
        for (int col = 0; col < 2; col++)
            DrawRect(new Rect2(x + col * 581, y + 190, 559, 340), Panel);
        for (int i = 0; i < Knobs.Length; i++)
        {
            float a = x + i % 2 * 581, b = y + 230 + i / 2 * 62;
            Words(Knobs[i], a + 25, b, 17, White);
            float length = GetThemeDefaultFont().GetStringSize(values[i], fontSize: AccessSize(18)).X;
            Words(values[i], a + 421 - length / 2, b, 18, i >= 6 ? Gold : Aqua);
            Rule(a + 22, b + 31, a + 532);
        }
        Words(c.NaturalPopulation ? "足粮增 1%   ·   连饿两年起减 5%" : "仅迁入、迁出会改变人口", x + 249, y + 489, 14, Faint);
        Words("检验两地的选择是否随条件改变", x + 834, y + 489, 14, Faint);
        Words(_replayNote.Length == 0 ? "A、B、C 按固定人口算例重现。重演使用三个独立副本，不影响当前世界。" : _replayNote,
            x, y + 565, 16, _replayNote.Length == 0 ? Faint : Aqua);
        Rule(x, y + 595, x + 1140);
        Words($"所选方案    {_draft.Label}    /    前两年自然系数 0.94", x, y + 632, 16, White);
        Words("重新开局会替换当前世界与本局记录。返回可放弃更改。", x, y + 661, 14, Gold);
    }

    private void DrawReport(float x, float y)
    {
        var report = _reportIndex == 0 ? null : _world.Reports[_reportIndex - 1];
        var all = report?.Civilizations ?? _world.Civilizations;
        foreach (var civ in all)
        {
            float a = x + civ.Id * 580;
            var color = civ.Id == 0 ? Gold : Blue;
            DrawRect(new Rect2(a, y + 115, 560, 462), Panel);
            Words(civ.Name, a + 26, y + 152, 23, color);
            Words(civ.Alive ? $"存续   /   {civ.SettlementCount} 处聚落" : _world.Primordial && !_world.Ruins.Any(r => r.CivId == civ.Id && r.Year <= _reportIndex) ? "尚未定居" : "已消亡", a + 532, y + 152, 15, civ.Alive ? Aqua : Rose, true);
            Rule(a + 26, y + 182, a + 532);
            var rows = report?.Rows.Where(r => r.CivId == civ.Id).ToArray() ?? [];
            void Count(int column, string label, string num)
            {
                float p = a + 26 + column * 176;
                Words(label, p, y + 209, 14, Faint);
                Words(num, p, y + 247, 24, White);
            }
            Count(0, "总人口", $"{civ.Population:N0} 人");
            Count(1, "库存", $"{civ.Stock:N0} 粮");
            Count(2, "累计迁出", $"{civ.Migrated:N0} 人次");
            string measure = _plotStocks ? "库存" : "人口";
            // 空席位被不同星球重新使用时，从这支文明的定居时刻开始画线。
            var start = _world.Primordial && report != null
                ? _world.EvolutionLog.LastOrDefault(e => e.Kind == "Settle" && e.CivId == civ.Id && e.Seconds < report.EndSeconds)
                : null;
            int first = start == null ? 0 : _world.SocietyYearAt(start.Seconds) - 1;
            string range = first == 0 ? $"开局至第 {_reportIndex} 年" : $"第 {first + 1} 至 {_reportIndex} 年";
            Words($"{measure}变化    {range}", a + 26, y + 300, 14, Faint);
            var bounds = new Rect2(a + 26, y + 334, 506, 104);
            for (int j = 0; j <= 2; j++) Rule(bounds.Position.X, bounds.Position.Y + j * 52, bounds.End.X);
            int spanYears = _reportIndex - first;
            int count = Math.Min(506, spanYears);
            var values = new int[count + 1];
            var founding = _world.Reports.ElementAtOrDefault(first)?.Rows.FirstOrDefault(r => r.CivId == civ.Id);
            values[0] = _world.Primordial ? (_plotStocks ? founding?.Initial ?? civ.Stock : founding?.Population ?? civ.Population) : !_plotStocks ? 1000 : civ.Id == 0 ? _world.Settings.BayStock : _world.Settings.RidgeStock;
            for (int k = 1; k <= count; k++)
            {
                var sample = _world.Reports[first + (int)((long)k * spanYears / count) - 1].Civilizations[civ.Id];
                values[k] = _plotStocks ? sample.Stock : sample.Population;
            }
            int low = values.Min(), high = values.Max();
            float span = Math.Max(20, high - low);
            var points = new Vector2[count + 1];
            for (int k = 0; k <= count; k++)
                points[k] = bounds.Position + new Vector2(506f * k / Math.Max(count, 1),
                    52 - (values[k] - (low + high) * .5f) / span * 84);
            if (count > 0) DrawPolyline(points, color, 2, true);
            DrawCircle(points[^1], 4, color, true, -1, true);
            Words($"采样范围  {low:N0} – {high:N0} {(_plotStocks ? "粮" : "人")}", a + 532, y + 300, 13, Faint, true);
            Words($"当年收成  {rows.Sum(r => r.Harvest)}     需求  {rows.Sum(r => r.Demand)}     缺口  {rows.Sum(r => r.Shortage)}    ·    累计缺粮  {civ.ShortageYears} 年",
                a + 26, y + 478, 15, White);
            Words($"出生  {rows.Sum(r => r.Births)}    死亡  {rows.Sum(r => r.Deaths)}    迁入  {rows.Sum(r => r.Incoming)}    迁出  {rows.Sum(r => r.Outgoing)}",
                a + 26, y + 514, 14, Faint);
            string locations = report == null ? (civ.Alive ? civ.Name : "无") : string.Join("、", rows.Where(r => r.FinalPopulation > 0)
                .Select(r => _world.Regions(r.PlanetId)[r.RegionId].Name));
            Words("聚落    " + (locations.Length == 0 ? "无" : locations), a + 26, y + 549, 14, color, false, 509);
        }
        Words(_reportIndex == 0 ? "未结算" : $"年度摘要   {_world.AnnualDigests[_reportIndex - 1][..16]}",
            x + 461, y + 640, 14, Faint);
        Words("各聚落分别结算，余粮不自动跨区调拨。缺口为各地未满足需求之和。", x, y + 692, 14, Faint);
    }
}
