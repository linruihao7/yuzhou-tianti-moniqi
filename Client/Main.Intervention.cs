using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private bool LocalEdit => _preview is { IsSeed: true } or { IsInspire: true } or { IsAid: true } or { IsSignal: true };
    private Settlement[] Residents => !_surface || !IsPlanet ? [] :
        _world.Settlements.Where(s => s.PlanetId == Planet && s.RegionId == Area && s.Population > 0)
            .OrderByDescending(s => s.CivId == _focus).ThenBy(s => s.CivId).ToArray();

    private void BeginLocal(bool signal)
    {
        if (Locked || !_surface || !IsPlanet) return;
        var household = Residents.FirstOrDefault();
        if (!signal && household == null) return;
        if (!signal && _world.HasPaths){ReturnToVista();PathAction("tab4");return;}
        _notice = "";
        FreezeForEdit();
        if (signal) _preview = _world.PreviewSignal(_body, Area, 0);
        else
        {
            _slider.Step = 1;
            _slider.MaxValue = 200;
            _slider.MinValue = 1;
            _slider.SetValueNoSignal(60);
            _preview = _world.PreviewAid(household!.CivId, Area, 60);
        }
        Refresh();
    }

    private void Pattern(int pattern)
    {
        if (_preview is not { IsSignal: true } p) return;
        _preview = _world.PreviewSignal(p.TargetId, p.RegionId, pattern);
        Refresh();
    }

    private void Nudge(int step)
    {
        if (_preview is { IsSignal: true } p) Pattern((p.Pattern + step + 3) % 3);
        else if (_preview is not ({ IsSeed: true } or { IsInspire: true })) _slider.Value += _slider.Step * step;
    }

    private void AddLocalButtons(Action<string, Action, string> add)
    {
        add("aid", () => BeginLocal(false), "");
        add("signal", () => BeginLocal(true), "");
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            add("pattern" + i, () => Pattern(index), "选择光序 " + World.SignalPatterns[i]);
        }
        add("dim", () => ChangeAccess(1, !ReduceFlash), "开启时使用静态标记显示节奏，和设置页同步");
        add("recipient", () =>
        {
            if (_preview is not { IsAid: true } p) return;
            var other = Residents.First(s => s.CivId != p.CivId);
            _preview = _world.PreviewAid(other.CivId, Area, p.Amount);
            Refresh();
        }, "在本区共同居住的两个文明中切换收粮人");
        add("findPeople", () =>
        {
            if (Locked || _world.Settlements.Count == 0) return;
            LiveYear();
            if (MultiWorld || LifeView) { OpenLife(true); return; }
            _focus = _world.Settlements[0].CivId;
            _region[2] = _world.Settlements[0].RegionId;
            OpenCouncil();
        }, "前往有人居住的聚落");
    }

    private void LocalKeys(float x)
    {
        bool inhabited = Residents.Length > 0;
        KeyAt("aid", _world.HasPaths?"粮箱":"赐粮", 164, End + 17, 71, 44, 4, !Locked && inhabited);
        KeyAt("signal", "发光", 240, End + 17, 71, 44, 4, !Locked && _surface);
        BioTools(inhabited);
        _keys["aid"].TooltipText = _world.HasPaths?"投放粮箱，居民取回后入库":inhabited ? "给本区聚落投放 1 至 200 粮，计入当前年" :
            "需要有居民的地表区域，可点定位聚落";
        _keys["signal"].TooltipText = _surface ? "给本区发出光序，空区也可照亮" : "先打开行星地表，选择要照亮的区域";
        if (_surface && !Locked && !inhabited && _world.Settlements.Count > 0 && !LifeView && !MultiWorld)
            KeyAt("findPeople", "定位聚落", Inspector - (Council ? 464 : 252), Top + 7, 90, 34, 1);
        if (_preview is { IsSignal: true } signal)
        {
            for (int i = 0; i < 3; i++)
                KeyAt("pattern" + i, World.SignalPatterns[i], x + i * 94, Top + 103, 86, 39, signal.Pattern == i ? 1 : 3);
            KeyAt("dim", _atlas.ReducedFlash ? "减少闪光    开" : "减少闪光    关", x, Top + 438, 140, 35, _atlas.ReducedFlash ? 1 : 3);
        }
        if (_preview is { IsAid: true } && Residents.Length > 1)
            KeyAt("recipient", "换收粮人", x + 179, Top + 16, 95, 34, 3);
    }

    private void LocalPanel(Preview p)
    {
        if (p.IsInspire || p.IsSeed) { DrawBioTool(p); return; }
        float x = Inspector + 22, far = Size.X - 22;
        string place = _world.Regions(p.TargetId)[p.RegionId].Name;
        Words($"{place}  /  {(p.IsAid ? "赐粮" : "发光")}预览", x, Top + 32, 18, Aqua);
        if (p.IsAid)
        {
            var row = Estimate(p).Rows.First(r => r.CivId == p.CivId && r.RegionId == p.RegionId);
            var before = Estimate().Rows.First(r => r.CivId == p.CivId && r.RegionId == p.RegionId);
            Words("本次投放   1 – 200", x, Top + 80, 14, Faint);
            Words($"+ {p.Amount} 粮", far, Top + 77, 24, Gold, true);
            Pair($"第 {_world.Year} 年收粮人", $"{_world.Civilizations[p.CivId].Name}人  /  {place}", 231, Aqua);
            Pair("实时库存", $"{p.OldValue:N0}  →  {p.Value:N0} 粮", 266, Gold);
            Pair("仅靠现粮可供", $"{p.OldValue / row.Demand:0.00}  →  {p.Value / row.Demand:0.00} 年", 298);
            Rule(x, Top + 325, far);
            Pair("本年收成  /  需求", $"{row.Harvest}  /  {row.Demand}", 355);
            static string Balance(SettlementReport r) => r.Shortage > 0 ? $"缺 {r.Shortage}" : $"余 {r.Remaining}";
            Pair("年末估算", $"{Balance(before)}  →  {Balance(row)}", 390, row.Shortage > 0 ? Rose : Aqua);
            Wrap("确认后立即入库，计入今年援粮。下一年若仍严寒，聚落可能再度缺粮。", x, Top + 438, 274, 14, Faint, 3);
            return;
        }
        Words($"第 {_world.Year} 年   ·   仅照亮{_world.Bodies[p.TargetId].Name}的{place}", x, Top + 72, 14, Faint);
        float cursor = x;
        foreach (char pulse in World.SignalPatterns[p.Pattern] == "三短" ? "短短短" : World.SignalPatterns[p.Pattern])
        {
            float width = pulse == '长' ? 66 : 24;
            DrawRect(new Rect2(cursor, Top + 172, width, 5), Aqua);
            cursor += width + 12;
        }
        Pair("目击范围", p.WitnessCount == 0 ? "本区无人居住" : $"本区 {p.WitnessCount} 个文明", 219, p.WitnessCount > 0 ? Aqua : Gold);
        Rule(x, Top + 249, far);
        Words("当地口述", x, Top + 278, 16, White);
        var memory = _world.Memories.LastOrDefault(m => m.PlanetId == p.TargetId && m.RegionId == p.RegionId);
        Wrap(memory == null ? "这里尚未留下闪光的记录。" : $"第 {memory.Year} 年  ·  {memory.Text}", x, Top + 310, 274, 14, Blue, 3);
        Wrap(p.WitnessCount > 0 ? "同年同地重复的光序只记一次。居民可能会将闪光当作自然天象。" :
            "光仍然会照亮本区。这里已经没有目击者，只有你能查到这次操作。", x, Top + 380, 274, 14, Faint, 3);
    }
}
