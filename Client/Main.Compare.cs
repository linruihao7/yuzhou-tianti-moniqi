using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private int _compareCiv, _diffIndex;
    private ComparisonResult? _comparison;
    private bool _temporaryAlignment;
    private bool CanCompare => _leftSlot is { Valid: true } && _rightSlot is { Valid: true }
        && _leftSlot.RevisionId != _rightSlot.RevisionId;

    private void PinSlot(bool left)
    {
        if (left) _leftSlot = _picked;
        else _rightSlot = _picked;
        Say(CanCompare ? "两份历史已选好，可打开同年对照。" : "请再选择另一份历史，设到另一侧。");
        Refresh();
    }

    private void ComparePair(bool align)
    {
        _comparison = null;
        _temporaryAlignment = false;
        _diffIndex = 0;
        Say("");
        if (!CanCompare) return;
        try
        {
            var a = _leftSlot!;
            var b = _rightSlot!;
            _comparison = Comparison.CompareSlots(Store, a, b, align);
            _temporaryAlignment = _comparison.Aligned && align && a.Seconds != b.Seconds;
            if (!_comparison.Aligned) Say(_comparison.Message, true);
        }
        catch (Exception error) when (DiskProblem(error))
        {
            Say("暂时不能对照。" + error.Message, true);
        }
    }

    private void CycleHistory(bool left)
    {
        var other = left ? _rightSlot : _leftSlot;
        var current = left ? _leftSlot : _rightSlot;
        var choices = _slots.Where(s => s.Valid && !s.IsBackup && s.Kind != "Auto" &&
            s.RevisionId != other?.RevisionId).ToArray();
        if (choices.Length == 0) { Say("请在存档页选择其他历史。", true); Refresh(); return; }
        int next = (Array.FindIndex(choices, s => s.RevisionId == current?.RevisionId) + 1) % choices.Length;
        if (left) _leftSlot = choices[next];
        else _rightSlot = choices[next];
        ComparePair(false);
        Refresh();
    }

    private void AddCompareButtons(Action<string, Action, string> add)
    {
        add("align", () => { ComparePair(!_temporaryAlignment); Refresh(); }, "只推进较早分支的临时副本，原文件不变");
        add("choosePair", () => SwitchShelf(Shelf.Saves), "回到存档页设置两侧");
        add("cycleLeft", () => CycleHistory(true), "切换左侧命名档或分支");
        add("cycleRight", () => CycleHistory(false), "切换右侧命名档或分支");
        add("metric0", () => { _compareCiv = 0; Refresh(); }, "查看第一个文明席位的聚落");
        add("metric1", () => { _compareCiv = 1; Refresh(); }, "查看第二个文明席位的聚落");
        add("prevDiff", () => { _diffIndex--; Refresh(); }, "上一项不同操作或设置");
        add("nextDiff", () => { _diffIndex++; Refresh(); }, "下一项不同操作或设置");
        add("replayLeft", () => StartReplay(_leftSlot), "重放左侧原始存档");
        add("replayRight", () => StartReplay(_rightSlot), "重放右侧原始存档");
    }

    private void CompareKeys(float x, float y)
    {
        KeyAt("choosePair", "选择存档", x, y + 103, 118, 38, 3);
        KeyAt("samples", "生成十年样档", x + 981, y + 103, 159, 38, 1);
        if (_comparison == null) return;
        KeyAt("cycleLeft", "换一份", x + 346, y + 174, 88, 34, 3);
        KeyAt("cycleRight", "换一份", x + 1032, y + 174, 88, 34, 3);
        if (!_comparison.Aligned)
        {
            KeyAt("align", "推进较早分支的副本    →", x + 410, y + 465, 320, 48, 2);
            return;
        }
        bool natural = _comparison.Left.Primordial || _comparison.Right.Primordial ||
            _comparison.Left.Settings.Interstellar || _comparison.Right.Settings.Interstellar;
        KeyAt("metric0", natural ? "席位一" : "白湾", x + 473, y + 174, 90, 34, _compareCiv == 0 ? 1 : 3);
        KeyAt("metric1", natural ? "席位二" : "石脊", x + 576, y + 174, 90, 34, _compareCiv == 1 ? 1 : 3);
        if (_temporaryAlignment) KeyAt("align", "撤销对齐", x + 130, y + 103, 110, 38, 3);
        KeyAt("replayLeft", "重放左档", x + 22, y + 441, 120, 32, 3);
        KeyAt("replayRight", "重放右档", x + 998, y + 441, 120, 32, 3);
        int count = _comparison.Differences.Count;
        if (count > 1)
        {
            KeyAt("prevDiff", "‹", x + 1027, y + 588, 40, 36, 3, _diffIndex > 0);
            KeyAt("nextDiff", "›", x + 1077, y + 588, 40, 36, 3, _diffIndex < count - 1);
        }
    }

    private void DrawCompare(float x, float y)
    {
        if (_comparison is not {} pair)
        {
            Words("把两份历史放到同一个时刻", x + 270, y + 281, 26, White);
            Wrap("在存档页依次选中两份存档，分别设为左侧和右侧。也可以生成十年样档，观察调轨后再赐粮会改变什么。",
                x + 270, y + 345, 575, 17, Faint, 5);
            return;
        }
        string status = _temporaryAlignment ? "临时副本已对齐" : "同一结算时刻";
        string at = pair.Left.Primordial || pair.Right.Primordial ? $"星系年龄 {SpanText(pair.Left.Seconds)}" : pair.Left.Seconds % World.YearSeconds == 0 && pair.Left.Reports.Count > 0
            ? $"已结算 {pair.Left.Reports.Count} 年  ·  新年起点" : When(pair.Left.Seconds);
        Words(pair.Aligned ? $"{status}    /    {at}" : "时间不一致    /    等待对齐", x + 345, y + 122, 16, pair.Aligned ? Aqua : Gold);
        void Side(float a, SaveSlot slot, World current, Color ink)
        {
            DrawRect(new(a, y + 157, 454, 330), Panel);
            DrawRect(new(a, y + 157, 454, 3), ink);
            Words(Clip(slot.Name, 307, 18), a + 22, y + 192, 18, ink);
            string time = $"原档  {When(slot)}  {slot.Seconds % World.DaySeconds} 秒";
            if (_temporaryAlignment && slot.Seconds < pair.Left.Seconds)
                time += $"   →   副本  {When(current)}  {pair.Left.Seconds % World.DaySeconds} 秒";
            Words(time, a + 22, y + 226, 13, Faint, false, 412);
            Rule(a + 18, y + 249, a + 436);
        }
        Side(x, _leftSlot!, pair.Left, Gold);
        Side(x + 686, _rightSlot!, pair.Right, Blue);
        if (!pair.Aligned)
        {
            DrawRect(new(x + 115, y + 279, 910, 165), Ink);
            Words("先对齐时间，再比较人口和粮食", x + 381, y + 319, 21, White);
            Wrap("两份原档都不会改变。将较早一侧复制到内存，按现有环境自动结算至较晚一侧的同一秒，不追加其他干涉。", x + 243, y + 373, 657, 16, Faint, 3);
            return;
        }
        var a = pair.LeftMetrics[_compareCiv];
        var b = pair.RightMetrics[_compareCiv];
        void MetricRow(int n, string label, int l, int r, string unit)
        {
            float line = y + 275 + 40 * n;
            Words($"{l:N0} {unit}", x + 427, line, 19, Gold, true);
            Words($"{r:N0} {unit}", x + 713, line, 19, Blue);
            Words(label, x + 484, line, 14, Faint);
            Words($"{(long)r - l:+#,0;-#,0;0}", x + 659, line, 15, l == r ? Faint : Aqua, true);
        }
        Words("指标", x + 484, y + 230, 13, Faint);
        Words("右减左", x + 659, y + 230, 13, Faint, true);
        MetricRow(0, "人口", a.Population, b.Population, "人");
        MetricRow(1, "库存", a.Stock, b.Stock, "粮");
        MetricRow(2, "缺粮", a.ShortageYears, b.ShortageYears, "年");
        MetricRow(3, "累计迁出", a.Migrated, b.Migrated, "人次");
        MetricRow(4, "异常记录", a.Anomalies, b.Anomalies, "条");
        void LocalGrain(World world, float column)
        {
            var state = world.Development(_compareCiv);
            string label = state.Stage == "未定居" ? $"岬海 · {Stages[(int)world.Life(2).Stage]}" :
                $"{world.Civilizations[_compareCiv].Name} · {CityAges.Name(world,_compareCiv)} · {state.Materials} 材料";
            var contact = world.RadioRelations;
            string info = world.Messages.Count == 0 ? world.Primordial ? label : "各地独立供粮" :
                $"异星信任 {contact.Trust}    警戒 {contact.Alert}";
            Words(info, column, y + 273, 14, Faint);
            var settlements = world.Settlements.Where(s => s.CivId == _compareCiv).ToArray();
            for (int i = 0; i < settlements.Length && i < 5; i++)
            {
                var s = settlements[i];
                Words($"{world.Regions(s.PlanetId)[s.RegionId].Name}  {s.Stock:N0} 粮", column, y + 307 + i * 27, 15, White);
            }
            if (settlements.Length == 0) Words("无聚落", column, y + 307, 15, Faint);
        }
        LocalGrain(pair.Left, x + 22);
        LocalGrain(pair.Right, x + 893);
        Words("首个分歧", x + 14, y + 516, 15, Gold);
        Wrap(pair.FirstDifference, x + 136, y + 516, 998, 14, White, 2);
        Words("当前差异", x + 14, y + 558, 15, Blue);
        Wrap(pair.LastDifference, x + 136, y + 558, 998, 14, White, 2);
        int count = pair.Differences.Count;
        Words(count < 2 ? "不同输入" : $"输入 {_diffIndex + 1}/{count}", x + 14, y + 603, 14, Aqua);
        string inputs = count switch
        {
            0 => "未发现操作或开局差异。",
            1 when pair.Left.Settings.Interstellar || pair.Right.Settings.Interstellar =>
                "两份历史只有上面这一项输入不同。可重放两档，核对最初来信和议会在年末的决定。",
            1 => "两份历史只有上面这一项输入不同。各聚落分别结算，别处的余粮不会自动填补本地缺口。",
            _ => pair.Differences[_diffIndex]
        };
        Wrap(inputs, x + 136, y + 603, 874, 14, White, 2);
        if (count > 1) Words("存在多项不同输入，无法据此将结果归因于单一操作。", x + 136, y + 646, 13, Gold);
    }
}
