using System;
using System.Collections.Generic;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private readonly HashSet<string> _shown = new();

    private void MakeKeys()
    {
        void Button(string id, Action action, string tip = "")
        {
            var button = new ConsoleKeypad { Name = id, TooltipText = tip };
            _keys.Add(id, button);
            button.Pressed += action;
            AddChild(button);
        }
        foreach (var body in _world.Bodies) Button($"body{body.Id}", () => Pick(body.Id));
        Button("play", () => SetRun(-1), "空格  暂停或继续");
        Button("speed0", () => SetRun(0), "1  每秒推进一天");
        Button("speed1", () => SetRun(1), "2  每秒推进一年");
        Button("speed2", () => SetRun(2), "3  每秒推进十年");
        Button("day", () => Step(World.DaySeconds), "暂停并单步推进一个模拟日");
        Button("year", () => Step(World.YearSeconds), "暂停并单步推进一个模拟年");
        Button("system", () => View(false), "Tab  切换到星图。滚轮缩放，拖动平移，双击天体跟随");
        Button("surface", () => View(true), "Tab  打开行星地表，点击区域查看环境");
        Button("climate", () => { _resources = false; Refresh(); });
        Button("yield", () => { _resources = true; Refresh(); });
        Button("track", () => _atlas.SetFollowing(!_atlas.Following), "F  跟随选中天体");
        Button("fit", _atlas.ResetView, "恢复默认缩放与位置");
        Button("bay", () => { Pick(2); ChooseRegion(0); View(true); });
        Button("orbit", () => Begin(false));
        Button("light", () => Begin(true), "改变岁灯的基础光度，同时影响三颗行星");
        Button("records", () => OpenChronicle(_returnEntry ?? (Council && Settled && _trace > 0 ? Code(_trace) : null)), "查看已发生的事件、当年证据和相关记录");
        AddLocalButtons(Button);
        AddChronicleButtons(Button);
        Button("reset", () => Restart(false), "保留种子，重开当前预设");
        Button("minus", () => Nudge(-1), "←  减少一档");
        Button("plus", () => Nudge(1), "→  增加一档");
        Button("base", () => _slider.Value = _preview!.IsAid ? 10 : 1);
        Button("trial", () => _slider.Value = _preview!.IsAid ? 60 : _preview.IsLight ? .94 : 1.08);
        Button("cancel", () => { if (_restart) Restart(false); else ApplyEdit(false); }, "Esc  取消并返回");
        Button("apply", () => { if (_restart) Restart(true); else ApplyEdit(true); });
        Button("inspect", () => { if (IsPlanet) View(!_surface); else Pick(2); });
        AddCouncilButtons(Button);
        AddBoardButtons(Button);
        AddArchiveButtons(Button);
        AddEraButtons(Button);
        AddRelayButtons(Button);
        AddRadioButtons(Button);
        AddAccessButtons(Button);
        Button("backVista", ReturnToVista, "按 F2 回到观察模式");
    }

    private void KeyAt(string id, string text, float x, float y, float w, float h = 34, int tone = 0,
        bool enabled = true, string sub = "", int disc = -1)
    {
        _shown.Add(id);
        _keys[id].Set(new Rect2(x, y, w, h), text, tone, enabled, sub, disc);
    }

    private void LayoutKeys()
    {
        _shown.Clear();
        _saveName.Visible = _board == Board.Archive && _shelf == Shelf.Saves && _pendingAction.Length == 0;
        if (_board != Board.None)
        {
            _slider.Visible = false;
            BoardKeys();
        }
        else LayoutInstruments();
        foreach (var (id, button) in _keys) if (!_shown.Contains(id)) button.Visible = false;
    }

    private void LayoutInstruments()
    {
        float right = Inspector + 22;
        float t = Size.X - 588;
        if (_stage != null) KeyAt("backVista", "返回观察", t - 312, 17, 90, 36, 1, !Locked);
        else KeyAt("access", "设置  F1", t - 312, 17, 90, 36, 3, !Locked);
        KeyAt("vault", "存档与分支", t - 213, 17, 106, 36, 1, !Locked);
        KeyAt("jump", "事件快进", t - 99, 17, 91, 36, 3, !Locked);
        KeyAt("play", _world.Paused ? "继续" : "暂停", t, 17, 61, 36, 1, !Locked);
        string[] rates = _world.Geological ? ["1 万年", "50 万年", "100 万年"] : ["1 日/秒", "1 年/秒", "10 年/秒"];
        for (int i = 0; i < 3; i++)
        {
            KeyAt($"speed{i}", rates[i], t + 66 + i * 70, 17, 67, 36, _speed == i ? 3 : 0, !Locked);
            _keys[$"speed{i}"].TooltipText = $"{i + 1}  " + (_world.Geological ? $"每秒推进 {rates[i]}，首个聚落诞生时暂停" : rates[i]);
        }
        if (_world.Geological)
            KeyAt("window", "下一演化窗口", t + 280, 17, 125, 36, 3, !Locked);
        else
        {
            KeyAt("day", "+1 日", t + 280, 17, 59, 36, 3, !Locked);
            KeyAt("year", "+1 年", t + 345, 17, 60, 36, 3, !Locked);
        }
        KeyAt("origins", "选择开局", t + 413, 17, 95, 36, 1, !Locked);
        KeyAt("reset", "重开", t + 513, 17, 55, 36, 0, !Locked);

        int[] order = { 0, 1, 2, 4, 3 };
        for (int i = 0; !Council && i < order.Length; i++)
        {
            int id = order[i];
            var b = _world.Bodies[id];
            var kind = id == 0 ? "恒星" : id == 4 ? "卫星" : "行星";
            var value = id == 0 ? $"光度 {_world.EffectiveLuminosity:F2}" : $"{b.Radius:0.00#}";
            KeyAt($"body{id}", b.Name, 12, Top + 52 + 61 * i, Left - 24, 57,
                id == _body ? 1 : 0, !Locked, $"{kind}   ·   {value}", id);
        }
        if (!Council && !MultiWorld) KeyAt("bay", "定位白湾    →", 18, End - 59, Left - 36, 36, 3, !Locked);
        KeyAt("system", "恒星系", Left + 10, Top + 7, 80, 34, _surface ? 0 : 1, !_restart && !LocalEdit);
        KeyAt("surface", IsPlanet ? "行星地表" : "岬海地表", Left + 95, Top + 7, 92, 34, _surface && !Council ? 1 : 0, !_restart && !LocalEdit);
        if (!MultiWorld) KeyAt("people", "岬海文明", Left + 192, Top + 7, 91, 34, Council ? 1 : 0, !Locked);
        if (!Council || Residents.Length > 0)
            KeyAt("life", "演化与科研", Left + (_world.Primordial ? 192 : 289), Top + 7, 99, 34, LifeView ? 1 : 0, !Locked);
        if (!Council && !Locked && !_world.Geological)
        {
            KeyAt("relay", "互助与航天", Left + (_world.Primordial ? 296 : 394), Top + 7, 106, 34, 1);
            if (!_surface && IsPlanet && _world.Station(Planet).Visible && !_stationSelected)
                KeyAt("locateStation", "中继站", Inspector - 258, Top + 7, 69, 34, 1);
        }
        if (LifeView || MultiWorld) LayoutEra();
        if (!Locked && _world.Settings.Interstellar)
            KeyAt("radio", _world.PendingSky(0) != null || _world.PendingSky(1) != null ? "新约定" : "星际来信", Left + 192, Top + 7, 91, 34, 2);
        else if (!Locked && _world.Primordial && (_world.Messages.Count > 0 || _world.SkyHistory.Count > 0))
            KeyAt("radio", "星际来信", Left + 410, Top + 7, 90, 34, 2);
        if (Council) CouncilKeys();
        else if (!Locked && !MultiWorld && !LifeView)
        {
            KeyAt("lab", "寒潮复现", Size.X - 398, End + 19, 105, 40, 3);
            KeyAt("report", "文明报告", Size.X - 280, End + 19, 105, 40, 3);
        }
        if (_surface && !Council && !LocalEdit && !LifeView)
        {
            KeyAt("climate", "气候", Inspector - 149, Top + 7, 65, 34, _resources ? 0 : 1);
            KeyAt("yield", "资源", Inspector - 80, Top + 7, 66, 34, _resources ? 1 : 0);
        }
        else if (!_surface)
        {
            KeyAt("track", _atlas.Following ? "停止跟随" : "跟随  F", Inspector - 183, Top + 7, 94, 34, _atlas.Following ? 1 : 0);
            KeyAt("fit", "复位", Inspector - 82, Top + 7, 68);
        }
        KeyAt("orbit", "调轨", 12, End + 17, 71, 44, 4, !Locked && IsPlanet);
        _keys["orbit"].TooltipText = IsPlanet ? "调整轨道半径，预览期间时间冻结" : "请先选中行星，或点左下角定位白湾";
        KeyAt("light", "调光", 88, End + 17, 71, 44, 4, !Locked);
        LocalKeys(right);
        KeyAt("records", _returnEntry == null ? "宇宙编年史" : "返回编年史", Size.X - 162, End + 17, 140, 44, 1, !Locked);
        _slider.Visible = Editing && _preview is { IsAid: true } or { IsOrbit: true } or { IsLight: true };
        if (_slider.Visible)
        {
            _slider.Position = new Vector2(right + 42, Top + 114);
            _slider.Size = new Vector2(190, 34);
            KeyAt("minus", "−", right, Top + 114, 34, 34, 3, _slider.Value > _slider.MinValue);
            KeyAt("plus", "+", right + 240, Top + 114, 34, 34, 3, _slider.Value < _slider.MaxValue);
            KeyAt("base", _preview!.IsAid ? "少量  10" : "基准  1.00", right, Top + 163, 130, 32, 3);
            KeyAt("trial", _preview!.IsAid ? "一批  60" : _preview.IsLight ? "调暗  0.94" : "试验  1.08", right + 141, Top + 163, 133, 32, 3);
        }
        if (Locked)
        {
            _keys["apply"].TooltipText = _restart ? "确认后重开本局" : "Enter  确认干涉，提交前保存快照";
            KeyAt("cancel", "取消   Esc", right, End - 64, 116, 42, 3);
            KeyAt("apply", _restart ? "确认重开" : "确认干涉", right + 126, End - 64, 148, 42, 2,
                _restart || _preview!.IsSignal || Math.Abs(_preview!.OldValue - _preview.Value) > 1e-9);
        }
        else if (_stationSelected)
            KeyAt("stationLog", "查看中继站档案    →", right, End - 63, 274, 40, 1);
        else if (!Council && !LifeView)
            KeyAt("inspect", IsPlanet ? _surface ? "返回恒星系" : $"查看{_world.Bodies[_body].Name}地表    →" : "选中岬海    →",
                right, End - 63, 274, 40, 4);
    }
}
